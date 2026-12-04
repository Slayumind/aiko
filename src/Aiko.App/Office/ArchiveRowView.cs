using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// One line of the archive table, built from the entry it is given. The panel reuses lines as the
/// table scrolls, so a line draws itself again whenever its entry changes.
sealed class ArchiveRowView : ContentControl
{
    private ArchiveEntry? _entry;
    private OfficeArchiveView? _owner;
    private PixelBorder? _face;
    private FrameworkElement? _light;
    private FrameworkElement? _actions;
    private bool _hover;

    public ArchiveRowView()
    {
        Focusable = false;
        DataContextChanged += (_, _) => Build();
        MouseEnter += (_, _) => Light(hover: true);
        MouseLeave += (_, _) => Light(hover: false);
        Loaded += (_, _) => Follow(_entry?.Owner);
        Unloaded += (_, _) => Follow(null);
    }

    /// The same columns as a card line: card, deck, release, the day, and room for the actions.
    public static Grid Columns()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foreach (var width in new[] { 12, 130, 12, 150, 12, 60, 12, 64 })
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
        }

        return grid;
    }

    /// The titles of the columns over the table.
    public static FrameworkElement Header()
    {
        var grid = Columns();
        Put(grid, 0, Small(Strings.ArchiveColumnCard));
        Put(grid, 2, Small(Strings.ArchiveColumnDeck));
        Put(grid, 4, Small(Strings.OfficeChipRelease));
        var when = Small(Strings.ArchiveColumnWhen);
        when.HorizontalAlignment = HorizontalAlignment.Right;
        Put(grid, 6, when);
        return new PixelBorder
        {
            Height = OfficeArchiveView.HeaderHeight,
            Padding = new Thickness(OfficeParts.Gutter, 0, 12, 0),
            BorderBrush = Tokens.Brush("RowLine"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Background = Tokens.Brush("Background"),
            Child = grid,
        };
    }

    private void Build()
    {
        _entry = DataContext as ArchiveEntry;
        Follow(_entry?.Owner);
        _actions = null;
        _face = null;
        _light = null;
        if (_entry is null)
        {
            Content = null;
            return;
        }

        if (_entry.Card is not { } card)
        {
            var month = new ArchiveMonthRow();
            if (_entry.Environment is { } name)
            {
                month.ShowEnvironment(name, _entry.Found);
            }
            else
            {
                month.Show(_entry.Month);
            }

            Content = month;
            return;
        }

        var grid = Columns();
        var title = Text(card.Title, "TextBody", "Ink", FontWeights.Normal);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.ToolTip = card.Title;
        Put(grid, 0, title);

        var deck = new DockPanel();
        var icon = OfficeLook.DeckIcon(_entry.Deck, GlyphSize.Medium);
        icon.Margin = new Thickness(0, 0, 10, 0);
        DockPanel.SetDock(icon, Dock.Left);
        deck.Children.Add(icon);
        deck.Children.Add(Trimmed(_entry.Deck?.Name ?? card.Deck ?? "—", "TextBody"));
        Put(grid, 2, deck);

        Put(grid, 4, Trimmed(_entry.Release ?? "—", "TextBody"));

        var day = Text(card.ArchivedAt is { } at ? at.ToString(Strings.Language == StringLanguage.Russian ? "dd.MM" : "MMM d", OfficeLook.Culture) : "—", "TextBody", "QuietText", FontWeights.Normal);
        day.HorizontalAlignment = HorizontalAlignment.Right;
        Put(grid, 6, day);

        var restore = IconAction("rotate-left", Strings.ArchiveRestoreTip, () => _entry?.Owner.Restore(_entry.Store, card), ActionSize.Row);
        var trash = IconAction("trash", Strings.ArchiveDeleteTip, () => _entry?.Owner.AskDelete(_entry.Store, card), ActionSize.Row, hoverTone: "Destructive");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(restore);
        actions.Children.Add(trash);
        _actions = actions;
        Put(grid, 8, actions);

        _face = new PixelBorder
        {
            Height = ArchiveRows.CardHeight,
            Padding = new Thickness(OfficeParts.Gutter, 0, 12, 0),
            BorderBrush = Tokens.Brush("RowLine"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Background = Brushes.Transparent,
            Child = grid,
        };
        _light = Hover.Light();
        Hover.Brighten(grid, _light);
        Content = _face;
        Light(_hover && IsMouseOver, now: true);
    }

    /// The row is lit under the mouse and while its delete dialog is open: its words grow brighter
    /// and the actions show (D-540). The light fades as every hover does; a row drawn anew for
    /// another entry takes it at once.
    private void Light(bool hover, bool now = false)
    {
        _hover = hover;
        if (_light is null || _actions is null)
        {
            return;
        }

        var on = hover || (_entry?.Card is { } card && _owner?.Asked == (_entry.Store, card.Number));
        if (now)
        {
            _light.BeginAnimation(OpacityProperty, null);
            _light.Opacity = on ? 1 : 0;
            _actions.BeginAnimation(OpacityProperty, null);
            _actions.Opacity = on ? 1 : 0;
            return;
        }

        Hover.Fade(_light, on);
        Fade(_actions, on);
    }

    /// Listens to the view this row belongs to now, and to no other.
    private void Follow(OfficeArchiveView? owner)
    {
        if (ReferenceEquals(owner, _owner))
        {
            return;
        }

        if (_owner is not null)
        {
            _owner.RowsChanged -= Relight;
        }

        _owner = owner;
        if (_owner is not null)
        {
            _owner.RowsChanged += Relight;
        }
    }

    private void Relight() => Light(_hover && IsMouseOver);

    private static TextBlock Small(string text) => Text(text, "TextTiny", "QuietText", FontWeights.Normal);

    private static TextBlock Trimmed(string text, string size)
    {
        var line = Text(text, size, "QuietText", FontWeights.Normal);
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        line.ToolTip = text;
        return line;
    }

    private static void Put(Grid grid, int column, UIElement child)
    {
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }
}

/// The name of a month and how many cards it holds: a line of the table, and the same line held
/// over the top of the table while it scrolls.
sealed class ArchiveMonthRow : PixelBorder
{
    private readonly TextBlock _name = Text("", "TextTiny", "Muted", FontWeights.Normal);
    private readonly TextBlock _count = Text("", "TextTiny", "QuietText", FontWeights.Normal);

    public ArchiveMonthRow()
    {
        Height = ArchiveRows.MonthHeight;
        Padding = new Thickness(OfficeParts.Gutter, 8, OfficeParts.Gutter, 4);
        Background = Tokens.Brush("Background");
        BorderBrush = Tokens.Brush("RowLine");
        BorderThickness = new Thickness(0, 0, 0, 1);
        var row = new DockPanel();
        DockPanel.SetDock(_count, Dock.Right);
        row.Children.Add(_count);
        row.Children.Add(_name);
        Child = row;
    }

    /// The name of an environment over its months, in Ink so it stands apart from a month (D-528).
    public void ShowEnvironment(string name, int count)
    {
        _name.Text = name;
        _name.Foreground = Tokens.Brush("Ink");
        _count.Text = count.ToString(OfficeLook.Culture);
    }

    public void Show(ArchiveMonth month)
    {
        _name.Foreground = Tokens.Brush("Muted");
        var name = month.Month == DateOnly.MinValue ? "—" : month.Month.ToString("MMMM yyyy", OfficeLook.Culture);
        _name.Text = Strings.Language == StringLanguage.Russian ? name.ToLower(OfficeLook.Culture) : name;
        _count.Text = month.Cards.Count.ToString(OfficeLook.Culture);
    }
}
