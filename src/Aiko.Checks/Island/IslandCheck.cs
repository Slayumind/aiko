using System.Windows;
using System.Windows.Media;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-island: drags the island with the real mouse from the top of the screen to the left edge,
/// the way a person would, and checks where it lands. The island is a window of its own above
/// everything, so the mouse only ever touches it. Nothing is saved.
static class IslandCheck
{
    public static int Run()
    {
        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        var island = new IslandWindow();
        var moved = false;
        island.Moved += _ => moved = true;

        var result = 1;
        island.Loaded += async (_, _) =>
        {
            try
            {
                await Task.Delay(400);
                result = await Walk(island, () => moved) ? 0 : 1;
            }
            catch (Exception failed)
            {
                Log.Write($"--try-island: {failed.GetType().Name}: {failed.Message}");
            }
            finally
            {
                application.Shutdown();
            }
        };

        island.Show(CardSnapshot.Example(), IslandPosition.Default);
        application.Run();
        return result;
    }

    /// --try-slot: only shows the slot of the landing on the bottom edge for three seconds, over a
    /// sample to see through. The mouse is left alone.
    public static int ShowSlot()
    {
        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        var work = SystemParameters.WorkArea;
        var sample = new System.Windows.Controls.StackPanel { Background = new LinearGradientBrush(Color.FromRgb(0x3B, 0x2A, 0x6B), Color.FromRgb(0x0E, 0x5A, 0x4F), 0) };
        for (var line = 0; line < 8; line++)
        {
            sample.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "PS C:\\projects\\aiko> claude --resume   ● Reading src/Aiko.App/Island/IslandSlot.cs",
                Foreground = line % 3 == 0 ? Brushes.Orange : Brushes.White,
                FontSize = 14,
                Margin = new Thickness(12, 2, 0, 2),
            });
        }

        var backdrop = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = work.X + (work.Width / 2) - 320,
            Top = work.Bottom - 220,
            Width = 640,
            Height = 220,
            Content = sample,
        };
        backdrop.Show();

        // Shown after the sample, so it lies over it.
        var slot = new IslandSlot();
        slot.PlaceOn(new Box(work.X + (work.Width / 2) - 120, work.Bottom - 34, 240, 34), ScreenEdge.Bottom);

        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) => application.Shutdown();
        timer.Start();
        application.Run();
        return 0;
    }

    /// --try-landing: drags an island from code to the bottom edge over whatever is on the screen, holds
    /// it there for two seconds with the slot showing, and lets go. The mouse is left alone.
    public static int TryLanding()
    {
        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        var island = new IslandWindow();

        // Subscribed before the island shows: Loaded comes during Show, and a handler added later never runs.
        island.Loaded += async (_, _) =>
        {
            await Task.Delay(400);
            var work = SystemParameters.WorkArea;
            var start = new Point(island.Left + (island.ActualWidth / 2), island.Top + (island.ActualHeight / 2));
            var end = new Point(work.X + (work.Width / 2), work.Bottom - 40);

            // First a drag that lands, as the person's last drag did; then the one to look at.
            await Drag(island, start, end);
            island.LetGo();
            await Task.Delay(800);

            var from = new Point(island.Left + (island.ActualWidth / 2), island.Top + (island.ActualHeight / 2));
            await Drag(island, from, new Point(end.X + 200, end.Y));

            var slot = Application.Current.Windows.OfType<IslandSlot>().FirstOrDefault();
            Log.Write($"--try-landing: slot on the second drag {(slot is null ? "missing" : $"at {slot.Left:0},{slot.Top:0} {slot.ActualWidth:0}x{slot.ActualHeight:0}, visible {slot.IsVisible}")}");

            await Task.Delay(2000);
            island.LetGo();
            await Task.Delay(800);
            application.Shutdown();
        };

        island.Show(CardSnapshot.Example(), IslandPosition.Default);
        application.Run();
        return 0;
    }

    private static async Task Drag(IslandWindow island, Point from, Point to)
    {
        island.PressAt(from);
        for (var i = 1; i <= 30; i++)
        {
            island.HoldAt(new Point(from.X + ((to.X - from.X) * i / 30), from.Y + ((to.Y - from.Y) * i / 30)));
            await Task.Delay(15);
        }
    }

    private static async Task<bool> Walk(IslandWindow island, Func<bool> moved)
    {
        var scale = PresentationSource.FromVisual(island)!.CompositionTarget!.TransformToDevice.M11;
        var start = island.PointToScreen(new Point(island.ActualWidth / 2, island.ActualHeight / 2));
        var work = SystemParameters.WorkArea;

        // To the left edge, a third of the way down the screen.
        var end = new Point((work.X + 30) * scale, (work.Y + (work.Height / 3)) * scale);

        MouseInput.MoveTo(start);
        MouseInput.Down();
        var halfway = false;
        const int steps = 40;
        for (var i = 1; i <= steps; i++)
        {
            MouseInput.MoveTo(new Point(start.X + ((end.X - start.X) * i / steps), start.Y + ((end.Y - start.Y) * i / steps)));
            await Task.Delay(15);
            if (i == steps)
            {
                halfway = Application.Current.Windows.OfType<IslandSlot>().Any(slot => slot.IsVisible);
            }
        }

        // A moment with the island in hand, so a screenshot can catch the slot.
        await Task.Delay(1500);
        var rowInHand = island.ActualWidth > island.ActualHeight;
        MouseInput.Up();
        await Task.Delay(700);

        var landedLeft = Math.Abs(island.Left - work.X) < 1;
        var row = island.ActualWidth > island.ActualHeight;
        var slotGone = !Application.Current.Windows.OfType<IslandSlot>().Any();

        Log.Write($"--try-island: slot shown in hand={halfway}, row in hand={rowInHand}, landed on the left={landedLeft} at {island.Left:0},{island.Top:0}, still a row={row}, slot gone={slotGone}, moved raised={moved()}");
        return halfway && rowInHand && landedLeft && row && slotGone && moved();
    }
}
