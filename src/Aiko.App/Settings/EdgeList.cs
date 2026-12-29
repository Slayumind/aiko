using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Aiko.App;

/// The rows of a list on a settings page (.rows of the mockup): the words keep the column of the page,
/// and the ground of the chosen row reaches both edges of the page, as every highlight of Keyline.
sealed class EdgeList : Panel
{
    private static double Gutter => Tokens.Get<double>("PageGutter");

    private ScrollViewer? _page;

    public EdgeList()
    {
        // The page may get wider while its column stays as it is: the ground follows the page.
        Loaded += (_, _) => Follow(FindPage());
        Unloaded += (_, _) => Follow(null);
    }

    /// Puts new rows in place of the old ones. The keyboard stays on the row in the same place.
    public void Put(IEnumerable<EdgeRow> rows)
    {
        var at = Children.Cast<UIElement>().ToList().FindIndex(row => row.IsKeyboardFocusWithin);
        Children.Clear();
        foreach (var row in rows)
        {
            Children.Add(row);
        }

        if (at >= 0 && Children.Count > 0)
        {
            Children[Math.Min(at, Children.Count - 1)].Focus();
        }
    }

    protected override Size MeasureOverride(Size available)
    {
        double height = 0;
        foreach (EdgeRow row in InternalChildren)
        {
            row.Column = available.Width;
            row.Measure(new Size(available.Width + (2 * Gutter), double.PositiveInfinity));
            height += row.DesiredSize.Height;
        }

        return new Size(0, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var width = Math.Max(final.Width + (2 * Gutter), (_page ?? FindPage())?.ViewportWidth ?? 0);
        double top = 0;
        foreach (UIElement row in InternalChildren)
        {
            row.Arrange(new Rect(-Gutter, top, width, row.DesiredSize.Height));
            top += row.DesiredSize.Height;
        }

        return final;
    }

    private void Follow(ScrollViewer? page)
    {
        if (_page is not null)
        {
            _page.ScrollChanged -= OnPageChanged;
        }

        _page = page;
        if (_page is not null)
        {
            _page.ScrollChanged += OnPageChanged;
            InvalidateArrange();
        }
    }

    private void OnPageChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.ViewportWidthChange != 0)
        {
            InvalidateArrange();
        }
    }

    private ScrollViewer? FindPage()
    {
        DependencyObject? up = this;
        while (up is not null and not ScrollViewer)
        {
            up = VisualTreeHelper.GetParent(up);
        }

        return (ScrollViewer?)up;
    }
}

/// One row of an EdgeList: words, a quiet word at the right of the column and quiet words under them.
/// A row that can be chosen is a stop of the keyboard; its words grow one step brighter under the
/// mouse, and the chosen one is ink on Raised.
sealed class EdgeRow : Button
{
    private readonly DockPanel _line = new() { HorizontalAlignment = HorizontalAlignment.Left };

    /// pick: what a click, Space or Enter does; null for a row that only shows.
    public EdgeRow(string words, string? aside = null, string? under = null, bool chosen = false, Action? pick = null)
    {
        Words = words;
        Under = under;
        Chosen = chosen;
        Template = Widgets.Bare();
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        FocusVisualStyle = Widgets.FocusInside;
        Focusable = pick is not null;
        System.Windows.Automation.AutomationProperties.SetName(this, string.Join(", ", new[] { words, aside, under }.OfType<string>()));

        var name = new TextBlock { Text = words, Style = SettingsStyles.Of("RowHint"), Foreground = Tokens.Brush(chosen ? "Ink" : "Muted"), TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        var gutter = Tokens.Get<double>("PageGutter");
        var room = Tokens.Get<double>("Space4");
        _line.Margin = new Thickness(gutter, room, gutter, room);
        if (under is not null)
        {
            Dock(new TextBlock { Text = under, Style = SettingsStyles.Of("QuietHint") }, System.Windows.Controls.Dock.Bottom);
        }

        if (aside is not null)
        {
            Dock(new TextBlock { Text = aside, Style = SettingsStyles.Of("QuietHint"), Margin = new Thickness(Tokens.Get<double>("Space14"), 0, 0, 0) }, System.Windows.Controls.Dock.Right);
        }

        _line.Children.Add(name);
        Content = new Border { Background = chosen ? Tokens.Brush("Raised") : Brushes.Transparent, Child = _line };
        if (pick is null)
        {
            return;
        }

        Cursor = Cursors.Hand;
        Click += (_, _) => pick();
        var light = Hover.Light();
        Hover.Brighten(name, light);
        MouseEnter += (_, _) => Hover.Fade(light, on: true);
        MouseLeave += (_, _) => Hover.Fade(light, on: false);
    }

    public string Words { get; }

    public string? Under { get; }

    public bool Chosen { get; }

    /// The width of the column of the page: the words and the quiet word keep to it.
    internal double Column
    {
        set => _line.Width = value;
    }

    private void Dock(UIElement part, Dock side)
    {
        DockPanel.SetDock(part, side);
        _line.Children.Add(part);
    }
}
