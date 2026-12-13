using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core.Series;

namespace Aiko.App;

/// One division of a flat bar: its colour at full brightness (a deck colour), its step of
/// brightness 0 to 4 (StepBars), how many divisions wide it is, and whether it is faded because
/// something else is selected. Tip is shown under the mouse. Tag is the caller's own, for a click.
/// Group is the deck of the division: Spot lights the divisions of one group and veils the rest.
sealed record FlatDivision(Brush Brush, int Level, double Width = 1, bool Dim = false, string? Tip = null, object? Tag = null, string? Group = null);

/// A flat bar (D-550, D-551): divisions as plain fills with 2 px between them, no frame, no glow,
/// no corners. A division is never filled in part: its brightness steps 30, 47, 65, 82 and 100 % of
/// its colour over the ground, as on the mockups. A free place of the norm is Raised, a faded one
/// BarTrack, and an empty bar is a line of 2 px in BarTrack. Plan norm bars, criteria, checklists
/// and dashboard columns draw with it; a column of the dashboard turns it on its side.
///
///     var bar = new FlatBar { Height = 8 };
///     bar.Show(FlatBar.From(StepBars.Layout(items, free), deck => OfficeLook.DeckBrush(deck)));
///     bar.DivisionClicked += division => Select(division.Tag);
sealed class FlatBar : PixelElement
{
    public static readonly double Gap = Tokens.Get<double>("BarGap");

    /// The room of the line of an empty bar. The line itself is one pixel of the screen at any
    /// scale, as every line of the window (D-506): two units came out three pixels at 150%.
    public const double EmptyLine = 2;

    /// A bar of a page and a bar inside a row or a small part: the tokens BarThick and BarThin (D-609).
    public static double Thick => Tokens.Get<double>("BarThick");

    public static double Thin => Tokens.Get<double>("BarThin");

    /// How much of its colour a division shows at each step; the rest is the ground.
    private static readonly double[] StepShare = [0.30, 0.47, 0.65, 0.82, 1.0];

    private IReadOnlyList<FlatDivision> _divisions = [];

    /// The brush of each division at its step, made once in Show: a drawing of the bar mixes no
    /// colour.
    private IReadOnlyList<Brush> _brushes = [];
    private readonly List<Rect> _boxes = [];

    /// The group in the light, and the veil over the divisions of every other group (Spotlight).
    private string? _spot;
    private readonly SolidColorBrush _veil = Spotlight.Veil();

    /// The divisions of one group stay and the others fade to Shaded over the hover of the window;
    /// null brings them all back. The column of decks lights a deck so (D-595).
    public void Spot(string? group, bool animate = true)
    {
        if (group is not null && group != _spot)
        {
            // Another group in the light: the veil is cut anew, once.
            _spot = group;
            InvalidateVisual();
        }

        Spotlight.Fade(_veil, veiled: group is not null, animate);
    }

    /// The words of the division under the mouse. The bar is one element with many divisions, and
    /// WPF asks an element for its tip once, as the mouse comes in, so a tip set later never showed:
    /// the bar opens its own. It stands beside the division and follows the mouse to the next one.
    private readonly ToolTip _tip;
    private readonly DispatcherTimer _rest;
    private FlatDivision? _under;

