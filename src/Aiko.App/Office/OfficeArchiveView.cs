using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The archive of all decks of the environment (D-470, D-485, D-487): a register of card, deck,
/// release and the day it was archived. Newest first, cut into months; the column titles and the
/// month of the top row stay in place while the table scrolls. The table is virtual: only the rows
/// on screen are built, so a year of the archive (about a thousand cards) opens at once.
sealed class OfficeArchiveView : OfficeView
{
    /// For a picture of the checks: the text in the search field, and the card whose delete
    /// dialog is open. In Aiko both stay empty.
    internal static string? TrySearch { get; set; }

    internal static int? TryAsk { get; set; }

    internal const double HeaderHeight = 30;

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly TextBlock _count = Text("", "TextBody", "QuietText", FontWeights.Normal);
    private readonly TextBox _search = new();
    private readonly TextBlock _searchHint = Text(Strings.ArchiveSearch, "TextSmall", "QuietText", FontWeights.Normal);
    private readonly DropDown _filter = new() { MinWidth = 150, Margin = new Thickness(8, 0, 0, 0), ToolTip = Strings.ArchiveFilterTip };
    private readonly Grid _table = new();
    private readonly ItemsControl _list = new() { Focusable = false };
    private readonly ArchiveMonthRow _stuck = new() { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Top };
    private readonly Grid _layer = new();
    private readonly DockPanel _filled = new();
    private readonly TextBlock _empty = Quiet(Strings.ArchiveEmpty);
    private readonly TextBlock _nothing = Quiet("");

    private IReadOnlyList<string> _deckCodes = [];
    private string? _deck;
    private ArchiveRows _rows = ArchiveRows.Empty;
    private ScrollViewer? _scroll;

