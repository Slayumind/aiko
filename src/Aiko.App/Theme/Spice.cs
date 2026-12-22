using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace Aiko.App;

/// The spices of Keyline (fx.css): short moves that play once and leave the element at rest. Each
/// lasts MotionScreen and goes in whole frames with no tween between them, as steps(1, end) on the
/// web: a frame is a still state, so software rendering never draws a blurred middle. With motion
/// off the end state comes at once. A second call on the same element ends the first.
///
///   Snap    the thing that changed lands in SnapFrames steps: shifted by Shift on a plate of Ink. A
///           thing with a picture on it has no plate: its owner moves it, and nothing else changes.
///   Glitch  a sign or a short word breaks once: GlitchFrames steps, copies ShiftSmall apart.
///   Cut     a mass or a picture opens from its left edge in CutFrames steps.
///   Type    the head of a new screen is set letter by letter.
internal static class Spice
{
    private static readonly DependencyProperty RunningProperty = DependencyProperty.RegisterAttached(
        "Running", typeof(Action), typeof(Spice));

    /// The open share of each frame of Cut before the last, which shows all (fx.css: 0, 42, 84 %).
    private static readonly double[] CutOpen = [0, 0.42, 0.84];

    /// How far a broken word moves and where its copies stand, frame by frame (fx.css kx-glitch):
    /// the word in ShiftSmall, the copies in ShiftSmall on either side, then one copy, then rest.
    /// Where a broken word is split: the first frame shows the part above, the second the part below
    /// (fx.css: 45 % of its height).
    private const double GlitchSplit = 45 / 100.0;

    private static readonly (double Word, double Copies, bool Both)[] GlitchMoves = [(-1, 1, true), (2.0 / 3, -2.0 / 3, true), (0, 1.0 / 3, false)];

    public static void Snap(FrameworkElement element)
    {
        var frames = Frames("SnapFrames");
        var shift = Tokens.Get<double>("Shift");
        var plate = Plate.Of(element);
        Play(element, frames, frame =>
        {
            var shifted = frame < frames - 1;
            element.RenderTransform = shifted ? new TranslateTransform(-shift, 0) : Transform.Identity;
            plate.Show(shifted);
        }, () =>
        {
            element.RenderTransform = Transform.Identity;
            plate.Show(false);
        });
    }

    /// Snap with no plate, for a thing its owner moves by itself, such as a window: move is told how far
    /// it stands from its place in each frame, and 0 at the end.
    public static void Snap(FrameworkElement element, Action<double> move)
    {
        var frames = Frames("SnapFrames");
        var shift = Tokens.Get<double>("Shift");
        Play(element, frames, frame => move(frame < frames - 1 ? shift : 0), () => move(0));
    }

    /// Ends the move that still plays on the element, if any: it is at rest at once.
    public static void End(FrameworkElement element) => (element.GetValue(RunningProperty) as Action)?.Invoke();

    public static void Glitch(FrameworkElement element)
    {
        var small = Tokens.Get<double>("ShiftSmall");
        var copies = Copies.Of(element);
        Play(element, Frames("GlitchFrames"), frame =>
        {
            var move = GlitchMoves[Math.Min(frame, GlitchMoves.Length - 1)];
            element.RenderTransform = new TranslateTransform(Math.Round(move.Word * small), 0);
            element.Clip = frame switch
            {
                0 => Band(element, 0, GlitchSplit),
                1 => Band(element, GlitchSplit, 1),
                _ => null,
            };
            copies.Show(Math.Round(move.Copies * small), move.Both, element.Clip);
        }, () =>
        {
            element.RenderTransform = Transform.Identity;
            element.Clip = null;
            copies.Hide();
        });
    }

    public static void Cut(FrameworkElement element)
    {
        var frames = Frames("CutFrames");
        Play(element, frames, frame =>
        {
            var open = CutOpen[Math.Min(frame, CutOpen.Length - 1)];
            var scale = VisualTreeHelper.GetDpi(element).PixelsPerDip;
            // The edge stands on a whole pixel of the screen, so each frame is sharp.
            var width = Math.Round(element.ActualWidth * open * scale) / scale;
            element.Clip = new RectangleGeometry(new Rect(0, 0, width, element.ActualHeight));
        }, () => element.Clip = null);
    }

    public static void Type(Head head) => Type(head, () => head.Text, text => head.Text = text);

