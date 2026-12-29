using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// Where two hairlines of the window meet, one ends at the other: it does not reach past it, leaves no
/// gap, and the pixel they share is not brighter, because a hairline is see-through. Read from the
/// pixels of the window, at the scales of a screen, the zooms of the window and any width of the column.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class LinesMeetTests : IDisposable
{
    /// Room for a stage and a panel beside the widest column.
    private const double Width = 1300;

    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    /// A screen, how many times two lines meet on it, and the scale. The line of the column meets the title
    /// bar, the keys and two lines of the column; the heads of a board meet it too; a panel has a line of its own.
    public static TheoryData<string, int, double> Screens()
    {
        var screens = new TheoryData<string, int, double>();
        foreach (var (screen, meetings) in new[]
        {
            ("Agents", 4), ("Settings", 2), ("Plan", 5), ("Plan and panel", 8), ("Deck", 5), ("Deck and panel", 8), ("Dashboard", 4), ("Search", 4), ("Search and panel", 8),
        })
        {
            foreach (var scale in new[] { 1.0, 1.25, 1.5, 1.75, 2.0 })
            {
                screens.Add(screen, meetings, scale);
            }
        }

        return screens;
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void A_line_ends_at_the_line_it_meets(string screen, int meetings, double scale) => Window.Run(() =>
    {
        var wrong = new List<string>();

        // The widths a person can drag the column to: a third of a unit, and a half of a pixel at 150 % of 1.15.
        foreach (var (zoom, column) in new[] { (1.0, 252), (1.0, 391.4), (1.15, 260.6667), (1.15, 300.3333), (1.3, 391.4) })
        {
            wrong.AddRange(Meetings(Panel(screen, column), scale, zoom, meetings).Select(what => $"zoom {zoom}, column {column}: {what}"));
        }

        Assert.True(wrong.Count == 0, wrong.Count + " wrong\n" + string.Join("\n", wrong.Take(20)));
    });

    private TerminalPanel Panel(string screen, double column)
    {
        Motion.TurnOff();
        var panel = new TerminalPanel { Width = Width, Height = 620 };
        panel.Panes.Save(Pane.Sessions, column);
        TabView[] tabs = [new("Main", true, SessionCounts.None, null), new("Other", false, SessionCounts.None, null)];
        OfficePage? page = Enum.TryParse<OfficePage>(screen.Split(' ')[0], out var named) ? named : null;
        RowGroup[] groups = [new(@"C:\work\game", "game", [new SessionRow("a1", "First", RowState.Asleep, "", 0) { Agent = "claude" }])];
        panel.Show(new TerminalView(tabs, page, page is null ? groups : [], "Main", null, null, MainView.NoSessions, null, null, DateTimeOffset.Now));
        if (screen == "Settings")
        {
            panel.ShowSettings(new SettingsPanel(null));
        }

        if (page is { } office)
        {
            var picked = screen.EndsWith("panel", StringComparison.Ordinal);
            OfficePlanView.TryPick = picked ? "card:Main:1" : null;
            OfficeDeckView.TryPick = picked ? "card:1" : null;
            (OfficeSearchView.TryQuery, OfficeSearchView.TryPick) = picked ? ("Card", "Cards:first") : (null, null);
            try
            {
                var scene = new OfficeScene([Store("Main"), Store("Other")]);
                scene.Go(new OfficePlace(office, office == OfficePage.Deck ? "GAME" : null, Environment: "Main"));
                panel.ShowOffice(scene);
            }
            finally
            {
                OfficePlanView.TryPick = OfficeDeckView.TryPick = OfficeSearchView.TryQuery = OfficeSearchView.TryPick = null;
            }
        }

        return panel;
    }

    /// An Office with a card on each place of the row.
    private OfficeStore Store(string name)
    {
        var day = OfficeStore.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var folder = Path.Combine(_home.Root, "lines" + name);
        var environment = new AikoEnvironment(name, [name]) { OfficeFolder = folder };
        if (Directory.Exists(folder))
        {
            return new OfficeStore(environment, Dispatcher.CurrentDispatcher);
        }

        Directory.CreateDirectory(folder);
        var number = 0;
        var cards = string.Join(",", new[] { "Today", "Tomorrow", "Week", "Later" }.Select(when =>
            $$"""{ "number": {{++number}}, "deck": "GAME", "title": "Card {{number}}", "when": "{{when}}", "created": "2026-12-01T09:00:00+01:00" }"""));
        File.WriteAllText(Path.Combine(folder, "office.json"), $$"""{ "day": "{{day}}", "dailyNorm": 3, "decks": [{ "code": "GAME", "name": "Game" }], "cards": [{{cards}}] }""");
        return new OfficeStore(environment, Dispatcher.CurrentDispatcher);
    }

    /// What is wrong at every meeting of a line down with a line across.
    private static List<string> Meetings(TerminalPanel panel, double scale, double zoom, int meetings)
    {
        var (picture, root) = Drawn(panel, scale, zoom);
        var thick = (int)Math.Round(PixelGrid.Line(1, scale * zoom) * scale * zoom);
        var rules = Window.All<Rule>(root).Where(Window.Shown).Where(rule => rule.ActualWidth > 0 && rule.ActualHeight > 0)
            .Select(rule => (Down: rule.Orientation == Orientation.Vertical, Box: Pixels(rule, root, scale))).ToList();
        var wrong = new List<string>();
        var met = 0;
        foreach (var down in rules.Where(rule => rule.Down).Select(rule => rule.Box))
        {
            foreach (var across in rules.Where(rule => !rule.Down).Select(rule => rule.Box))
            {
                var fromLeft = Near(across.Right, down.Right) && across.Left < down.Left - 20;
                var fromRight = (Near(across.Left, down.Right) || Near(across.Left, down.Left)) && across.Right > down.Right + 20;
                var past = across.Left < down.Left - 20 && across.Right > down.Right + 20;
                var (under, over) = (past && Near(down.Top, across.Bottom), past && Near(down.Bottom, across.Top));
                var beside = fromLeft || fromRight ? across.Top > down.Top - 4 && across.Top < down.Bottom + 4 : under || over;
                if (!beside)
                {
                    continue;
                }

                // Where the two lines stand: read a little away from the meeting, where each is alone.
                met++;
                var row = Start(y => picture.At((int)down.Left + (fromRight ? 12 : -12), y), (int)across.Top);
                var column = Start(x => picture.At(x, row + (over ? -12 : 12)), (int)down.Left);
                foreach (var y in Enumerable.Range(row - 2, thick + 4))
                {
                    foreach (var x in Enumerable.Range(column - 3, thick + 6))
                    {
                        var (inDown, inAcross) = (x >= column && x < column + thick, y >= row && y < row + thick);
                        var lit = inDown && (inAcross || !(under && y < row) && !(over && y >= row + thick))
                            || inAcross && (past || (fromLeft && x < column) || (fromRight && x >= column + thick));
                        if (picture.At(x, y) != (lit ? Hairline : 0))
                        {
                            wrong.Add($"{(fromLeft ? "from the left" : fromRight ? "from the right" : under ? "under a line" : "over a line")} at {column},{row} the pixel {x},{y} is {picture.At(x, y)}, not {(lit ? Hairline : 0)}");
                        }
                    }
                }
            }
        }

        if (met != meetings)
        {
            wrong.Add($"{met} meetings, not {meetings}");
        }

        return wrong;
    }

    /// The line of the window on black.
    private static readonly byte Hairline = Tokens.Colour("HairlineColor").A;

    private static bool Near(double one, double other) => Math.Abs(one - other) < 4;

    /// The first pixel of the line nearest to this place.
    private static int Start(Func<int, byte> at, int place)
    {
        var found = Enumerable.Range(place - 4, 9).Where(pixel => at(pixel) == Hairline).OrderBy(pixel => Math.Abs(pixel - place)).FirstOrDefault(place);
        while (at(found - 1) == Hairline)
        {
            found--;
        }

        return found;
    }

    private static Rect Pixels(FrameworkElement part, Visual root, double scale)
    {
        var box = part.TransformToAncestor(root).TransformBounds(new Rect(part.RenderSize));
        return new Rect(box.X * scale, box.Y * scale, box.Width * scale, box.Height * scale);
    }

    private sealed record Picture(byte[] Bytes, int Width, int Height)
    {
        /// The green of a pixel: every line of the window is grey.
        public byte At(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? (byte)0 : Bytes[(((y * Width) + x) * 4) + 1];
    }

    /// The window as TerminalWindow holds it: the zoom on the panel, rounded layout, the scale of the screen.
    private static (Picture Picture, Border Root) Drawn(TerminalPanel panel, double scale, double zoom)
    {
        panel.LayoutTransform = zoom == 1 ? Transform.Identity : new ScaleTransform(zoom, zoom);
        var root = new Border { Child = panel, UseLayoutRounding = true };
        var size = new Size(Math.Ceiling(Width * zoom), Math.Ceiling(620 * zoom));

        // The scale goes down to the parts that exist, and the panel makes its parts in the first layout.
        Lay();
        VisualTreeHelper.SetRootDpi(root, new DpiScale(scale, scale));
        foreach (var part in Window.All<UIElement>(root))
        {
            part.InvalidateMeasure();
            part.InvalidateArrange();
        }

        Lay();

        // The bar of a scroll may start at the end of a line down; only the lines are read here.
        foreach (var bar in Window.All<System.Windows.Controls.Primitives.ScrollBar>(root))
        {
            bar.Opacity = 0;
        }

        // The first drawing comes before the parents stand in their places; a window draws again then.
        foreach (var line in Window.All<PixelBorder>(root))
        {
            line.InvalidateVisual();
        }

        root.UpdateLayout();
        var (width, height) = ((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale));
        var picture = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(root);
        var bytes = new byte[width * height * 4];
        picture.CopyPixels(bytes, width * 4, 0);
        Assert.All(Window.All<Rule>(root), rule => Assert.Equal(scale, VisualTreeHelper.GetDpi(rule).DpiScaleX));
        return (new Picture(bytes, width, height), root);

        void Lay()
        {
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
        }
    }
}
