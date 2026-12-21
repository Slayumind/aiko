using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// A card dragged on the Plan by days: let go in another column it takes that horizon; Esc while it
/// is in the air puts it back, and office.json does not change.
public sealed class PlanDragTests : IDisposable
{
    /// The step from one column to the next in a Plan 1200 wide.
    private const double Column = 360;

    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_card_let_go_in_tomorrow_is_for_tomorrow() => Window.Run(() =>
    {
        var office = Drag(cancel: false);

        Assert.Equal(Horizon.Tomorrow, office.Cards.Single(card => card.Number == 1).When);
    });

    [Fact]
    public void Esc_during_a_drag_puts_the_card_back() => Window.Run(() =>
    {
        var office = Drag(cancel: true);

        Assert.Equal(Horizon.Today, office.Cards.Single(card => card.Number == 1).When);
    });

    /// The Office after the first card of today was lifted towards tomorrow and let go, or the drag
    /// was called off before the mouse went up.
    private OfficeData Drag(bool cancel)
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office");
        Directory.CreateDirectory(folder);
        var day = OfficeStore.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        File.WriteAllText(Path.Combine(folder, "office.json"), $$"""
            {
              "day": "{{day}}",
              "decks": [{ "code": "GAME", "name": "Game" }],
              "cards": [
                { "number": 1, "deck": "GAME", "title": "First", "when": "Today", "created": "2026-12-01T09:00:00+01:00" },
                { "number": 2, "deck": "GAME", "title": "Second", "when": "Today", "created": "2026-12-01T09:00:00+01:00" }
              ]
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var scene = new OfficeScene([store]);
        scene.Go(new OfficePlace(OfficePage.Plan));
        using var window = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("plan drag", 1200, 760) { WindowStyle = 0 })
        {
            RootVisual = scene,
        };
        scene.Measure(new Size(1200, 760));
        scene.Arrange(new Rect(0, 0, 1200, 760));
        scene.UpdateLayout();

        var layer = Window.All<Canvas>(scene).Single(canvas => canvas.Tag is ColumnDrag);
        var drag = (ColumnDrag)layer.Tag;
        Assert.True(drag.Hold(0, new Vector(Column, 0)), "the row does not lift");
        if (cancel)
        {
            // Esc as the keyboard gives it, through the input of WPF.
            InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, window, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Assert.False(drag.Dragging);
        }

        ((UIElement)layer.Parent).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        return OfficeDisk.Read(folder, OfficeStore.Today, out _).Office;
    }
}
