using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// One deck: three columns of statuses, and in each column the cards grouped by releases and goals
/// in the order of the roadmap, then the cards without a release; Done ends with the shipped
/// releases from the newest (D-477, D-478). A card opens in its own window on a click, moves by drag
/// or by its menu, and a new one starts from the "+" row of the backlog (D-468).
sealed partial class OfficeDeckView : OfficeView
{
    private static readonly CardStatus[] Statuses = [CardStatus.Backlog, CardStatus.Todo, CardStatus.Done];

    private readonly DockPanel _root = new() { Background = Tokens.Brush("Background") };
    private readonly Border _header = new();
    private readonly Grid _columns = new();
    private readonly Canvas _overlay = new() { IsHitTestVisible = false };
    private readonly Dictionary<CardStatus, Column> _lists = [];

    /// The elements of the cards on screen, by number, for the line of a drag.
    private readonly Dictionary<int, FrameworkElement> _shown = [];

    /// What the screen says after a refused change, until the next thing the person does.
    private string? _note;
    private bool _adding;
    private string _addText = "";
    private bool _scrolledToRelease;

    public OfficeDeckView(OfficeScene scene, string deck, int? release)
        : base(scene)
    {
        Deck = deck;
        Release = release;

        DockPanel.SetDock(_header, Dock.Top);
        _root.Children.Add(_header);
        _root.Children.Add(_columns);

        for (var i = 0; i < Statuses.Length; i++)
        {
            _columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var column = new Column(Statuses[i]);
            Grid.SetColumn(column.Root, i);
            _columns.Children.Add(column.Root);
            _lists[Statuses[i]] = column;
            if (i > 0)
            {
                // The line between two columns, on the left edge of the second.
                var line = new Rule { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Left };
                Grid.SetColumn(line, i);
                _columns.Children.Add(line);
            }
        }

        Grid.SetColumnSpan(_overlay, Statuses.Length);
        _columns.Children.Add(_overlay);
        WireDrag();
        WirePanel();

        // Opened from the terminal on a release: its group comes to the top once the lists are laid out.
        _root.Loaded += (_, _) => _root.Dispatcher.BeginInvoke(ScrollToRelease, DispatcherPriority.Loaded);
    }

    public string Deck { get; }

    /// The release whose group is shown first, when the deck was opened from the terminal (D-497).
    public int? Release { get; }

    public override FrameworkElement Root => _frame;

    public override void Refresh()
    {
        // The list holds still while a card is dragged; it is drawn when the card lands.
        if (_drag is not null)
        {
            return;
        }

        var office = Store.Office;
        var deck = office.FindDeck(Deck);
        _header.Child = Header(deck);
        _shown.Clear();
        foreach (var status in Statuses)
        {
            var groups = deck is null ? [] : OfficeBoard.Groups(office, deck.Code, status, OfficeStore.Today);
            var rows = new List<BoardRow>();
            if (status == CardStatus.Backlog && deck is not null)
            {
                rows.Add(new BoardRow(BoardRowKind.Add, status, null, null, AddRow));
            }

            foreach (var group in groups)
            {
                var name = group.Release?.Name ?? (deck?.Kind == DeckKind.Area ? Strings.OfficeNoGoal : Strings.OfficeNoRelease);
                var goal = group.Release is not null && deck?.Kind == DeckKind.Area;
                var count = group.Cards.Count;
                rows.Add(new BoardRow(BoardRowKind.Group, status, group.Release?.Number, null, () => GroupRow(name, goal, count, group.Release?.Number)));
                foreach (var card in group.Cards)
                {
                    // The face presses with the row that stands in the list: a drag finds the row's
                    // place by the row itself. A copy made with "with" was a row the list never had,
                    // and the first move of a drag over its own column failed (smoke test 2026-11-24).
                    BoardRow row = null!;
                    row = new BoardRow(BoardRowKind.Card, status, group.Release?.Number, card, () => CardRow(office, row));
                    rows.Add(row);
                }
            }

            _lists[status].Show(rows, groups.Sum(g => g.Cards.Count));
        }
    }

