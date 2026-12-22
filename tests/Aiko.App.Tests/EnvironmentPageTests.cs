using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using Aiko.Core;

namespace Aiko.App.Tests;

/// The page of an environment, used through the events of its own controls: no real mouse and no real
/// keyboard, in a home folder of its own.
public sealed class EnvironmentPageTests : IDisposable
{
    private readonly TestHome _home = new();

    public EnvironmentPageTests() => SettingsStore.SaveEnvironments(new EnvironmentSettings(
    [
        new AikoEnvironment("Garden", [Folder("")]),
        new AikoEnvironment("Work", [Folder("-work")]),
    ]));

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Enter_in_the_name_renames_the_environment_keeps_its_command_and_offers_the_new_one() => OnPage(page =>
    {
        PutCommands();
        var command = Second().Command;

        page.NameBox.Text = "Studio";
        Assert.Equal("Work", Second().Name);
        Press(page.NameBox, Key.Enter);

        Assert.Equal("Studio", Second().Name);
        Assert.Equal(command, Second().Command);
        Assert.True(page.SuggestionPanel.IsOpen);
        Assert.False(page.NameProblemPanel.IsOpen);
    });

    [Fact]
    public void Before_the_commands_are_installed_the_command_follows_the_name() => OnPage(page =>
    {
        page.NameBox.Text = "Studio";
        Press(page.NameBox, Key.Enter);

        Assert.Equal("Studio", Second().Name);
        Assert.Equal(LaunchCommand.FromEnvironmentName("Studio"), Second().Command);
        Assert.False(page.SuggestionPanel.IsOpen);
    });

    [Fact]
    public void Leaving_the_name_renames_the_environment() => OnPage(page =>
    {
        PutCommands();
        page.NameBox.Text = "Studio";
        page.NameBox.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, page.NameBox, page.CommandBox)
        {
            RoutedEvent = Keyboard.LostKeyboardFocusEvent,
        });

        Assert.Equal("Studio", Second().Name);
        Assert.True(page.SuggestionPanel.IsOpen);
    });

    /// Esc is the key of the window: the page leaves it alone, and the window closes the settings. What
    /// was typed is applied on the way out (D-179).
    [Fact]
    public void Esc_in_the_name_goes_to_the_window_and_the_name_is_applied_when_the_page_is_left() => OnPage(page =>
    {
        page.NameBox.Text = "Studio";
        Assert.False(Press(page.NameBox, Key.Escape));
        Assert.Equal("Work", Second().Name);

        page.Leave();
        Assert.Equal("Studio", Second().Name);
    });

    [Theory]
    [InlineData("")]
    [InlineData("garden")]
    public void A_name_that_does_not_fit_stays_in_the_field_with_the_reason(string name) => OnPage(page =>
    {
        page.NameBox.Text = name;
        Press(page.NameBox, Key.Enter);

        Assert.Equal("Work", Second().Name);
        Assert.Equal(name, page.NameBox.Text);
        Assert.True(page.NameProblemPanel.IsOpen);
    });

    [Fact]
    public void Every_tick_of_the_settings_has_a_name_for_a_screen_reader() => Window.Run(() =>
    {
        foreach (var at in new[] { SettingsPanel.GeneralPageKey, SettingsPanel.TerminalPageKey, SettingsPanel.PersonalityPageKey, SettingsPanel.PrivacyPageKey, EnvironmentKey() })
        {
            In(new SettingsPanel(at), panel =>
            {
                var ticks = Window.All<CheckBox>(panel).ToList();
                Assert.NotEmpty(ticks);
                Assert.All(ticks, tick => Assert.False(string.IsNullOrWhiteSpace(new CheckBoxAutomationPeer(tick).GetName()), $"{at}: a tick has no name"));
            });
        }
    });

    private string Folder(string suffix) => Directory.CreateDirectory(Path.Combine(_home.Root, ".claude" + suffix)).FullName;

    /// The commands count as installed once the shim is in their folder.
    private static void PutCommands()
    {
        Directory.CreateDirectory(CommandFolder.Folder);
        File.WriteAllText(Path.Combine(CommandFolder.Folder, CommandLinks.ShimFileName(ThisComputer.Platform)), "");
    }

    private AikoEnvironment Second() => SettingsStore.LoadEnvironments().Environments.Single(environment => environment.Holds(Folder("-work")));

    private string EnvironmentKey() => new SettingsPanel().EnvironmentPage(1)!;

    private void OnPage(Action<EnvironmentPage> test) => Window.Run(() => In(new SettingsPanel(EnvironmentKey()), panel => test((EnvironmentPage)panel.PageHost.Content)));

    private static void In(SettingsPanel panel, Action<SettingsPanel> test)
    {
        using var source = new HwndSource(new HwndSourceParameters("settings") { Width = 1000, Height = 1200, WindowStyle = 0 })
        {
            RootVisual = new AdornerDecorator { Child = panel },
        };
        panel.Width = 1000;
        panel.Height = 1200;
        panel.UpdateLayout();
        test(panel);
        panel.Leave();
    }

    /// The key goes down on the element itself. True when something took it.
    private static bool Press(UIElement element, Key key)
    {
        var press = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(element)!, 0, key) { RoutedEvent = UIElement.KeyDownEvent };
        element.RaiseEvent(press);
        return press.Handled;
    }
}
