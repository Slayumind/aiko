using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.Checks;

/// --try-calm: with motion off every action shows the end of its change at once. After each action
/// the check takes two pictures of the window, one right away and one when any motion would be over,
/// and they are the same to the pixel. The same actions go first with motion on, and there most of
/// the pairs must differ: a check that sees no motion would pass on anything. The two pictures of an
/// action that still moves without motion are saved beside the report.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class CalmCheck
{
    /// Longer than the longest motion of a screen, and the hover after it.
    private static readonly TimeSpan Over = TimeSpan.FromMilliseconds(600);

    private static readonly ChecklistAnswers Answered = new()
    {
        Opened = ChecklistItem.Privacy,
        SecondSkipped = true,
        Access = true,
        Commands = false,
        FoldersVisited = true,
        Persona = true,
        Office = true,
        Stats = false,
        AccountsSeen = true,
        PlaceSeen = true,
    };

    /// One action on a surface: a name for the report and what it does.
    private sealed record Step(string Name, Action Do);

    public static int Run(string reportPath, string officeFolder)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok)
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}");
        }

        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += async (_, _) =>
        {
            if (Motion.IsOn)
            {
                // What only goes away, as the panel of a selection, goes at once with motion too.
                var walked = await Walk(officeFolder, null);
                var still = walked.Where(step => step.Pixels == 0).Select(step => step.Name).ToList();
                Check($"with motion the check sees {walked.Count - still.Count} of {walked.Count} actions move", still.Count < walked.Count / 2);
                report.Add("  at once with motion too: " + string.Join(", ", still));
            }
            else
            {
                report.Add("SKIP the actions with motion: Windows is asked to show no animations");
            }

            Motion.TurnOff();
            foreach (var (name, pixels) in await Walk(officeFolder, Path.GetDirectoryName(Path.GetFullPath(reportPath))))
            {
                Check($"without motion it stands at once: {name} ({pixels} pixels differ)", pixels == 0);
            }

            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();
        return failed ? 1 : 0;
    }

    /// All the actions one after another, and how many pixels changed after each when it was done.
    private static async Task<List<(string Name, int Pixels)>> Walk(string officeFolder, string? pictures)
    {
        var result = new List<(string, int)>();
        async Task On(FrameworkElement surface, params IEnumerable<Step> steps)
        {
            var window = new Window { Left = -10000, Top = -10000, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = surface };
            window.Show();
            await Task.Delay(Over);
            foreach (var step in steps)
            {
                step.Do();
                window.UpdateLayout();

                // As early as the next key of the person could come.
                await Dispatcher.Yield(DispatcherPriority.Input);
                window.UpdateLayout();
                foreach (var field in Tree.Walk(surface).OfType<System.Windows.Controls.Primitives.TextBoxBase>())
                {
                    // The caret blinks by itself, with motion and without.
                    field.CaretBrush = Brushes.Transparent;
                }

                window.UpdateLayout();
                var first = Picture(surface);
                await Task.Delay(Over);
                var last = Picture(surface);
                var differ = Differ(first, last);
                result.Add((step.Name, differ));
                if (differ > 0 && pictures is not null)
                {
                    Save(first, Path.Combine(pictures, $"calm-{result.Count}-first.png"));
                    Save(last, Path.Combine(pictures, $"calm-{result.Count}-last.png"));
                }
            }

            window.Close();
        }

        var copy = CheckFolder.Fresh("calm-office");
        Directory.CreateDirectory(copy);
        foreach (var file in Directory.GetFiles(officeFolder, "*.json"))
        {
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }

        var office = TerminalSnapshot.OfficeWindow("office:Plan", [copy])!;
        await On(office, OfficeSteps(office));

        var sessions = TerminalSnapshot.Window(null);
        await On(sessions,
            new("the left column folds away", () => sessions.Show(sessions.ShownView! with { ListFolded = true })),
            new("the left column comes back", () => sessions.Show(sessions.ShownView! with { ListFolded = false })),
            new("a session asks to close", sessions.AskClose));

        var settings = new SettingsPanel(SettingsPanel.GeneralPageKey) { Width = 1000, Height = 620 };
        await On(settings,
            new("the page of the personality", () => settings.Open(SettingsPanel.PersonalityPageKey)),
            new("the page of the window", () => settings.Open(SettingsPanel.TerminalPageKey)),
            new("the page of the privacy", () => settings.Open(SettingsPanel.PrivacyPageKey)),
            new("the page of the first settings", () => settings.Open(SettingsPanel.GeneralPageKey)));
        settings.Leave();

        var firstRun = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, Answered) { Width = 1000, Height = 620 };
        void Key(System.Windows.Input.Key key) =>
            firstRun.KeyDownInWindow(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(firstRun)!, 0, key) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
        await On(firstRun,
            new("the next step of the first run", () => Key(System.Windows.Input.Key.Down)),
            new("the last page of the first run", () => Key(System.Windows.Input.Key.Enter)));
        firstRun.Leave();

        var island = new IslandPanel();
        island.StandAt(ScreenEdge.Top);
        await On(new Border { Width = 400, Height = 100, Background = Tokens.Brush("Background"), Child = island },
            new("another face comes to the island", () => island.ShowFace(AikoFace.Done)),
            new("the calm face comes back", () => island.ShowFace(AikoFace.Fresh)));

        Directory.Delete(copy, recursive: true);
        return result;
    }

    /// The screens of the Office by their keys, as a person walks them. The scene is in the panel once
    /// the window shows.
    private static IEnumerable<Step> OfficeSteps(TerminalPanel panel)
    {
        var scene = Tree.Walk(panel).OfType<OfficeScene>().Single();
        void Press(InputAction action) => KeyDoor.Press(action, scene);
        void Go(OfficePage page, string? deck = null) => scene.Go(new OfficePlace(page, deck, Environment: deck is null ? null : scene.Stores[0].Environment.Name));
        var code = scene.Stores[0].Office.Decks[0].Code;
        yield return new("a card is selected on the Plan", () => Press(InputAction.Pick));
        yield return new("the next card", () => Press(InputAction.Pick));
        yield return new("the card asks before a delete", () => Press(InputAction.Delete));
        yield return new("the question goes away", () => Press(InputAction.Back));
        yield return new("the selection is cleared", () => Press(InputAction.Back));
        yield return new("the Plan by months", () => Press(InputAction.SwitchView));
        yield return new("a release is selected", () => Press(InputAction.Pick));
        yield return new("the release opens whole", () => Press(InputAction.Open));
        yield return new("the screen goes back", scene.Back);
        yield return new("the dashboard", () => Go(OfficePage.Dashboard));
        yield return new("a card is selected on the dashboard", () => Press(InputAction.Pick));
        yield return new("the dashboard with nothing selected", () => Press(InputAction.Back));
        yield return new("the dashboard by quarters", () => Press(InputAction.SwitchView));
        yield return new("the spend", () => Press(InputAction.SpendView));
        yield return new("the done work again", () => Press(InputAction.SpendView));
        yield return new("a deck", () => Go(OfficePage.Deck, code));
        yield return new("a card is selected on the deck", () => Press(InputAction.Pick));
        yield return new("the deck with nothing selected", () => Press(InputAction.Back));
        yield return new("the deck by months", () => Press(InputAction.SwitchView));
        yield return new("the panel of the deck", () => Press(InputAction.Edit));
        yield return new("the panel goes away", () => Press(InputAction.Back));
        yield return new("the search", () => Go(OfficePage.Search));
    }

    private static RenderTargetBitmap Picture(FrameworkElement surface)
    {
        var picture = new RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth), (int)Math.Ceiling(surface.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        picture.Render(surface);
        return picture;
    }

    private static int Differ(BitmapSource first, BitmapSource last)
    {
        if (first.PixelWidth != last.PixelWidth || first.PixelHeight != last.PixelHeight)
        {
            return Math.Max(first.PixelWidth * first.PixelHeight, last.PixelWidth * last.PixelHeight);
        }

        var (one, two) = (Pixels(first), Pixels(last));
        return one.Where((pixel, at) => pixel != two[at]).Count();
    }

    private static int[] Pixels(BitmapSource picture)
    {
        var pixels = new int[picture.PixelWidth * picture.PixelHeight];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return pixels;
    }

    private static void Save(BitmapSource picture, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
