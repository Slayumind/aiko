using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// The panel of the work at the right of a terminal: a press in it takes the keys from the terminal,
/// so Esc closes the panel and the keys line shows the pairs of the page.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class WorkPanelTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_press_on_the_words_of_the_page_gives_the_panel_the_keys() => Window.Run(() => OnCard((panel, holder, page) =>
    {
        Press(Window.All<TextBlock>(page).First(text => text.Text.Length > 0));

        Assert.True(holder.IsKeyboardFocusWithin);
    }));

    [Fact]
    public void A_press_in_the_panel_leaves_the_caret_in_its_field() => Window.Run(() => OnCard((panel, holder, page) =>
    {
        var field = Window.All<TextBox>(page).First(box => box.Focusable && box.IsVisible);
        Keyboard.Focus(field);

        Press(Window.All<TextBlock>(page).First());

        Assert.Same(field, Keyboard.FocusedElement);
    }));

    [Fact]
    public void The_panel_that_goes_takes_no_keys_from_a_field_beside_it() => Window.Run(() => OnCard((panel, holder, page) =>
    {
        var asked = 0;
        panel.KeysBackAsked += () => asked++;

        panel.CloseWork();

        Assert.Null(panel.Work);
        Assert.Equal(0, asked);
        Assert.IsType<TextBox>(Keyboard.FocusedElement);
    }));

    [Fact]
    public void The_panel_that_goes_with_the_keys_gives_them_back() => Window.Run(() => OnCard((panel, holder, page) =>
    {
        var asked = 0;
        panel.KeysBackAsked += () => asked++;
        Keyboard.Focus(holder);

        panel.CloseWork();

        Assert.Equal(1, asked);
    }));

    private static void Press(System.Windows.UIElement on) =>
        on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });

    /// A card in the panel, with the keys elsewhere, as after a press on the terminal.
    private void OnCard(Action<TerminalPanel, Border, OfficeDocumentPage> test)
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "office.json"), """
            {
              "decks": [{ "code": "GAME", "name": "Game" }],
              "cards": [{ "number": 1, "deck": "GAME", "title": "The card", "created": "2026-12-01T09:00:00+01:00" }]
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var panel = new TerminalPanel { Width = 1200, Height = 800 };
        var elsewhere = new TextBox();
        using var window = new HwndSource(new HwndSourceParameters("work panel", 1200, 800) { WindowStyle = 0 })
        {
            RootVisual = new StackPanel { Children = { elsewhere, panel } },
        };
        LockSetForegroundWindow(Lock);
        try
        {
            var work = new SessionWork(store, panel.WorkHolder, _ => null, panel.ShowWork, _ => { }, _ => { }, (_, _, _) => { });
            panel.ShowWork(work.Page(WorkKind.Card, 1, () => { }));
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Keyboard.Focus(elsewhere);
            var holder = Assert.IsType<Border>(panel.WorkHolder);
            Assert.Same(elsewhere, Keyboard.FocusedElement);

            test(panel, holder, panel.Work!);
        }
        finally
        {
            LockSetForegroundWindow(Unlock);
        }
    }

    /// The window of the test must not come over the program in front: the keys of WPF need only the
    /// focus of their own thread. So the test also says that the panel works behind another program.
    private const uint Lock = 1;
    private const uint Unlock = 2;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockSetForegroundWindow(uint code);
}