    public OfficeArchiveView(OfficeScene scene) : base(scene)
    {
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        _root.Children.Add(Top());
        var line = new Rule();
        Grid.SetRow(line, 1);
        _root.Children.Add(line);
        Grid.SetRow(_table, 2);
        _root.Children.Add(_table);
        Grid.SetRowSpan(_layer, 3);
        _root.Children.Add(_layer);

        BuildList();
        _search.Text = TrySearch ?? "";
        _search.TextChanged += (_, _) =>
        {
            _searchHint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Fill(keepScroll: false);
        };
        _filter.Picked += index =>
        {
            _deck = index == 0 ? null : _deckCodes.ElementAtOrDefault(index - 1);
            Fill(keepScroll: false);
        };
        _root.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _layer.Children.Count > 0)
            {
                CloseDialog();
                e.Handled = true;
            }
        };
    }

    public override FrameworkElement Root => _root;

    /// The card whose delete dialog is open: its row stays lit and shows its actions.
    internal int? Asked { get; private set; }

    public override void Refresh()
    {
        var office = Store.Office;
        var decks = office.Decks.Where(d => Store.Archive.Cards.Any(c => string.Equals(c.Deck, d.Code, StringComparison.OrdinalIgnoreCase))).ToList();
        _deckCodes = decks.Select(d => d.Code).ToList();
        _filter.Items = [Strings.ArchiveAllDecks, .. decks.Select(d => d.Name)];
        if (_deck is not null && !_deckCodes.Contains(_deck, StringComparer.OrdinalIgnoreCase))
        {
            _deck = null;
        }

        _filter.SelectedIndex = _deck is null ? 0 : 1 + _deckCodes.ToList().FindIndex(c => string.Equals(c, _deck, StringComparison.OrdinalIgnoreCase));
        Fill(keepScroll: true);

        if (TryAsk is { } asked && Store.Archive.Cards.FirstOrDefault(c => c.Number == asked) is { } card)
        {
            TryAsk = null;
            AskDelete(card);
        }
    }

    internal void Restore(OfficeCard card) =>
        Store.ChangeBook(book => OfficeArchiving.Restore(book, card.Number));

    /// The question before a card goes for good (D-485): a panel over the window without a scrim,
    /// with its buttons in words.
    internal void AskDelete(OfficeCard card)
    {
        CloseDialog();
        Asked = card.Number;
        RowsChanged?.Invoke();

        var deck = Store.Office.FindDeck(card.Deck)?.Name ?? card.Deck;
        var body = Text(deck is null
            ? string.Format(Strings.ArchiveDeleteBodyNoDeck, card.Title)
            : string.Format(Strings.ArchiveDeleteBody, card.Title, deck), "TextBody", "Muted", FontWeights.Normal);
        body.TextWrapping = TextWrapping.Wrap;
        body.Margin = new Thickness(0, 10, 0, 0);

        var cancel = Flat(Strings.Cancel, CloseDialog, ghost: false);
        var delete = Flat(Strings.ArchiveDeleteConfirm, () =>
        {
            CloseDialog();
            Store.ChangeBook(book => OfficeArchiving.Delete(book, card.Number, OfficeActor.Owner));
        }, ghost: false, danger: true);
        delete.Margin = new Thickness(8, 0, 0, 0);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        buttons.Children.Add(cancel);
        buttons.Children.Add(delete);

        var inside = new StackPanel();
        inside.Children.Add(Text(Strings.ArchiveDeleteTitle, "TextBody", "Ink", FontWeights.Medium));
        inside.Children.Add(body);
        inside.Children.Add(buttons);

        var panel = new FloatingPanel
        {
            Width = 420,
            Padding = new Thickness(20, 18, 20, 16),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 160, 0, 0),
            Child = inside,
        };
        _layer.Children.Add(panel);
        Motion.PopIn(panel, above: false);
        cancel.Focus();
    }

    /// Raised when the lit row changes, so the rows on screen draw their light again.
    internal event Action? RowsChanged;

    private void CloseDialog()
    {
        _layer.Children.Clear();
        if (Asked is not null)
        {
            Asked = null;
            RowsChanged?.Invoke();
        }
    }

    private FrameworkElement Top()
    {
        var back = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        back.Children.Add(Text(Strings.ArchiveCrumbDecks, "TextBody", "QuietText", FontWeights.Normal));
        back.MouseLeftButtonUp += (_, _) => Scene.Go(new OfficePlace(OfficePage.Decks));

        var crumb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        crumb.Children.Add(back);
        var box = Glyph.Draw("box", GlyphSize.Medium, "Ink");
        box.Margin = new Thickness(8, 0, 8, 0);
        crumb.Children.Add(box);
        crumb.Children.Add(Text(Strings.ArchiveTitle, "TextBody", "Ink", FontWeights.Medium));
        _count.Margin = new Thickness(12, 0, 0, 0);
        crumb.Children.Add(_count);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(SearchField());
        right.Children.Add(_filter);

        var top = new DockPanel { Margin = new Thickness(20, 0, 12, 0), LastChildFill = false };
        DockPanel.SetDock(right, Dock.Right);
        top.Children.Add(right);
        top.Children.Add(crumb);
        return top;
    }

    private FrameworkElement SearchField()
    {
        Field(_search);
        _search.FontSize = Tokens.Get<double>("TextSmall");
        _search.BorderThickness = new Thickness(0);
        _search.Background = Brushes.Transparent;
        _search.Padding = new Thickness(0);
        _search.VerticalContentAlignment = VerticalAlignment.Center;
        _searchHint.IsHitTestVisible = false;
        _searchHint.Visibility = (TrySearch ?? "").Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        var icon = Glyph.Draw("search", GlyphSize.Small, "QuietText");
        icon.Margin = new Thickness(0, 0, 8, 0);
        var text = new Grid();
        text.Children.Add(_searchHint);
        text.Children.Add(_search);
        var row = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(text);

        var frame = new PixelBorder
        {
            Width = 220,
            Height = 30,
            Padding = new Thickness(8, 0, 8, 0),
            BorderBrush = Tokens.Brush("Hairline"),
            BorderThickness = new Thickness(1),
            Background = Tokens.Brush("Background"),
            Cursor = Cursors.IBeam,
            Child = row,
        };
        _search.GotKeyboardFocus += (_, _) => frame.BorderBrush = Tokens.Brush("Muted");
        _search.LostKeyboardFocus += (_, _) => frame.BorderBrush = Tokens.Brush("Hairline");
        frame.MouseLeftButtonDown += (_, _) => _search.Focus();
        return frame;
    }

    private void BuildList()
    {
        var head = ArchiveRowView.Header();
        DockPanel.SetDock(head, Dock.Top);
        _filled.Children.Add(head);
        var body = new Grid();
        body.Children.Add(_nothing);
        body.Children.Add(_list);
        body.Children.Add(_stuck);
        _filled.Children.Add(body);
        _table.Children.Add(_empty);
        _table.Children.Add(_filled);

        var scroll = new FrameworkElementFactory(typeof(ScrollViewer));
        scroll.SetValue(FrameworkElement.StyleProperty, Controls["QuietScroll"]);
        scroll.SetValue(ScrollViewer.CanContentScrollProperty, true);
        scroll.SetValue(UIElement.FocusableProperty, false);
        scroll.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        _list.Template = new ControlTemplate(typeof(ItemsControl)) { VisualTree = scroll };
        _list.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
        _list.ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(ArchiveRowView)) };
        VirtualizingPanel.SetIsVirtualizing(_list, true);
        VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(_list, ScrollUnit.Pixel);
        _list.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) =>
        {
            _scroll = e.OriginalSource as ScrollViewer ?? _scroll;
            StickMonth(e.VerticalOffset);
        }));
    }

    /// Fills the table from the archive, the search and the deck filter.
    private void Fill(bool keepScroll)
    {
        var office = Store.Office;
        var archive = Store.Archive;
        var releases = office.Releases.ToDictionary(r => r.Number, r => r.Name);
        string? ReleaseName(int number) => releases.GetValueOrDefault(number);

        var inDeck = _deck is null ? archive.Cards.Count : archive.Cards.Count(c => string.Equals(c.Deck, _deck, StringComparison.OrdinalIgnoreCase));
        var found = OfficeArchiving.Search(archive, _search.Text, ReleaseName, _deck);
        var query = _search.Text.Trim();
        _count.Text = archive.Cards.Count == 0 ? "" : query.Length == 0 ? inDeck.ToString(OfficeLook.Culture) : string.Format(Strings.ArchiveFound, found.Count, inDeck);

        _stuck.Visibility = Visibility.Collapsed;
        _empty.Visibility = archive.Cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _filled.Visibility = archive.Cards.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _nothing.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _nothing.Text = string.Format(Strings.ArchiveNothing, query);
        _list.Visibility = found.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        var offset = keepScroll ? _scroll?.VerticalOffset ?? 0 : 0;
        _rows = ArchiveRows.Of(this, OfficeArchiving.Months(found), office, ReleaseName);
        _list.ItemsSource = _rows.Entries;
        if (_scroll is { } scroll)
        {
            scroll.ScrollToVerticalOffset(Math.Min(offset, _rows.Height));
        }
    }

    /// The month of the row at the top of the table stays over it while it scrolls.
    private void StickMonth(double offset)
    {
        if (offset <= 0 || _rows.MonthAt(offset) is not { } month)
        {
            _stuck.Visibility = Visibility.Collapsed;
            return;
        }

        _stuck.Show(month);
        _stuck.Visibility = Visibility.Visible;
    }

    private static TextBlock Quiet(string text)
    {
        var line = Text(text, "TextSmall", "QuietText", FontWeights.Normal);
        line.TextWrapping = TextWrapping.Wrap;
        line.MaxWidth = 520;
        line.HorizontalAlignment = HorizontalAlignment.Left;
        line.VerticalAlignment = VerticalAlignment.Top;
        line.Margin = new Thickness(20, 18, 20, 18);
        return line;
    }

    internal static readonly ResourceDictionary Controls = new()
    {
        Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
    };
}