    /// "Decks / [icon] Aiko" on the left, the note of a refusal, the archive, the pencil of the deck
    /// and a new card on the right (the mockup of D-477).
    private FrameworkElement Header(OfficeDeck? deck)
    {
        var left = new DockPanel { LastChildFill = true };
        var crumb = OfficeHeader.Crumb(Scene, OfficeLook.DeckIcon(deck, GlyphSize.Medium), deck?.Name ?? Deck);
        DockPanel.SetDock(crumb, Dock.Left);
        left.Children.Add(crumb);
        if (_note is { } note)
        {
            var said = Text(note, "TextSmall", "Caution", FontWeights.Normal);
            said.TextTrimming = TextTrimming.CharacterEllipsis;
            said.Margin = new Thickness(16, 0, 12, 0);
            said.ToolTip = note;
            left.Children.Add(said);
        }
        else
        {
            left.Children.Add(new Border());
        }

        var archive = OfficeHeader.Action("box", Strings.ArchiveTitle, () => Scene.Go(new OfficePlace(OfficePage.Archive)));
        return deck is null
            ? OfficeHeader.Bar(left, archive)
            : OfficeHeader.Bar(left, archive, OfficeHeader.Action("pencil", Strings.OfficeEditDeck, OpenPanel), OfficeHeader.Action("plus", Strings.OfficeNewCard, StartAdding));
    }

    /// The name of a release or a goal over its cards, and their number in this column. The name of
    /// a release opens its window (D-515).
    private FrameworkElement GroupRow(string name, bool goal, int count, int? release)
    {
        var row = new DockPanel { LastChildFill = true, Margin = new Thickness(16, 10, 16, 3) };
        var number = Mono(count.ToString(CultureInfo.CurrentCulture), "QuietText");
        number.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(number, Dock.Right);
        row.Children.Add(number);
        var title = Mono(name, "Muted");
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        if (release is { } releaseNumber)
        {
            title.Cursor = Cursors.Hand;
            title.MouseEnter += (_, _) => title.Foreground = Tokens.Brush("Ink");
            title.MouseLeave += (_, _) => title.Foreground = Tokens.Brush("Muted");
            title.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Scene.OpenRelease(releaseNumber);
            };
        }

