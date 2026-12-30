using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;
using Aiko.Core.Tests;

namespace Aiko.App.Tests;

/// Every key of a page of the settings has its pair on the page in some state. The pages and their
/// actions are the rows «settings …» of spec/cases/input-map. A pair and its key run one action, as
/// PageKeys.Pair makes both, so a pair in sight is a key that works. The held answer and Esc belong to
/// the question of a page: OpenQuestionTests.
public sealed class SettingsKeysTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose()
    {
        SettingsScene.Key = null;
        SettingsScene.Model = null;
        SettingsScene.VoiceEngine = null;
        SettingsScene.SpeechModel = null;
        SettingsScene.AgentStage = null;
        SettingsScene.Update = null;
        SettingsScene.MemoryState = null;
        _home.Dispose();
    }

    [Theory]
    [InlineData("settings general")]
    [InlineData("settings environment")]
    [InlineData("settings window")]
    [InlineData("settings personality")]
    [InlineData("settings privacy")]
    public void Every_key_of_a_page_has_its_pair(string screen)
    {
        var offered = States(screen).SelectMany(state => state()).ToHashSet();

        var wanted = Actions(screen).Where(action => action is not (InputAction.Hold or InputAction.Back)).Select(InputMap.Key);
        Assert.True(!wanted.Except(offered).Any(), $"{screen}: wanted {string.Join(" ", wanted)}, in sight {string.Join(" ", offered)}");
    }

    private static IEnumerable<InputAction> Actions(string screen) =>
        SpecCases.Json("input-map").GetProperty("screens").GetProperty(screen).EnumerateArray().Select(action => Enum.Parse<InputAction>(action.GetString()!, ignoreCase: true));

    /// The states of a page that together have all its pairs, each giving the keys in sight.
    private IEnumerable<Func<List<string>>> States(string screen) => screen switch
    {
        "settings general" => [() => OfPage(SettingsPanel.GeneralPageKey, () => SettingsScene.Update = UpdateStage.NotAsked)],
        "settings environment" =>
        [
            () => OfEnvironment(AccountStage.NotConnected),
            () => OfEnvironment(AccountStage.NotInstalled),
            () => OfEnvironment(AccountStage.NotConnected, Renamed),
            () => OfEnvironment(AccountStage.NotConnected, WithACopyPicked),
        ],
        "settings window" =>
        [
            () => OfPage(SettingsPanel.TerminalPageKey, () => Voice(VoiceEngine.Local)),
            () => OfPage(SettingsPanel.TerminalPageKey, () => Voice(VoiceEngine.OpenAI), page => ((TerminalPage)page).KeyBox.Password = "sk-made-up-000000000000000000000000"),
        ],
        "settings personality" => [() => OfPage(SettingsPanel.PersonalityPageKey, () =>
        {
            // The page is there once an environment is.
            Environments();
            MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Short answers first", "", new DateOnly(2026, 12, 1)));
            SettingsScene.MemoryState = "open";
        })],
        _ => [() => OfPage(SettingsPanel.PrivacyPageKey, () => SettingsStore.Change(settings => settings with { SendStats = true }))],
    };

    private static void Voice(VoiceEngine engine)
    {
        SettingsScene.VoiceEngine = engine;
        SettingsScene.SpeechModel = VoiceModel.Whisper;
        SettingsScene.Key = "";
        SettingsScene.Model = new ModelState(Ready: false, Running: false, Failed: false, 0);
    }

    private List<string> OfEnvironment(AccountStage agent, Action<EnvironmentPage>? then = null) =>
        OfPage(null, () =>
        {
            SettingsScene.AgentStage = agent;
            Environments();
        }, page => then?.Invoke((EnvironmentPage)page));

    private void Environments()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_home.Root, ".claude-work")).FullName;
        SettingsStore.SaveEnvironments(new EnvironmentSettings([new AikoEnvironment("Garden", [Path.Combine(_home.Root, ".claude")]), new AikoEnvironment("Work", [folder])]));
    }

    /// The commands are installed, so a new name offers a new command.
    private static void Renamed(EnvironmentPage page)
    {
        Directory.CreateDirectory(CommandFolder.Folder);
        File.WriteAllText(Path.Combine(CommandFolder.Folder, CommandLinks.ShimFileName(ThisComputer.Platform)), "");
        page.NameBox.Text = "Studio";
        Enter(page.NameBox);
    }

    private static void WithACopyPicked(EnvironmentPage page)
    {
        page.OfficeToggle.IsChecked = true;
        foreach (var norm in new[] { "6", "7" })
        {
            page.NormBox.Text = norm;
            Enter(page.NormBox);
        }

        page.CopyList.Children.OfType<EdgeRow>().First().RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    private static void Enter(UIElement field) =>
        field.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(field)!, 0, Key.Enter) { RoutedEvent = UIElement.KeyDownEvent });

    /// The keys of the pairs in sight on a page. No page name is the second environment.
    private static List<string> OfPage(string? page, Action before, Action<FrameworkElement>? then = null)
    {
        List<string> keys = [];
        Window.Run(() =>
        {
            before();
            var panel = new SettingsPanel(page ?? new SettingsPanel().EnvironmentPage(1)!);

            // In pixels, so the page of 1000 has its room on a screen of 200 % too.
            using var source = new HwndSource(new HwndSourceParameters("settings") { Width = 2000, Height = 2400, WindowStyle = 0 })
            {
                RootVisual = new AdornerDecorator { Child = panel },
            };
            (panel.Width, panel.Height) = (1000, 1200);
            panel.UpdateLayout();
            var opened = (FrameworkElement)panel.PageHost.Content;
            then?.Invoke(opened);
            panel.UpdateLayout();
            keys = [.. Window.All<StackPanel>(opened)
                .Where(row => row.IsVisible && row.Children is [TextBlock, FrameworkElement { Opacity: 1 }])
                .Select(row => ((TextBlock)row.Children[0]).Text)];

            // The page of a window of 720 beside its column, of 640 and of a wide one.
            foreach (var width in new[] { 468, 640, 1000 })
            {
                panel.Width = width;
                panel.UpdateLayout();
                Assert.Empty(Window.Broken(opened));
            }

            panel.Leave();
        });
        return keys;
    }
}
