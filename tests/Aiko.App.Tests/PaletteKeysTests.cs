using System.Windows.Input;
using Aiko.Checks;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

/// The keys of a palette of the terminal window, by the row «palette» of spec/cases/input-map.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class PaletteKeysTests
{
    [Fact]
    public void The_arrows_go_round_the_lines_and_Enter_takes_the_lit_one() => In(palette =>
    {
        KeyDoor.Press(InputAction.Open, palette.View);
        KeyDoor.Press(InputAction.Pick, palette.View);
        KeyDoor.Press(InputAction.OpenShell, palette.View);
        KeyDoor.Press(InputAction.Pick, palette.View);
        KeyDoor.Press(InputAction.Open, palette.View);
        KeyDoor.Press(InputAction.Pick, palette.View, turn: -1);
        KeyDoor.Press(InputAction.Open, palette.View);

        Assert.Equal([("garden", false), ("river", true), ("garden", false), ("river", false)], palette.Picked);
        Assert.Equal(0, palette.Closed);
    });

    [Fact]
    public void Esc_closes_it_and_takes_nothing() => In(palette =>
    {
        KeyDoor.Press(InputAction.Back, palette.View);

        Assert.Equal(1, palette.Closed);
        Assert.Empty(palette.Picked);
    });

    [Fact]
    public void With_nothing_found_Enter_takes_nothing() => In(palette =>
    {
        Assert.IsType<System.Windows.Controls.TextBox>(Keyboard.FocusedElement).Text = "zzz";
        KeyDoor.Press(InputAction.Pick, palette.View);
        KeyDoor.Press(InputAction.Open, palette.View);

        Assert.Empty(palette.Picked);
    });

    private sealed class Opened(PaletteView view)
    {
        public PaletteView View { get; } = view;

        public List<(string Id, bool Control)> Picked { get; } = [];

        public int Closed { get; set; }
    }

    private static void In(Action<Opened> test) => Window.Run(() => Window.Behind(() =>
    {
        string[] names = ["garden", "river"];
        var view = new PaletteView("Folder", "", typed =>
            [new PaletteGroup("", [.. names.Where(name => name.Contains(typed, StringComparison.Ordinal)).Select(name => new PaletteRow(name, [new(name, false)], "", []))])]);
        var opened = new Opened(view);
        view.Picked += (id, control) => opened.Picked.Add((id, control));
        view.Closed += () => opened.Closed++;
        var window = new System.Windows.Window { Left = -10000, Top = -10000, Width = 700, Height = 500, ShowInTaskbar = false, ShowActivated = false, WindowStyle = System.Windows.WindowStyle.None, Content = view };
        window.Show();
        try
        {
            window.UpdateLayout();
            view.FocusField();
            test(opened);
        }
        finally
        {
            window.Close();
        }
    }));
}