        row.Children.Add(goal ? OfficeLook.WithChip(title, Strings.OfficeGoal) : title);
        return row;
    }

    /// A card: its title, under it what kind it is when it is not a plain task, the blocker mark,
    /// and the session that works on it now (D-509).
    private FrameworkElement CardRow(OfficeData office, BoardRow row)
    {
        var card = row.Card!;
        var lines = new StackPanel();
        var title = Text(card.Title, "TextBody", "Ink", FontWeights.Normal);
        title.TextWrapping = TextWrapping.Wrap;
        lines.Children.Add(title);

        var marks = new StackPanel { Orientation = Orientation.Horizontal };
        if (card.Type == CardType.Blocker)
        {
            marks.Children.Add(OfficeLook.BlockerMark(Strings.OfficeTypeBlocker));
        }
        else if (card.Type != CardType.Task)
        {
            marks.Children.Add(Mono(OfficeLook.TypeWord(card.Type), "QuietText"));
        }

        if (OfficeBoard.IsBlocked(office, card.Number))
        {
            var mark = OfficeLook.BlockerMark(Strings.OfficeBlockedMark);
            mark.Margin = new Thickness(marks.Children.Count > 0 ? 8 : 0, 0, 0, 0);
            marks.Children.Add(mark);
        }

        if (marks.Children.Count > 0)
        {
            marks.Margin = new Thickness(0, 1, 0, 0);
            lines.Children.Add(marks);
        }

        if (OfficeSessions.HolderOf(office, card.Number) is { } holder)
        {
            var session = new DockPanel { Margin = new Thickness(0, 1, 0, 0) };
            var icon = Glyph.Draw("square-terminal", GlyphSize.Small, "QuietText");
            icon.Margin = new Thickness(0, 0, 6, 0);
            DockPanel.SetDock(icon, Dock.Left);
            session.Children.Add(icon);
            var words = Mono(string.Format(CultureInfo.CurrentCulture, Strings.OfficeInSession, holder.Session), "QuietText");
            words.TextTrimming = TextTrimming.CharacterEllipsis;
            session.Children.Add(words);
            lines.Children.Add(session);
        }

        var face = new Border
        {
            Padding = new Thickness(16, 6, 16, 6),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = lines,
        };
        face.MouseEnter += (_, _) => face.Background = Tokens.Brush("Raised");
        face.MouseLeave += (_, _) => face.Background = Brushes.Transparent;
        // The row a press starts a drag with; the check of the drag takes it from here too.
        face.Tag = row;
        face.PreviewMouseLeftButtonDown += (_, e) => Press(row, face, e);
        face.MouseLeftButtonUp += (_, _) =>
        {
            if (!SwallowClick())
            {
                Scene.OpenCard(card.Number);
            }
        };
        face.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            Menu(card, face);
        };
        _shown[card.Number] = face;
        return face;
    }

    /// The "+" row of the backlog, or the field of the new card's title while one is typed.
    private FrameworkElement AddRow()
    {
        if (!_adding)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(Glyph.Draw("plus", GlyphSize.Small, "QuietText"));
            var words = Text(Strings.OfficeNewCard, "TextBody", "QuietText", FontWeights.Normal);
            words.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(words);
            var face = new Border { Padding = new Thickness(16, 6, 16, 6), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = row };
            face.MouseEnter += (_, _) => face.Background = Tokens.Brush("Raised");
            face.MouseLeave += (_, _) => face.Background = Brushes.Transparent;
            face.MouseLeftButtonUp += (_, _) => StartAdding();
            return face;
        }

        var field = new TextBox { Text = _addText, MaxLength = 300 };
        Field(field);
        field.Padding = new Thickness(8, 4, 8, 4);
        field.TextChanged += (_, _) => _addText = field.Text;
        field.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                AddCard(field.Text);
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                StopAdding();
            }
        };
        field.LostKeyboardFocus += (_, e) =>
        {
            // The field is drawn anew after a card is made; only a field that is left for good ends.
            if (field.IsVisible && field.Text.Trim().Length == 0 && e.NewFocus is not TextBox)
            {
                field.Dispatcher.BeginInvoke(() =>
                {
                    if (_adding && _addText.Trim().Length == 0 && !field.IsKeyboardFocusWithin)
                    {
                        StopAdding();
                    }
                }, DispatcherPriority.Input);
            }
        };
        field.Loaded += (_, _) =>
        {
            Keyboard.Focus(field);
            field.CaretIndex = field.Text.Length;
        };
        return new Border { Padding = new Thickness(8, 3, 8, 3), Child = field };
    }

    private void StartAdding()
    {
        _note = null;
        _adding = true;
        Refresh();
        if (BoardList.Scroll(_lists[CardStatus.Backlog].List) is { } scroll)
        {
            scroll.ScrollToTop();
        }
    }

    private void StopAdding()
    {
        _adding = false;
        _addText = "";
        Refresh();
    }

    /// Enter makes the card at the end of the backlog, and the field stays for the next one.
    private void AddCard(string title)
    {
        if (title.Trim().Length == 0)
        {
            return;
        }

        _note = null;
        _addText = "";
        Store.Change(o => OfficeCards.Add(o, Deck, title, OfficeStore.Now, OfficeActor.Owner));
    }

    /// The menu of a card: its status and its place in focus (D-468).
    private void Menu(OfficeCard card, FrameworkElement target)
    {
        var menu = new ContextMenu { Style = OfficeParts.StyleOf(typeof(ContextMenu)), PlacementTarget = target };
        menu.Resources[typeof(MenuItem)] = OfficeParts.StyleOf(typeof(MenuItem));
        foreach (var status in Statuses)
        {
            menu.Items.Add(Item(OfficeLook.ColumnName(status), card.Status == status, () => Move(card.Number, status, null)));
        }

        menu.Items.Add(OfficeParts.ListLine());
        (FocusList List, string Words)[] lists =
            [(FocusList.Today, Strings.OfficeMenuToday), (FocusList.Tomorrow, Strings.OfficeMenuTomorrow), (FocusList.Week, Strings.OfficeMenuWeek)];
        foreach (var (list, words) in lists)
        {
            var item = Item(words, card.Focus?.List == list, () => Change(o => OfficeDay.SetFocus(o, card.Number, list)));
            item.IsEnabled = card.Status != CardStatus.Done;
            menu.Items.Add(item);
        }

        if (card.Focus is not null)
        {
            menu.Items.Add(Item(Strings.OfficeMenuUnfocus, null, () => Change(o => OfficeDay.ClearFocus(o, card.Number))));
        }

        menu.IsOpen = true;
    }

    /// A row of the menu: "[x] words" for the chosen one, "[ ] words" for the others (D-493).
    private static MenuItem Item(string words, bool? chosen, Action click)
    {
        var header = new TextBlock();
        if (chosen is { } on)
        {
            header.Inlines.Add(new Run(on ? "[x] " : "[ ] ") { Foreground = Tokens.Brush(on ? "Positive" : "QuietText") });
        }

        header.Inlines.Add(new Run(words));
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => click();
        return item;
    }

    private void Move(int number, CardStatus status, int? before) =>
        Change(o => OfficeCards.Place(o, number, status, OfficeStore.Now, before));

    /// One change by the person: a refusal is said in the header until the next change.
    private void Change(Func<OfficeData, OfficeResult> change)
    {
        _note = null;
        var result = Store.Change(change);
        if (OfficeLook.Refusal(result) is { } words)
        {
            _note = words;
            Refresh();
        }
    }

    private void ScrollToRelease()
    {
        if (_scrolledToRelease || Release is not { } release)
        {
            return;
        }

        _scrolledToRelease = true;
        foreach (var column in _lists.Values)
        {
            var index = column.Rows.FindIndex(r => r.Kind == BoardRowKind.Group && r.Group == release);
            if (index >= 0)
            {
                BoardList.ShowAtTop(column.List, index);
            }
        }
    }

    /// One column: its name and the number of its cards over a virtual list of rows.
    private sealed class Column
    {
        private readonly TextBlock _total = Mono("", "QuietText");

        public Column(CardStatus status)
        {
            Status = status;
            var head = new DockPanel { Margin = new Thickness(16, 10, 16, 6) };
            DockPanel.SetDock(_total, Dock.Right);
            head.Children.Add(_total);
            head.Children.Add(Mono(OfficeLook.ColumnName(status), "QuietText"));
            DockPanel.SetDock(head, Dock.Top);
            Root.Children.Add(head);
            Root.Children.Add(List);
        }

        public CardStatus Status { get; }

        public DockPanel Root { get; } = new() { Background = Brushes.Transparent };

        public ItemsControl List { get; } = BoardList.Make();

        public List<BoardRow> Rows { get; private set; } = [];

        /// New rows in place of the old ones, at the same scroll.
        public void Show(List<BoardRow> rows, int total)
        {
            _total.Text = total.ToString(CultureInfo.CurrentCulture);
            var scroll = BoardList.Scroll(List);
            var offset = scroll?.VerticalOffset ?? 0;
            Rows = rows;
            List.ItemsSource = rows;
            if (offset > 0)
            {
                scroll?.ScrollToVerticalOffset(offset);
            }
        }
    }
}
