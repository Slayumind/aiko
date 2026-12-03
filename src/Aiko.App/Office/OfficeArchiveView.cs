using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The archive of all decks (D-470, D-485, D-487): a register of card, deck, release and the day it
/// was archived. Newest first, cut into months; with two environments the months of each stand
/// under its name, one environment under the other (D-528). The column titles and the month of the
/// top row stay in place while the table scrolls. The table is virtual: only the rows on screen are
/// built, so a year of the archive (about a thousand cards) opens at once.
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
    private readonly DropDown _filter = new() { MinWidth = 150, Margin = new Thickness(8, 0, 0, 0), ToolTip = Strings.OfficeFilterTip };
    private readonly Grid _table = new();
    private readonly ItemsControl _list = new() { Focusable = false };
    private readonly ArchiveMonthRow _stuck = new() { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Top };
    private readonly Grid _layer = new() { Visibility = Visibility.Collapsed };
    private readonly DockPanel _filled = new();
    private readonly TextBlock _empty = OfficeParts.Empty(Strings.ArchiveEmpty);
    private readonly TextBlock _nothing = OfficeParts.Empty("");

    private IReadOnlyList<string> _deckCodes = [];
    private string? _deck;
    private ArchiveRows _rows = ArchiveRows.Empty;
    private ScrollViewer? _scroll;

    public OfficeArchiveView(OfficeScene scene) : base(scene)
    {
        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        _root.Children.Add(Top());
        Grid.SetRow(_table, 1);
        _root.Children.Add(_table);
        Grid.SetRowSpan(_layer, 2);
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
            if (e.Key == Key.Escape && _layer.Visibility == Visibility.Visible)
            {
                CloseDialog();
                e.Handled = true;
            }
        };
    }

    public override FrameworkElement Root => _root;

    /// The card whose delete dialog is open, with its environment: its row stays lit and shows its
    /// actions.
    internal (OfficeStore Store, int Number)? Asked { get; private set; }

    public override void Refresh()
    {
        var decks = Scene.Stores
            .SelectMany(store => store.Office.Decks.Where(d => store.Archive.Cards.Any(c => string.Equals(c.Deck, d.Code, StringComparison.OrdinalIgnoreCase))))
            .ToList();
        _deckCodes = decks.Select(d => d.Code).ToList();
        _filter.Items = [Strings.OfficeAllDecks, .. decks.Select(d => d.Name)];
        if (_deck is not null && !_deckCodes.Contains(_deck, StringComparer.OrdinalIgnoreCase))
        {
            _deck = null;
        }

        _filter.SelectedIndex = _deck is null ? 0 : 1 + _deckCodes.ToList().FindIndex(c => string.Equals(c, _deck, StringComparison.OrdinalIgnoreCase));
        Fill(keepScroll: true);

        if (TryAsk is { } asked && Scene.Stores[0].Archive.Cards.FirstOrDefault(c => c.Number == asked) is { } card)
        {
            TryAsk = null;
            AskDelete(Scene.Stores[0], card);
        }
    }

    /// Brings a card back from the archive. A card that is in the Office already (a move that
    /// stopped halfway left it in both files) only leaves the archive, so its window opens: the
    /// person sees where it is.
    internal void Restore(OfficeStore store, OfficeCard card)
    {
        var there = store.Office.FindCard(card.Number) is not null;
        if (Scene.ChangeBook(store, book => OfficeArchiving.Restore(book, card.Number)).Done && there)
        {
            Scene.OpenCard(store, card.Number);
        }
    }

    /// The question before a card goes for good (D-485), the one question of the Office: a panel
    /// over the window without a scrim, with its buttons in words.
    internal void AskDelete(OfficeStore store, OfficeCard card)
    {
        CloseDialog();
        Asked = (store, card.Number);
        RowsChanged?.Invoke();

        var deck = store.Office.FindDeck(card.Deck)?.Name ?? card.Deck;
        var body = deck is null
            ? string.Format(Strings.ArchiveDeleteBodyNoDeck, card.Title)
            : string.Format(Strings.ArchiveDeleteBody, card.Title, deck);
        OfficeFields.Ask(_layer, Strings.ArchiveDeleteTitle, body, Strings.OfficeDelete, () =>
        {
            CloseDialog();
            Scene.ChangeBook(store, book => OfficeArchiving.Delete(book, card.Number, OfficeActor.Owner));
        }, CloseDialog, document: false);
    }
    /// Raised when the lit row changes, so the rows on screen draw their light again.
    internal event Action? RowsChanged;

    private void CloseDialog()
    {
        _layer.Children.Clear();
        _layer.Visibility = Visibility.Collapsed;
        if (Asked is not null)
        {
            Asked = null;
            RowsChanged?.Invoke();
        }
    }

    private FrameworkElement Top()
    {
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        right.Children.Add(SearchField());
        right.Children.Add(_filter);
        _count.VerticalAlignment = VerticalAlignment.Center;
        return OfficeHeader.Bar(_count, right);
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
            FollowBar(head);
        }));
    }

    /// The scroll bar has a column of its own beside the rows, so the titles of the columns and the
    /// month that stays on top give it the same room: their columns stay over the columns of the rows.
    private void FollowBar(FrameworkElement head)
    {
        // The width from the style: the bar may not be arranged yet when the list first scrolls.
        var bar = _scroll is { ComputedVerticalScrollBarVisibility: Visibility.Visible }
            && _scroll.Template?.FindName("PART_VerticalScrollBar", _scroll) is FrameworkElement shown
            ? shown.Width + shown.Margin.Left + shown.Margin.Right
            : 0;
        head.Margin = new Thickness(0, 0, bar, 0);
        _stuck.Margin = new Thickness(0, 0, bar, 0);
    }

    /// Fills the table from the archives of every environment, the search and the deck filter.
    private void Fill(bool keepScroll)
    {
        var all = 0;
        var inDeck = 0;
        var groups = new List<ArchiveGroup>();
        foreach (var store in Scene.Stores)
        {
            var archive = store.Archive;
            var releases = store.Office.Releases.ToDictionary(r => r.Number, r => r.Name);
            all += archive.Cards.Count;
            inDeck += _deck is null ? archive.Cards.Count : archive.Cards.Count(c => string.Equals(c.Deck, _deck, StringComparison.OrdinalIgnoreCase));
            var found = OfficeArchiving.Search(archive, _search.Text, number => releases.GetValueOrDefault(number), _deck);
            groups.Add(new ArchiveGroup(store, OfficeArchiving.Months(found), found.Count, number => releases.GetValueOrDefault(number)));
        }

        var shown = groups.Sum(g => g.Count);
        var query = _search.Text.Trim();
        _count.Text = all == 0 ? "" : query.Length == 0 ? inDeck.ToString(OfficeLook.Culture) : string.Format(Strings.ArchiveFound, shown, inDeck);

        _stuck.Visibility = Visibility.Collapsed;
        _empty.Visibility = all == 0 ? Visibility.Visible : Visibility.Collapsed;
        _filled.Visibility = all == 0 ? Visibility.Collapsed : Visibility.Visible;
        _nothing.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
        _nothing.Text = string.Format(Strings.ArchiveNothing, query);
        _list.Visibility = shown == 0 ? Visibility.Collapsed : Visibility.Visible;

        var offset = keepScroll ? _scroll?.VerticalOffset ?? 0 : 0;
        _rows = ArchiveRows.Of(this, groups, named: Scene.Stores.Count > 1);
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

    internal static readonly ResourceDictionary Controls = new()
    {
        Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
    };
}