    public FlatBar()
    {
        _tip = new ToolTip { PlacementTarget = this };
        _rest = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(ToolTipService.GetInitialShowDelay(this)) };
        _rest.Tick += (_, _) =>
        {
            _rest.Stop();
            _tip.IsOpen = _under?.Tip is not null;
        };
        Height = Thick;
        Background = Brushes.Transparent;
        MouseLeftButtonUp += (_, e) =>
        {
            if (DivisionAt(e.GetPosition(this)) is { } division)
            {
                DivisionClicked?.Invoke(division);
            }
        };
        MouseMove += (_, e) => Point(e.GetPosition(this));
        MouseLeave += (_, _) => HideTip();
        PreviewMouseDown += (_, _) => HideTip();
        Unloaded += (_, _) => HideTip();
    }

    /// The divisions run down from the top instead of from the left: a column of the dashboard.
    public Orientation Orientation { get; init; } = Orientation.Horizontal;

    /// The ground under the bar, for the hit test of the gaps.
    public Brush Background { get; init; }

    public event Action<FlatDivision>? DivisionClicked;

    /// A free place of the norm that nobody took.
    public static FlatDivision Free(double width = 1) => new(Tokens.Brush("Raised"), StepBars.Levels - 1, width);

    /// The divisions of a column laid out by the core: groupOf gives the colour of a group, lit
    /// whether a block stays in its colour while something is selected.
    public static IReadOnlyList<FlatDivision> From(IReadOnlyList<BarBlock> blocks, Func<string, Brush> groupOf, Func<BarBlock, bool>? lit = null) =>
        [.. blocks.Select(block => block.Free
            ? Free(block.Width)
            : new FlatDivision(groupOf(block.Group!), block.Level, block.Width, Dim: lit is not null && !lit(block), Tag: block, Group: block.Group))];

    /// The colour of a division at its step of brightness: its own colour over the ground, mixed in
    /// OKLab as the mockups mix it.
    public static Color Stepped(Color colour, int level) =>
        Oklab.Mix(Tokens.Colour("BackgroundColor"), colour, StepShare[Math.Clamp(level, 0, StepShare.Length - 1)]);

    public void Show(IReadOnlyList<FlatDivision> divisions)
    {
        HideTip();
        _divisions = divisions;
        _brushes = [.. divisions.Select(BrushOf)];
        InvalidateVisual();
    }

    /// The mouse is over a point of the bar: the first tip waits for it to rest, the next ones come at
    /// once. A gap between two divisions keeps what was there.
    internal void Point(Point at)
    {
        if (DivisionAt(at) is not { } division || ReferenceEquals(division, _under))
        {
            return;
        }

        _under = division;
        _rest.Stop();
        if (division.Tip is not { } words)
        {
            _tip.IsOpen = false;
            return;
        }

        _tip.Content = words;
        _tip.Placement = Orientation == Orientation.Vertical ? PlacementMode.Right : PlacementMode.Bottom;
        _tip.HorizontalOffset = Orientation == Orientation.Vertical ? TipGap : 0;
        _tip.VerticalOffset = Orientation == Orientation.Vertical ? 0 : TipGap;
        _tip.PlacementRectangle = _boxes[IndexOf(division)];
        if (!_tip.IsOpen)
        {
            _rest.Start();
        }
    }

    private const double TipGap = 4;

    private int IndexOf(FlatDivision division)
    {
        var at = 0;
        while (!ReferenceEquals(_divisions[at], division))
        {
            at++;
        }

        return at;
    }

    private void HideTip()
    {
        _rest.Stop();
        _under = null;
        _tip.IsOpen = false;
    }

    /// The words the tip shows now, or null, for a check.
    internal string? TipForCheck => _tip.IsOpen ? _tip.Content as string : null;

    /// The division under a point of the bar, or null in a gap or past the end.
    public FlatDivision? DivisionAt(Point point)
    {
        for (var at = 0; at < _boxes.Count && at < _divisions.Count; at++)
        {
            if (_boxes[at].Contains(point))
            {
                return _divisions[at];
            }
        }

        return null;
    }

    /// How many times the bar was drawn, for the check of a steady light.
    internal int DrawnForCheck { get; private set; }

    protected override void OnRender(DrawingContext drawingContext)
    {
        DrawnForCheck++;
        var grid = Grid();
        drawingContext.DrawRectangle(Background, null, new Rect(RenderSize));
        _boxes.Clear();
        var across = Orientation == Orientation.Horizontal;
        var length = across ? ActualWidth : ActualHeight;
        var thickness = across ? ActualHeight : ActualWidth;
        if (_divisions.Count == 0)
        {
            var pixel = PixelGrid.Line(Tokens.Get<double>("RuleLine"), across ? grid.ScaleY : grid.ScaleX);
            var line = across ? new Rect(0, thickness - pixel, length, pixel) : new Rect(0, 0, pixel, length);
            FillOnPixels(drawingContext, Tokens.Brush("BarTrack"), Snap(grid, line));
            return;
        }

        var units = _divisions.Sum(division => division.Width);
        var room = Math.Max(0, length - (Gap * (_divisions.Count - 1)));
        var from = 0.0;
        for (var at = 0; at < _divisions.Count; at++)
        {
            var division = _divisions[at];
            var size = units <= 0 ? 0 : room * division.Width / units;
            var box = across ? new Rect(from, 0, size, thickness) : new Rect(0, from, thickness, size);
            var snapped = Snap(grid, box);
            _boxes.Add(snapped);
            FillOnPixels(drawingContext, _brushes[at], snapped);
            if (division.Dim)
            {
                FillOnPixels(drawingContext, Spotlight.ShadeBrush, snapped);
            }

            if (_spot is not null && division.Group != _spot)
            {
                FillOnPixels(drawingContext, _veil, snapped);
            }

            from += size + Gap;
        }
    }

    private static Brush BrushOf(FlatDivision division)
    {

        if (division.Brush is not SolidColorBrush solid || ReferenceEquals(division.Brush, Tokens.Brush("Raised")))
        {
            return division.Brush;
        }

        var brush = new SolidColorBrush(Stepped(solid.Color, division.Level));
        brush.Freeze();
        return brush;
    }

    /// Both edges of a box on whole pixels, so the gaps stay 2 px at every zoom.
    private static Rect Snap(PixelGrid grid, Rect box)
    {
        var left = grid.SnapX(box.Left);
        var top = grid.SnapY(box.Top);
        return new Rect(left, top, Math.Max(0, grid.SnapX(box.Right) - left), Math.Max(0, grid.SnapY(box.Bottom) - top));
    }
}

/// Mixing two colours in OKLab, as CSS color-mix(in oklab) does: the steps of brightness of the
/// mockups come out the same.
static class Oklab
{
    /// share of the second colour, 0 to 1.
    public static Color Mix(Color from, Color to, double share)
    {
        var a = ToLab(from);
        var b = ToLab(to);
        var t = Math.Clamp(share, 0, 1);
        return FromLab((a.L + ((b.L - a.L) * t), a.A + ((b.A - a.A) * t), a.B + ((b.B - a.B) * t)));
    }

    private static (double L, double A, double B) ToLab(Color colour)
    {
        double r = Linear(colour.R), g = Linear(colour.G), b = Linear(colour.B);
        var l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * b));
        var m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * b));
        var s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * b));
        return (
            (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s),
            (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s),
            (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s));
    }

    private static Color FromLab((double L, double A, double B) lab)
    {
        var l = Math.Pow(lab.L + (0.3963377774 * lab.A) + (0.2158037573 * lab.B), 3);
        var m = Math.Pow(lab.L - (0.1055613458 * lab.A) - (0.0638541728 * lab.B), 3);
        var s = Math.Pow(lab.L - (0.0894841775 * lab.A) - (1.2914855480 * lab.B), 3);
        return Color.FromRgb(
            Gamma((4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s)),
            Gamma((-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s)),
            Gamma((-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s)));
    }

    private static double Linear(byte channel)
    {
        var c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static byte Gamma(double linear)
    {
        var c = Math.Clamp(linear, 0, 1);
        var v = c <= 0.0031308 ? c * 12.92 : (1.055 * Math.Pow(c, 1 / 2.4)) - 0.055;
        return (byte)Math.Round(v * 255);
    }
}
