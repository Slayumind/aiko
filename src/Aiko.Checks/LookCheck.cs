using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-look report.txt: layout faults of the new look that a snapshot of one moment can miss.
/// A style of the window must reach what a frame holds, a frame must close the gap of a label that
/// went away, and the island must keep the size of its content in any window.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class LookCheck
{
    private const double IslandMaxWidth = 400;
    private const double IslandMaxHeight = 100;

    public static int Run(string reportPath)
    {
        var application = Tips.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok, string detail = "")
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? $" ({detail})" : "")}");
        }

        CheckFrameStyle(Check);
        CheckFrameGap(Check);
        CheckIsland(Check);
        CheckIslandEdge(Check, ScreenEdge.Left);
        CheckIslandEdge(Check, ScreenEdge.Top);
        CheckIslandHeights(Check);
        CheckCrispLines(Check);
        CheckRuleThickness(Check);
        CheckTitleEdge(Check);
        CheckFrameTitle(Check);
        CheckGhost(Check, Path.ChangeExtension(reportPath, ".ghost.png"));

        File.WriteAllLines(reportPath, report);
        application.Shutdown();
        return failed ? 1 : 0;
    }

    private static Window Offscreen(UIElement content) => new()
    {
        Width = 600,
        Height = 300,
        Left = -4000,
        Top = -4000,
        ShowInTaskbar = false,
        WindowStyle = WindowStyle.None,
        Content = content,
    };

    /// The terminal control takes the thin scroll bar by its type, through the frame around it.
    private static void CheckFrameStyle(Action<string, bool, string> check)
    {
        var thin = new Style(typeof(ScrollBar));
        var root = new Grid();
        root.Resources[typeof(ScrollBar)] = thin;
        var inside = new Grid();
        root.Children.Add(new TitledFrame { Content = inside });
        var window = Offscreen(root);
        window.Show();

        var terminal = new Microsoft.Terminal.Wpf.TerminalControl();
        inside.Children.Add(terminal);
        window.UpdateLayout();
        var bar = Tree.Walk(terminal).OfType<ScrollBar>().FirstOrDefault();
        check("the scroll bar of the terminal takes the style of the window", bar is not null && ReferenceEquals(bar.Style, thin), "");
        window.Close();
    }

    /// A label that goes away leaves a whole line, with no change of the frame's size to redraw it.
    private static void CheckFrameGap(Action<string, bool, string> check)
    {
        var frame = new TitledFrame
        {
            Title = new TextBlock { Text = "Session" },
            Aside = new TextBlock { Text = "Done" },
        };
        var window = Offscreen(frame);
        window.Show();
        window.UpdateLayout();

        frame.Aside = null;
        window.UpdateLayout();

        var width = (int)frame.ActualWidth;
        var bitmap = new RenderTargetBitmap(width, (int)frame.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(frame);

        // The top line is the first row with paint in the middle of the frame.
        var pixels = new byte[width * 4];
        byte Alpha(int x) => pixels[(x * 4) + 3];
        for (var row = 0; row < 40; row++)
        {
            bitmap.CopyPixels(new Int32Rect(0, row, width, 1), pixels, width * 4, 0);
            if (Alpha(width / 2) > 0)
            {
                break;
            }
        }

        check("the top line closes where a label was", Alpha(width - 24) == Alpha(width / 2) && Alpha(width / 2) > 0, $"gap {Alpha(width - 24)}, line {Alpha(width / 2)}");
        window.Close();
    }

    /// The landing strip has the shape of the island: free corners cut, the ones at the screen whole.
    private static void CheckGhost(Action<string, bool, string> check, string picture)
    {
        var work = SystemParameters.WorkArea;
        var ghost = new IslandGhost();
        ghost.PlaceOn(new Box(work.X + 200, work.Y, 240, 60), ScreenEdge.Top, new Box(work.X, work.Y, work.Width, work.Height));
        ghost.UpdateLayout();
        var face = (FrameworkElement)ghost.Content;
        var bitmap = new RenderTargetBitmap(240, 60, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(face);
        byte Alpha(int x, int y)
        {
            var pixel = new byte[4];
            bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
            return pixel[3];
        }

        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
        using (var file = File.Create(picture))
        {
            encoder.Save(file);
        }

        ghost.Close();
        check("the glass has cut free corners", Alpha(1, 58) == 0 && Alpha(238, 58) == 0, $"{Alpha(1, 58)}, {Alpha(238, 58)}");
        check("the glass is whole at the screen and in the middle", Alpha(1, 1) == 255 && Alpha(238, 1) == 255 && Alpha(120, 30) == 255, $"{Alpha(1, 1)}, {Alpha(120, 30)}");
    }

    /// A long name stops before the state at the other end of the line.
    private static void CheckFrameTitle(Action<string, bool, string> check)
    {
        var title = new TextBlock { Text = new string('x', 200), TextTrimming = TextTrimming.CharacterEllipsis };
        var aside = new TextBlock { Text = "stopped" };
        var frame = new TitledFrame { Title = title, Aside = aside };
        var window = Offscreen(new Grid { Width = 300, Children = { frame } });
        window.Show();
        window.UpdateLayout();
        var end = title.TranslatePoint(new Point(title.ActualWidth, 0), frame).X;
        var start = aside.TranslatePoint(new Point(0, 0), frame).X;
        window.Close();
        check("a long title stops before the state", end <= start, $"{end:0} and {start:0}");
    }

    /// At a zoom of 115% a line of a frame covers whole pixels, with no blurred column beside it.
    private static void CheckCrispLines(Action<string, bool, string> check)
    {
        var frame = new PixelBorder
        {
            Width = 101,
            Height = 41,
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(1),
            LayoutTransform = new ScaleTransform(1.15, 1.15),
        };
        var holder = new Canvas { Width = 200, Height = 100, Background = Brushes.Black, Children = { frame } };
        var window = Offscreen(holder);
        window.Show();
        window.UpdateLayout();

        var bitmap = new RenderTargetBitmap(200, 100, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(holder);
        var row = new byte[200 * 4];
        bitmap.CopyPixels(new Int32Rect(0, 20, 200, 1), row, 200 * 4, 0);
        var soft = Enumerable.Range(0, 200).Count(x => row[(x * 4) + 1] is > 8 and < 247);
        window.Close();
        check("lines stay sharp at 115%", soft == 0, $"{soft} blurred columns");
    }

    /// A rule is one pixel thick at 100, 125 and 150%, wherever it falls. A rule of 1 unit at 125%
    /// covers 1.25 pixels, and when its fill was rounded to whole pixels it came out 2 pixels thick
    /// at some places (D-506). Ten rules stand a fifth of a unit apart, so every place is tried.
    private static void CheckRuleThickness(Action<string, bool, string> check)
    {
        foreach (var scale in new[] { 1.0, 1.25, 1.5 })
        {
            var holder = new Canvas { Width = 40, Height = 200, Background = Brushes.Black };
            for (var i = 0; i < 10; i++)
            {
                var rule = new Rule { Width = 20, Background = Brushes.White };
                Canvas.SetTop(rule, 5 + (i * 15.2));
                holder.Children.Add(rule);
            }

            VisualTreeHelper.SetRootDpi(holder, new DpiScale(scale, scale));
            holder.Measure(new Size(40, 200));
            holder.Arrange(new Rect(0, 0, 40, 200));
            holder.UpdateLayout();

            var height = (int)Math.Ceiling(200 * scale);
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(40 * scale), height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(holder);
            var column = new byte[height * 4];
            bitmap.CopyPixels(new Int32Rect((int)(10 * scale), 0, 1, height), column, 4, 0);
            var lit = Enumerable.Range(0, height).Count(y => column[(y * 4) + 1] > 8);
            var soft = Enumerable.Range(0, height).Count(y => column[(y * 4) + 1] is > 8 and < 247);
            check($"ten rules are ten pixels at {scale * 100:0}%", lit == 10 && soft == 0, $"{lit} lit, {soft} blurred");
        }
    }

    /// The cut between the environments and the Office has no room of its own: the ground of a
    /// chosen tab touches it, at 100, 125 and 150% (D-541). It had 8 units on each side, so the
    /// ground of Today stopped short of it.
    private static void CheckTitleEdge(Action<string, bool, string> check)
    {
        // The scale of the screen and the zoom of the window together make a pixel (D-384).
        foreach (var (scale, zoom) in new[] { (1.0, 1.0), (1.25, 1.0), (1.5, 1.0), (1.5, 1.3), (1.25, 1.1) })
        {
            var panel = TerminalSnapshot.Window("office");
            panel.LayoutTransform = zoom == 1 ? Transform.Identity : new ScaleTransform(zoom, zoom);
            // Rounded to whole units, as the terminal window is (TerminalWindow).
            var root = new Border { Child = panel, UseLayoutRounding = true };
            VisualTreeHelper.SetRootDpi(root, new DpiScale(scale, scale));
            root.Measure(new Size(1000 * zoom, 300 * zoom));
            root.Arrange(new Rect(0, 0, 1000 * zoom, 300 * zoom));
            root.UpdateLayout();

            var pixel = scale * zoom;
            var width = (int)Math.Ceiling(1000 * pixel);
            var bitmap = new RenderTargetBitmap(width, (int)Math.Ceiling(60 * pixel), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(root);
            byte[] Row(double y)
            {
                var row = new byte[width * 4];
                bitmap.CopyPixels(new Int32Rect(0, (int)(y * pixel), width, 1), row, width * 4, 0);
                return row;
            }

            var rows = new[] { Row(4), Row(20), Row(36) };
            int Green(int x) => rows[1][(x * 4) + 1];

            // The cut is the one line that runs down the whole bar; Today, after it, is lit.
            var cut = Enumerable.Range(1, width - 2).FirstOrDefault(x => rows.All(row => row[(x * 4) + 1] > 0x30));
            var after = cut > 0 ? Green(cut + 1) : 0;
            // Before the cut only the soft edge of its own line, never the ground (0x26).
            var before = cut > 0 ? Green(cut - 1) : 0;
            check($"the chosen tab touches the cut at {scale * 100:0}% with a zoom of {zoom * 100:0}%", cut > 0 && after is >= 0x20 and <= 0x30 && before < 0x20, $"cut {cut}, then {string.Join(" ", Enumerable.Range(cut - 2, 7).Select(x => Green(x).ToString("x2")))}");

            // A card under a tab starts at the bottom of the bar: the line under the bar is its last
            // pixel, and the ground of the chosen tab runs down to the line (D-541).
            var column = cut + (int)(8 * pixel);
            var bottom = (int)Math.Ceiling((TerminalPanel.BarHeight * pixel) - 1e-6);
            byte Down(int y)
            {
                var one = new byte[4];
                bitmap.CopyPixels(new Int32Rect(column, y, 1, 1), one, 4, 0);
                return one[1];
            }

            var lineRow = Enumerable.Range(bottom - 4, 4).LastOrDefault(y => Down(y) > 0x30);
            check($"the line under the bar is its last pixel at {scale * 100:0}% with a zoom of {zoom * 100:0}%",
                cut > 0 && lineRow == bottom - 1 && Down(lineRow - 1) is >= 0x20 and <= 0x30,
                $"bottom {bottom}, rows {string.Join(" ", Enumerable.Range(bottom - 4, 6).Select(y => Down(y).ToString("x2")))}");
        }
    }

    /// Along a side the island is a little taller, so it looks as high as along the top.
    private static void CheckIslandHeights(Action<string, bool, string> check)
    {
        double Height(ScreenEdge edge)
        {
            var panel = new IslandPanel();
            panel.Show(CardSnapshot.Example(), edge);
            panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return panel.DesiredSize.Height;
        }

        var (top, side) = (Height(ScreenEdge.Top), Height(ScreenEdge.Left));
        check("the island is 2 units taller along a side", side - top == 2, $"{top:0} and {side:0}");
    }

    /// Docked, the island is solid up to the screen: no strip of the desktop shows between them.
    private static void CheckIslandEdge(Action<string, bool, string> check, ScreenEdge edge)
    {
        var panel = new IslandPanel();
        panel.Show(CardSnapshot.Example(), edge);
        var window = Offscreen(panel);
        window.Width = double.NaN;
        window.Height = double.NaN;
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.Show();
        window.UpdateLayout();

        var (width, height) = ((int)Math.Ceiling(panel.ActualWidth), (int)Math.Ceiling(panel.ActualHeight));
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(panel);
        var pixel = new byte[4];
        var at = edge == ScreenEdge.Left ? new Int32Rect(0, height / 2, 1, 1) : new Int32Rect(width / 2, 0, 1, 1);
        bitmap.CopyPixels(at, pixel, 4, 0);
        window.Close();
        check($"the island touches the {edge} edge", pixel[3] == 255, $"alpha {pixel[3]}");
    }

    private static void CheckIsland(Action<string, bool, string> check)
    {
        var island = new IslandWindow();
        island.Show(CardSnapshot.Example(), IslandPosition.Default);
        island.UpdateLayout();
        var (width, height) = (island.ActualWidth, island.ActualHeight);
        island.Close();
        check("the island is as small as its content", width < IslandMaxWidth && height < IslandMaxHeight, $"{width:0}x{height:0}");

        // The panel once stood in a large window: its shape must not hold that size.
        var panel = new IslandPanel();
        panel.Show(CardSnapshot.Example(), ScreenEdge.Top);
        var window = Offscreen(panel);
        window.Width = 1200;
        window.Height = 700;
        window.Show();
        window.UpdateLayout();
        panel.MarkForMeasure();
        panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = panel.DesiredSize;
        window.Close();
        check("the shape of the island does not keep a larger size", size.Width < IslandMaxWidth && size.Height < IslandMaxHeight, $"{size.Width:0}x{size.Height:0}");
    }
}