/// One line of the archive table: a month or a card.
sealed record ArchiveEntry(OfficeArchiveView Owner, ArchiveMonth Month, OfficeCard? Card, OfficeDeck? Deck, string? Release);

/// The lines of the table with the place of each, so the month at any scroll offset is known
/// without asking the panel which rows it built.
sealed class ArchiveRows
{
    public const double MonthHeight = 30;

    public const double CardHeight = 36;

    public static readonly ArchiveRows Empty = new([], []);

    private readonly double[] _tops;

    private ArchiveRows(IReadOnlyList<ArchiveEntry> entries, double[] tops)
    {
        Entries = entries;
        _tops = tops;
    }

    public IReadOnlyList<ArchiveEntry> Entries { get; }

    public double Height => Entries.Count == 0 ? 0 : _tops[^1] + (Entries[^1].Card is null ? MonthHeight : CardHeight);

    public static ArchiveRows Of(OfficeArchiveView owner, IReadOnlyList<ArchiveMonth> months, OfficeData office, Func<int, string?> releaseName)
    {
        var decks = office.Decks.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);
        var entries = new List<ArchiveEntry>();
        var tops = new List<double>();
        var top = 0.0;
        foreach (var month in months)
        {
            entries.Add(new ArchiveEntry(owner, month, null, null, null));
            tops.Add(top);
            top += MonthHeight;
            foreach (var card in month.Cards)
            {
                var deck = card.Deck is null ? null : decks.GetValueOrDefault(card.Deck);
                entries.Add(new ArchiveEntry(owner, month, card, deck, card.Release is { } r ? releaseName(r) : null));
                tops.Add(top);
                top += CardHeight;
            }
        }

        return new ArchiveRows(entries, [.. tops]);
    }

    /// The month of the line at this offset from the top of the table.
    public ArchiveMonth? MonthAt(double offset)
    {
        if (Entries.Count == 0)
        {
            return null;
        }

        var at = Array.BinarySearch(_tops, offset);
        var index = at >= 0 ? at : Math.Max(0, ~at - 1);
        return Entries[index].Month;
    }
}