/// One line of the archive table: the name of an environment with the cards found in it
/// (Environment set), a month, or a card.
sealed record ArchiveEntry(OfficeArchiveView Owner, OfficeStore Store, ArchiveMonth Month, OfficeCard? Card, OfficeDeck? Deck, string? Release, string? Environment = null, int Found = 0);

/// The archive of one environment as the table shows it: its months after the search and the filter.
sealed record ArchiveGroup(OfficeStore Store, IReadOnlyList<ArchiveMonth> Months, int Count, Func<int, string?> ReleaseName);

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

    /// named: the Office shows two environments, so each group of months starts with the name of its
    /// environment. A group with nothing found is left out.
    public static ArchiveRows Of(OfficeArchiveView owner, IReadOnlyList<ArchiveGroup> groups, bool named)
    {
        var entries = new List<ArchiveEntry>();
        var tops = new List<double>();
        var top = 0.0;
        foreach (var group in groups.Where(g => g.Count > 0))
        {
            var decks = group.Store.Office.Decks.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);
            if (named)
            {
                entries.Add(new ArchiveEntry(owner, group.Store, group.Months[0], null, null, null, group.Store.Environment.Name, group.Count));
                tops.Add(top);
                top += MonthHeight;
            }

            foreach (var month in group.Months)
            {
                entries.Add(new ArchiveEntry(owner, group.Store, month, null, null, null));
                tops.Add(top);
                top += MonthHeight;
                foreach (var card in month.Cards)
                {
                    var deck = card.Deck is null ? null : decks.GetValueOrDefault(card.Deck);
                    entries.Add(new ArchiveEntry(owner, group.Store, month, card, deck, card.Release is { } r ? group.ReleaseName(r) : null));
                    tops.Add(top);
                    top += CardHeight;
                }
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
