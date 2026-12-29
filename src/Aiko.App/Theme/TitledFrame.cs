using System.Windows;
using System.Windows.Media;

namespace Aiko.App;

/// A thin frame with a title in a gap of its top line, and an optional second label at the right
/// end of that line. The terminal, the editor and the floating panels use it (D-437, D-441).
internal sealed class TitledFrame : PixelElement
{
    private const double TitleLeft = 14;
    private const double GapAroundLabel = 6;

    private readonly List<UIElement> _parts = [];
    private UIElement? _title;
    private UIElement? _aside;
    private UIElement? _content;
    private UIElement? _backdrop;

    public Thickness Padding { get; init; } = new(12, 8, 12, 10);

    public Brush Line
    {
        get => _line;
        set
        {
            _line = value;
            InvalidateVisual();
        }
    }

    private Brush _line = Tokens.Brush("Hairline");

    public UIElement? Title
    {
        get => _title;
        set => Replace(ref _title, value);
    }

    public UIElement? Aside
    {
        get => _aside;
        set => Replace(ref _aside, value);
    }

    public UIElement? Content
    {
        get => _content;
        set => Replace(ref _content, value);
    }

    /// What lies inside the lines, under the content and the padding: the red fill of a hold
    /// (HoldStrip). It reaches every line of the frame.
    public UIElement? Backdrop
    {
        get => _backdrop;
        set => Replace(ref _backdrop, value);
    }

    /// Styles and resources of the window reach the content through this list.
    protected override System.Collections.IEnumerator LogicalChildren => _parts.GetEnumerator();

    protected override int VisualChildrenCount => _parts.Count;

    protected override Visual GetVisualChild(int index) => _parts[index];

    /// The way from each edge of the content to the line of the frame. A scroll bar goes this far out
    /// of the content, so it touches the frame while the text keeps the padding.
    public Thickness RoomToLine()
    {
        var grid = PixelGrid.Of(this);
        var top = LabelHeight();
        return new Thickness(
            Padding.Left + 1 - grid.OnePixelX,
            top + Padding.Top - grid.SnapY(top / 2) - grid.OnePixelY,
            Padding.Right + 1 - grid.OnePixelX,
            Padding.Bottom + 1 - grid.OnePixelY);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _backdrop?.Measure(default);
        MeasureLabels(availableSize.Width);
        var top = LabelHeight();
        var sides = Padding.Left + Padding.Right + 2;
        var ends = top + Padding.Top + Padding.Bottom + 1;
        _content?.Measure(new Size(Math.Max(0, availableSize.Width - sides), Math.Max(0, availableSize.Height - ends)));
        var inside = _content?.DesiredSize ?? default;
        return new Size(inside.Width + sides, inside.Height + ends);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var top = LabelHeight();

        // Each label stands in the middle of the band of the taller one, so the two read on one
        // line with the rule between them.
        double Middle(UIElement label) => Math.Round((top - label.DesiredSize.Height) / 2);
        if (_title is not null)
        {
            _title.Arrange(new Rect(new Point(TitleLeft, Middle(_title)), _title.DesiredSize));
        }

        if (_aside is not null)
        {
            var left = Math.Max(0, finalSize.Width - TitleLeft - _aside.DesiredSize.Width);
            _aside.Arrange(new Rect(new Point(left, Middle(_aside)), _aside.DesiredSize));
        }

        if (_backdrop is not null)
        {
            var line = top / 2;
            _backdrop.Arrange(new Rect(1, line + 1, Math.Max(0, finalSize.Width - 2), Math.Max(0, finalSize.Height - line - 2)));
        }

        _content?.Arrange(new Rect(
            Padding.Left + 1,
            top + Padding.Top,
            Math.Max(0, finalSize.Width - Padding.Left - Padding.Right - 2),
            Math.Max(0, finalSize.Height - top - Padding.Top - Padding.Bottom - 1)));
        return finalSize;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var grid = Grid();
        var left = grid.SnapX(0);
        var right = grid.SnapX(ActualWidth) - grid.OnePixelX;
        var top = grid.SnapY(LabelHeight() / 2);
        var bottom = grid.SnapY(ActualHeight) - grid.OnePixelY;

        void Across(double from, double to, double y)
        {
            if (to > from)
            {
                FillOnPixels(drawingContext, Line, new Rect(from, y, to - from, grid.OnePixelY));
            }
        }

        // The sides stand between the top and the bottom line. Over them, the see-through line was
        // drawn twice at the corners and looked brighter there.
        void Down(double x) => FillOnPixels(drawingContext, Line, new Rect(x, top + grid.OnePixelY, grid.OnePixelX, Math.Max(0, bottom - top - grid.OnePixelY)));

        var end = right + grid.OnePixelX;
        var from = left;
        if (_title is not null)
        {
            Across(from, grid.SnapX(TitleLeft - GapAroundLabel), top);
            from = grid.SnapX(TitleLeft + _title.DesiredSize.Width + GapAroundLabel);
        }

        if (_aside is not null)
        {
            var asideLeft = ActualWidth - TitleLeft - _aside.DesiredSize.Width;
            Across(from, grid.SnapX(asideLeft - GapAroundLabel), top);
            from = grid.SnapX(ActualWidth - TitleLeft + GapAroundLabel);
        }

        Across(from, end, top);
        Across(left, end, bottom);
        Down(left);
        Down(right);
    }

    /// Both labels are whole while the line has room for them. When it has not, the title keeps
    /// at least half of the line and the aside is cut first.
    private void MeasureLabels(double width)
    {
        var free = new Size(double.PositiveInfinity, double.PositiveInfinity);
        _title?.Measure(free);
        _aside?.Measure(free);
        var room = Math.Max(0, width - (2 * TitleLeft) - (_aside is null ? 0 : 2 * GapAroundLabel));
        var title = _title?.DesiredSize.Width ?? 0;
        var aside = _aside?.DesiredSize.Width ?? 0;
        if (title + aside <= room)
        {
            return;
        }

        var titleRoom = Math.Max(room - aside, Math.Min(title, room / 2));
        _title?.Measure(new Size(titleRoom, double.PositiveInfinity));
        var taken = _title?.DesiredSize.Width ?? 0;
        _aside?.Measure(new Size(Math.Max(0, room - taken), double.PositiveInfinity));
    }

    private double LabelHeight() => Math.Max(_title?.DesiredSize.Height ?? 0, _aside?.DesiredSize.Height ?? 0);

    private void Replace(ref UIElement? slot, UIElement? value)
    {
        if (slot is not null)
        {
            RemoveVisualChild(slot);
            RemoveLogicalChild(slot);
            _parts.Remove(slot);
        }

        slot = value;
        if (value is not null)
        {
            // The backdrop is drawn first, so everything else stands over it.
            _parts.Insert(ReferenceEquals(slot, _backdrop) ? 0 : _parts.Count, value);
            AddVisualChild(value);
            AddLogicalChild(value);
        }

        // The size of the frame may stay the same, and the gaps in its line must still follow.
        InvalidateMeasure();
        InvalidateVisual();
    }
}
