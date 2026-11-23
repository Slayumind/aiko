using System.Windows;
using System.Windows.Controls;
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
        Put(grid, 4, Small(Strings.ArchiveColumnRelease));
        var when = Small(Strings.ArchiveColumnWhen);
        when.HorizontalAlignment = HorizontalAlignment.Right;
        Put(grid, 6, when);
        return new PixelBorder
        {
            Height = OfficeArchiveView.HeaderHeight,
            Padding = new Thickness(20, 0, 12, 0),
            BorderBrush = Tokens.Brush("Hairline"),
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
        if (_entry is null)
        {
            Content = null;
            return;
        }

        if (_entry.Card is not { } card)
        {
            var month = new ArchiveMonthRow();
            month.Show(_entry.Month);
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

        var restore = Icon(Glyph.Draw("rotate-left", GlyphSize.Medium, "Muted"));
        restore.ToolTip = Strings.ArchiveRestoreTip;
        restore.Click += (_, _) => _entry?.Owner.Restore(card);
        var trashIcon = Glyph.Draw("trash", GlyphSize.Medium, "Muted");
        var trash = Icon(trashIcon);
        trash.ToolTip = Strings.ArchiveDeleteTip;
        trash.MouseEnter += (_, _) => trashIcon.Fill = trashIcon.Stroke = Tokens.Brush("Destructive");
        trash.MouseLeave += (_, _) => trashIcon.Fill = trashIcon.Stroke = Tokens.Brush("Muted");
        trash.Click += (_, _) => _entry?.Owner.AskDelete(card);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(restore);
        actions.Children.Add(trash);
        _actions = actions;
        Put(grid, 8, actions);

        _face = new PixelBorder
        {
            Height = ArchiveRows.CardHeight,
            Padding = new Thickness(20, 0, 12, 0),
            BorderBrush = Tokens.Brush("RowLine"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = grid,
        };
        Content = _face;
        Light(_hover && IsMouseOver);
    }

    /// The row is lit under the mouse and while its delete dialog is open; then the actions show.
    private void Light(bool hover)
    {
        _hover = hover;
        if (_face is null || _actions is null)
        {
            return;
        }

        var on = hover || (_entry?.Card is { } card && _owner?.Asked == card.Number);
        _face.Background = on ? Tokens.Brush("Raised") : Tokens.Brush("Background");
        _actions.Opacity = on ? 1 : 0;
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
        Padding = new Thickness(20, 8, 20, 4);
        Background = Tokens.Brush("Background");
        BorderBrush = Tokens.Brush("RowLine");
        BorderThickness = new Thickness(0, 0, 0, 1);
        var row = new DockPanel();
        DockPanel.SetDock(_count, Dock.Right);
        row.Children.Add(_count);
        row.Children.Add(_name);
        Child = row;
    }

    public void Show(ArchiveMonth month)
    {
        var name = month.Month == DateOnly.MinValue ? "—" : month.Month.ToString("MMMM yyyy", OfficeLook.Culture);
        _name.Text = Strings.Language == StringLanguage.Russian ? name.ToLower(OfficeLook.Culture) : name;
        _count.Text = month.Cards.Count.ToString(OfficeLook.Culture);
    }
}
