using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Aiko.App;

namespace Aiko.Checks;

/// --try-keyline: the shared parts of Keyline on the real screen. A window shows a mass with its
/// hole and head, a word and a sign; each spice plays while the screen is read every few
/// milliseconds. A spice must show no more different pictures than it has frames (no tween), and
/// end on exactly the picture it started from. With motion off it must land at once. The grain of
/// the mass must be two colours only. The pictures are saved for the eyes.
///
/// The pictures are WPF's own drawing at the scale of the screen, not a copy of the screen.
static class KeylineCheck
{
    private const int Sample = 10;

    public static int Run(string report, string pictures)
    {
        Directory.CreateDirectory(pictures);
        var lines = new List<string>();
        var ok = true;
        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += (_, _) =>
        {
            try
            {
                ok = Check(lines, pictures);
            }
            catch (Exception error)
            {
                lines.Add(error.ToString());
                ok = false;
            }

            application.Shutdown();
        };
        application.Run();
        lines.Add(ok ? "PASS" : "FAIL");
        File.WriteAllLines(report, lines);
        return ok ? 0 : 1;
    }

    private static bool Check(List<string> lines, string pictures)
    {
        var head = new Head { Text = "В Личной агенты не запущены", Small = false, Foreground = Tokens.Brush("Ink") };
        var mass = new Mass { Width = 520, Height = 200, Child = new Hole { Child = head, Margin = new Thickness(16) } };
        var word = new TextBlock { Text = "AIKO-753", FontFamily = Tokens.Mono, FontSize = 20, Foreground = Tokens.Brush("Ink"), Margin = new Thickness(0, 24, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        var sign = new TextBlock { Text = "остановить?", FontFamily = Tokens.Mono, FontSize = 20, Foreground = Tokens.Brush("Ink"), Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        var page = new StackPanel { Margin = new Thickness(24), Children = { mass, word, sign } };
        var window = new Window
        {
            Content = new AdornerDecorator { Child = page },
            Background = Tokens.Brush("Background"),
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            Left = 40,
            Top = 40,
            Topmost = true,
            UseLayoutRounding = true,
        };
        window.Show();
        Settle(window);

        var ok = true;
        var scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
        lines.Add($"screen scale {scale:0.##}, window {window.ActualWidth:0} x {window.ActualHeight:0}");
        lines.Add($"focus of the app is Keyline's: {Application.Current.Resources[SystemParameters.FocusVisualStyleKey] is Style}");

        var rest = Grab(window);
        Save(rest, pictures, "rest");
        var grain = Colours(rest, Inside(mass, window, scale));
        lines.Add($"grain colours inside the mass: {grain}");
        ok &= grain == 2;
        lines.Add($"head: {head.ActualWidth:0} x {head.ActualHeight:0}, size {Head.SizeFor(window.ActualWidth, false)}");

        ok &= Spiced(lines, pictures, window, rest, "snap", (int)Tokens.Get<double>("SnapFrames"), () => Spice.Snap(word));
        ok &= Spiced(lines, pictures, window, rest, "glitch", (int)Tokens.Get<double>("GlitchFrames"), () => Spice.Glitch(sign));
        ok &= Spiced(lines, pictures, window, rest, "cut", (int)Tokens.Get<double>("CutFrames"), () => Spice.Cut(mass));
        ok &= Spiced(lines, pictures, window, rest, "type", int.MaxValue, () => Spice.Type(head));

        Motion.TurnOff();
        foreach (var (name, play) in new (string, Action)[] { ("snap", () => Spice.Snap(word)), ("glitch", () => Spice.Glitch(sign)), ("cut", () => Spice.Cut(mass)), ("type", () => Spice.Type(head)) })
        {
            play();
            Settle(window);
            var still = Same(Grab(window), rest);
            lines.Add($"{name} with motion off lands at once: {still}");
            ok &= still;
        }

        window.Close();
        return ok;
    }

    /// Plays a spice and reads the screen every Sample ms until it is over.
    private static bool Spiced(List<string> lines, string pictures, Window window, BitmapSource rest, string name, int frames, Action play)
    {
        var seen = new List<BitmapSource>();
        var end = DateTime.UtcNow + Motion.Screen.TimeSpan + TimeSpan.FromMilliseconds(150);
        play();
        while (DateTime.UtcNow < end)
        {
            Settle(window);
            var picture = Grab(window);
            if (!seen.Any(old => Same(old, picture)) && !Same(picture, rest))
            {
                seen.Add(picture);
                Save(picture, pictures, $"{name}-{seen.Count}");
            }

            Wait(Sample);
        }

        Settle(window);
        var back = Same(Grab(window), rest);
        var stepped = seen.Count <= frames;
        lines.Add($"{name}: {seen.Count} pictures for {(frames == int.MaxValue ? "a letter each" : frames + " frames")}, back at rest {back}");
        return back && stepped && seen.Count > 0;
    }

    private static void Settle(Window window) =>
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    /// What the window draws, read from WPF's own software drawing at the scale of the screen. The
    /// probe of wave 1 found it equal to a copy of the screen, pixel for pixel, and it can be read
    /// while the screen is locked.
    private static BitmapSource Grab(Window window)
    {
        var scale = VisualTreeHelper.GetDpi(window);
        var root = (FrameworkElement)window.Content;
        var picture = new RenderTargetBitmap(
            (int)Math.Round(root.ActualWidth * scale.DpiScaleX), (int)Math.Round(root.ActualHeight * scale.DpiScaleY),
            scale.PixelsPerInchX, scale.PixelsPerInchY, PixelFormats.Pbgra32);
        var ground = new DrawingVisual();
        using (var dc = ground.RenderOpen())
        {
            dc.DrawRectangle(window.Background, null, new Rect(root.RenderSize));
        }

        picture.Render(ground);
        picture.Render(root);
        picture.Freeze();
        return picture;
    }

    private static uint[] Pixels(BitmapSource picture)
    {
        var pixels = new uint[picture.PixelWidth * picture.PixelHeight];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return pixels;
    }

    private static bool Same(BitmapSource a, BitmapSource b) =>
        a.PixelWidth == b.PixelWidth && a.PixelHeight == b.PixelHeight && Pixels(a).AsSpan().SequenceEqual(Pixels(b));

    /// A band inside the mass, clear of its cut corner and of the hole at its foot.
    private static Int32Rect Inside(FrameworkElement mass, Window window, double scale)
    {
        var at = mass.TranslatePoint(new Point(0, 0), (FrameworkElement)window.Content);
        return new Int32Rect((int)Math.Ceiling(at.X * scale) + 2, (int)Math.Ceiling(at.Y * scale) + 2, (int)(mass.ActualWidth * scale * 0.6), (int)(mass.ActualHeight * scale * 0.3));
    }

    private static int Colours(BitmapSource picture, Int32Rect area)
    {
        var pixels = Pixels(picture);
        var colours = new HashSet<uint>();
        for (var y = area.Y; y < area.Y + area.Height; y++)
        {
            for (var x = area.X; x < area.X + area.Width; x++)
            {
                colours.Add(pixels[y * picture.PixelWidth + x]);
            }
        }

        return colours.Count;
    }

    private static void Save(BitmapSource picture, string folder, string name)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