    public static void Type(TextBlock block) => Type(block, () => block.Text, text => block.Text = text);

    private static void Type(FrameworkElement element, Func<string> read, Action<string> write)
    {
        var text = read();
        if (text.Length == 0)
        {
            return;
        }

        // A frame of the screen at a time, about 60 a second; the whole word lands within MotionScreen.
        var total = Motion.Screen.TimeSpan.TotalMilliseconds;
        var frames = Math.Max(1, (int)Math.Ceiling(total / Motion.HoldFrame.TotalMilliseconds));
        Play(element, frames, frame => write(text[..(int)Math.Ceiling(text.Length * (frame + 1.0) / frames)]), () => write(text));
    }

    private static int Frames(string token) => (int)Tokens.Get<double>(token);

    private static Geometry Band(FrameworkElement element, double top, double bottom) =>
        new RectangleGeometry(new Rect(-element.ActualWidth, element.ActualHeight * top, element.ActualWidth * 3, element.ActualHeight * (bottom - top)));

    /// Plays frames 0 … count - 1, one every MotionScreen / count, then the rest state. No timer is
    /// left when it ends.
    private static void Play(FrameworkElement element, int count, Action<int> frame, Action rest)
    {
        End(element);
        if (!Motion.IsOn || count < 1)
        {
            rest();
            return;
        }

        var shown = 0;
        var timer = new DispatcherTimer(DispatcherPriority.Render, element.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(Motion.Screen.TimeSpan.TotalMilliseconds / count),
        };

        void Finish()
        {
            timer.Stop();
            element.ClearValue(RunningProperty);
            rest();
        }

        timer.Tick += (_, _) =>
        {
            shown++;
            if (shown >= count)
            {
                Finish();
                return;
            }

            frame(shown);
        };
        element.SetValue(RunningProperty, (Action)Finish);
        frame(0);
        timer.Start();
    }

    /// The plate of Ink under a thing that lands, with its words in Background while it is shifted.
    private sealed class Plate(FrameworkElement element)
    {
        private readonly Brush? _background = Read(element, "Background");
        private readonly Brush? _foreground = Read(element, "Foreground");

        public static Plate Of(FrameworkElement element) => new(element);

        public void Show(bool on)
        {
            Write(element, "Background", on ? Tokens.Brush("Ink") : _background);
            Write(element, "Foreground", on ? Tokens.Brush("Background") : _foreground);
        }

        private static Brush? Read(FrameworkElement element, string name) =>
            element.GetType().GetProperty(name)?.GetValue(element) as Brush;

        private static void Write(FrameworkElement element, string name, Brush? brush) =>
            element.GetType().GetProperty(name)?.SetValue(element, brush);
    }

    /// The two coloured copies of a broken word: Pulse on one side and Positive on the other, each
    /// the shape of the element, drawn over it in its adorner layer.
    private sealed class Copies(FrameworkElement element) : Adorner(element)
    {
        private double _offset;
        private bool _both;
        private Geometry? _clip;

        public static Copies Of(FrameworkElement element)
        {
            var copies = new Copies(element) { IsHitTestVisible = false };
            AdornerLayer.GetAdornerLayer(element)?.Add(copies);
            return copies;
        }

        public void Show(double offset, bool both, Geometry? clip)
        {
            (_offset, _both, _clip) = (offset, both, clip);
            InvalidateVisual();
        }

        public void Hide() => AdornerLayer.GetAdornerLayer(AdornedElement)?.Remove(this);

        protected override void OnRender(DrawingContext dc)
        {
            if (_offset == 0)
            {
                return;
            }

            var shape = new VisualBrush(AdornedElement) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
            var size = AdornedElement.RenderSize;
            if (_clip is not null)
            {
                dc.PushClip(_clip);
            }

            Copy(dc, shape, size, _offset, "Pulse");
            if (_both)
            {
                Copy(dc, shape, size, -_offset, "Positive");
            }

            if (_clip is not null)
            {
                dc.Pop();
            }
        }

        private static void Copy(DrawingContext dc, Brush shape, Size size, double x, string colour)
        {
            dc.PushTransform(new TranslateTransform(x, 0));
            dc.PushOpacityMask(shape);
            dc.DrawRectangle(Tokens.Brush(colour), null, new Rect(size));
            dc.Pop();
            dc.Pop();
        }
    }
}
