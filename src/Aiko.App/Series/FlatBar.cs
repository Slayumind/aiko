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
/// Free is a place of the norm that nobody took: a thin line of BarTrack across the middle.
sealed record FlatDivision(Brush Brush, int Level, double Width = 1, bool Dim = false, string? Tip = null, object? Tag = null, string? Group = null, bool Free = false);

/// A flat bar (D-550, D-551, Keyline): divisions as plain fills with BarGap between them, and
/// GroupGap between two groups, such as two decks, so they read apart without colour too. No frame,
/// no glow, no corners. A division is never filled in part: it shows its colour at the opacity of
/// its step, StepOpen, StepQuarter, StepHalf, StepMost or whole. A free place of the norm is a thin
/// line of BarTrack across the middle, and an empty bar is a line of BarTrack at its foot. Plan norm bars, criteria, checklists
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
    private static readonly double[] StepShare =
        [Tokens.Get<double>("StepOpen"), Tokens.Get<double>("StepQuarter"), Tokens.Get<double>("StepHalf"), Tokens.Get<double>("StepMost"), 1.0];

    private static readonly double GroupGap = Tokens.Get<double>("GroupGap");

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

    /// One gap between every two divisions, groups too: a column of the dashboard, where the colour
    /// tells the decks apart (release Cyberlution). Null keeps BarGap inside a group and GroupGap
    /// between groups.
    public double? Step
    {
        get => _step;
        set
        {
            _step = value;
            InvalidateVisual();
        }
    }

    private double? _step;

    /// The divisions run down from the top instead of from the left: a column of the dashboard.
    public Orientation Orientation { get; init; } = Orientation.Horizontal;

    /// The ground under the bar, for the hit test of the gaps.
    public Brush Background { get; init; }

    public event Action<FlatDivision>? DivisionClicked;

    /// A free place of the norm that nobody took.
    public static FlatDivision Free(double width = 1) => new(Tokens.Brush("BarTrack"), StepBars.Levels - 1, width, Free: true);

    /// The divisions of a column laid out by the core: groupOf gives the colour of a group, lit
    /// whether a block stays in its colour while something is selected.
    public static IReadOnlyList<FlatDivision> From(IReadOnlyList<BarBlock> blocks, Func<string, Brush> groupOf, Func<BarBlock, bool>? lit = null) =>
        [.. blocks.Select(block => block.Free
            ? Free(block.Width)
            : new FlatDivision(groupOf(block.Group!), block.Level, block.Width, Dim: lit is not null && !lit(block), Tag: block, Group: block.Group))];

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
        var scale = across ? grid.ScaleX : grid.ScaleY;
        _tight = Tightness(length * scale, scale);
        var gaps = Enumerable.Range(1, _divisions.Count - 1).Sum(GapBefore);
        var room = Math.Max(0, length - gaps);
        var from = 0.0;
        var freeLine = PixelGrid.Line(EmptyLine, across ? grid.ScaleY : grid.ScaleX);
        for (var at = 0; at < _divisions.Count; at++)
        {
            var division = _divisions[at];
            from += at == 0 ? 0 : GapBefore(at);
            var size = units <= 0 ? 0 : room * division.Width / units;
            var box = across ? new Rect(from, 0, size, thickness) : new Rect(0, from, thickness, size);
            var snapped = Snap(grid, box);
            _boxes.Add(snapped);
            var middle = (thickness - freeLine) / 2;
            var fill = !division.Free ? snapped
                : Snap(grid, across ? new Rect(box.X, middle, box.Width, freeLine) : new Rect(middle, box.Y, freeLine, box.Height));
            FillOnPixels(drawingContext, _brushes[at], fill);
            if (division.Dim)
            {
                FillOnPixels(drawingContext, Spotlight.ShadeBrush, fill);
            }

            if (_spot is not null && division.Group != _spot)
            {
                FillOnPixels(drawingContext, _veil, fill);
            }

            from += size;
        }
    }

    /// How far the gaps give way so that every division keeps at least one pixel of the screen: 0 the
    /// gaps of the tokens, 1 one pixel each, 2 none inside a group and one pixel between groups.
    /// A division is always one item, so in a full column the gaps go first (Keyline).
    private int _tight;
    private double _pixel = 1;

    private int Tightness(double pixels, double scale)
    {
        _pixel = 1 / scale;
        var count = _divisions.Count;
        var changes = Enumerable.Range(1, Math.Max(0, count - 1)).Count(at => Splits(at));
        double Room(double inside, double between) => pixels - ((count - 1 - changes) * inside) - (changes * between);
        if (Room(Math.Round((Step ?? Gap) * scale), Math.Round(GroupGap * scale)) >= count)
        {
            return 0;
        }

        return Room(1, 1) >= count ? 1 : 2;
    }

    /// Whether one group of divisions ends before this one and another begins.
    private bool Splits(int at)
    {
        var (before, after) = (_divisions[at - 1], _divisions[at]);
        return Step is null && !before.Free && !after.Free && before.Group != after.Group;
    }

    /// The gap before a division: GroupGap where one group ends and another begins, BarGap inside a
    /// group and next to a free place, Step everywhere when it is set; less when the bar is tight
    /// (Tightness).
    private double GapBefore(int at) => _tight switch
    {
        0 => Splits(at) ? GroupGap : Step ?? Gap,
        1 => _pixel,
        _ => Splits(at) ? _pixel : 0,
    };

    /// The brush of a division at its step: its own colour at the opacity of the step, as the mockup
    /// lays it over the ground.
    private static Brush BrushOf(FlatDivision division)
    {
        if (division.Free || division.Brush is not SolidColorBrush solid)
        {
            return division.Brush;
        }

        var brush = new SolidColorBrush(solid.Color) { Opacity = StepShare[Math.Clamp(division.Level, 0, StepShare.Length - 1)] };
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
