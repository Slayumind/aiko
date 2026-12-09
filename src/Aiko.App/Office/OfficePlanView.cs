using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The Plan, the section of the title bar (D-549): one screen with two scales. «День» shows the
/// cards of all environments for today, tomorrow and later this week; «месяц» the releases and
/// goals for this month, the next one and later (D-474, D-492). Over each column a flat bar: a
/// division per row in the colour of its deck, brighter in steps of its progress, and over today
/// and tomorrow the free places of the norm of the day of all environments (D-491, D-551). Rows are
/// grouped by deck in one order in every column. A click selects a column, a deck or a row; the
/// rest fades and the panel at the right shows the selected (PlanSelection). Enter or a double
/// click opens the window of a card or a release. A row is dragged into another column to change
/// its day or its month.
sealed class OfficePlanView : OfficeView
{
    /// The room between two columns, and the page edge of the stage.
    private const double ColumnGap = 22;
    private const double Edge = 24;

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly StageSplit _split;
    private readonly ColumnDrag _drag;
    private readonly PlanLook _look;
    private readonly ScrollViewer _scroll = new()
    {
        Focusable = false,
        Style = OfficeParts.StyleOf("BoardScroll"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
    };

    /// The heads ride the sideways offset of the rows and never scroll up or down, as on a deck.
    private readonly ScrollViewer _headScroll = new()
    {
        Focusable = false,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
    };

    /// A column of the Plan is never narrower than this: a narrow window scrolls sideways (D-595).
    /// D-595 says 220; 218 lets the three columns fit the window of 1000 as on the mockup, where
    /// they are 218 wide.
    private const double ColumnMin = 218;

    /// The heads and the rows as drawn last: both take one width (FitColumns).
    private Grid? _headGrid;
    private Grid? _rowGrid;

    /// The groups of the columns by deck, for the light of the column of decks.
    private readonly List<(string Deck, VeiledGroup Group)> _groups = [];

    /// The bars of the column heads: a deck under the pointer dims the divisions of the others, as
    /// on the dashboard (DESIGN, «её карточки или деления»).
    private readonly List<FlatBar> _bars = [];

    private readonly List<PlanRow> _shown = [];
    private PlanScale _scale;
    private PlanPick? _pick;

    /// The row of the selected card or release as last drawn: a step brings it into sight.
    private FrameworkElement? _selectedRow;
    private PlanBoard _day = null!;
    private PlanBoard _month = null!;
    private bool _redrawAfterDrag;
    private bool _opened;

    public OfficePlanView(OfficeScene scene)
        : base(scene)
    {
        _split = new StageSplit(Pane.Plan, scene.Panes);
        _split.Dismissed += ClearSelection;
        _look = new PlanLook(Scene.Stores);
        var screen = new DockPanel { LastChildFill = true };
        screen.Children.Add(_split);
        _root.Children.Add(screen);
        _drag = new ColumnDrag(_root);
        _drag.Dropped += Dropped;
        _drag.Ended += () =>
        {
            if (_redrawAfterDrag)
            {
                Refresh();
            }
        };
        _root.Loaded += (_, _) => Scene.PreviewKeyDown += OnKey;
        _root.Unloaded += (_, _) => Scene.PreviewKeyDown -= OnKey;
        SidewaysWheel.Attach(_scroll, _headScroll);
        _scroll.ScrollChanged += (_, e) =>
        {
            _headScroll.ScrollToHorizontalOffset(_scroll.HorizontalOffset);
            if (e.ViewportWidthChange != 0)
            {
                FitColumns();
            }
        };
        _scale = scene.PlanScale;
        _pick = TryPick is { } door ? Door(door) : null;
    }

    /// For a picture of the checks: the scale the screen opens in, and what is selected, as
    /// «card:Aiko:592», «release:Work:64», «deck:SL» or «column:1».
    internal static PlanScale TryScale { get; set; }

    internal static string? TryPick { get; set; }

    public override FrameworkElement Root => _root;

    public override StageSplit Split => _split;

    public override Aiko.Core.Office.OfficeLens? Lens => OfficeLens.Plan;

    /// The cards of the week of each deck, whichever scale is shown (D-595).
    public override IReadOnlyDictionary<DeckId, string>? Weights => DeckWeights.OfPlan(_day);

    /// The groups of the lit deck stay, the others fade to 20 % (D-595). The light stays while the
    /// screen draws itself again under the pointer.
    public override void Light(DeckId? deck)
    {
        _lit = deck;
        Shade(animate: true);
    }

    private DeckId? _lit;

    private void Shade(bool animate)
    {
        foreach (var (code, group) in _groups)
        {
            Spotlight.Fade(group.Veil, veiled: _lit is not null && _lit.Code != code, animate);
        }

        foreach (var bar in _bars)
        {
            bar.Spot(_lit?.Code, animate);
        }
    }

    protected override OfficeWork? Selected => PlanSelection.Work(_pick) is { } key
        ? new OfficeWork(Scene.StoreOf(key.Environment), _pick!.Kind == PlanPickKind.Card ? WorkKind.Card : WorkKind.Release, key.Number)
        : null;

    private PlanBoard Board => _scale == PlanScale.Day ? _day : _month;

    public override void Refresh()
    {
        if (_drag.Dragging)
        {
            _redrawAfterDrag = true;
            return;
        }

        _redrawAfterDrag = false;
        Build();
        Draw();
    }

    private void Build()
    {
        var offices = Scene.Stores.Select(store => new PlanOffice(store.Environment.Name, store.Office) { Sessions = Scene.SessionSign }).ToList();
        _day = OfficePlan.Board(offices, PlanScale.Day, OfficeStore.Today);
        _month = OfficePlan.Board(offices, PlanScale.Month, OfficeStore.Today);
    }

    private void Draw()
    {
        var offset = _scroll.VerticalOffset;
        var board = Board;
        var names = ColumnNames();
        _drag.Clear();
        _shown.Clear();
        _groups.Clear();
        _bars.Clear();

        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true };
        if (Scene.Notice is { } notice)
        {
            var said = NoticeLine(notice);
            DockPanel.SetDock(said, Dock.Top);
            stage.Children.Add(said);
        }

        var head = Head(board);
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
        var heads = Heads(board, names);
        DockPanel.SetDock(heads, Dock.Top);
        stage.Children.Add(heads);
        _scroll.Content = Columns(board);
        // The scroll keeps its offset from one drawing to the next: it leaves the stage drawn before.
        (_scroll.Parent as Panel)?.Children.Remove(_scroll);
        stage.Children.Add(_scroll);
        stage.MouseLeftButtonUp += (_, e) =>
        {
            // A click on empty space clears the selection; the scroll bar keeps it.
            if (!e.Handled && !InScrollBar(e.OriginalSource as DependencyObject))
            {
                Select(null);
            }
        };
        _split.Stage = stage;
        Shade(animate: false);
        // The panel comes with a selection only (D-595): a card or a release as itself, a deck or a
        // column as its list.
        _split.Panel = PanelPage() ?? (_pick is { Kind: PlanPickKind.Deck or PlanPickKind.Column }
            ? new PlanPanel(_look, names, Carried, pick => Select(pick)).Show(board, _pick)
            : null);
        DrawKeys();
        _scroll.ScrollToVerticalOffset(offset);
    }

    /// The pairs of the card or release in the panel, or the keys of the Plan (D-579).
    protected override void DrawKeys() =>
        Keys.Show(PageKeys(_split.Panel as OfficeDocumentPage) ?? Scene.Keys(PlanSelection.Keys(_scale, _pick, NewReleaseDeck() is { } deck && _look.Deck(deck)?.Kind == DeckKind.Area, SessionRuns), pair => new KeyAction(pair, KeyRun(pair.Key))));

    protected override void ClearSelection()
    {
        _pick = null;
        Draw();
    }

    /// What the first run set up, one line as a quote, as «Мы молодцы» of a shipped release (D-602).
    private static FrameworkElement NoticeLine(string notice)
    {
        var words = PlanLook.Body(notice, "Muted");
        words.TextWrapping = TextWrapping.Wrap;
        var quote = OfficeParts.Quote(words);
        quote.Margin = new Thickness(Edge, 18, Edge, 0);
        quote.MaxWidth = 760;
        quote.HorizontalAlignment = HorizontalAlignment.Left;
        return quote;
    }

    /// «Взято на неделю · 20 карточек · обе среды» or «Релизы и цели · 22 · декабрь и дальше», and
    /// the scale at the right.
    private FrameworkElement Head(PlanBoard board)
    {
        var line = new DockPanel { Margin = new Thickness(Edge, 18, Edge, 16) };
        var scale = new BracketChoice([Strings.PlanScaleDay, Strings.PlanScaleMonth], (int)_scale);
        scale.Picked += index => Rescale((PlanScale)index);
        DockPanel.SetDock(scale, Dock.Right);
        line.Children.Add(scale);

        var count = board.Rows.Count;
        var (title, words) = _scale == PlanScale.Day
            ? (Strings.PlanTakenForWeek, OfficeLook.Cards(count) + (Scene.Stores.Count > 1 ? " · " + Strings.PlanBothEnvironments : ""))
            : (Strings.PlanReleasesAndGoals, count.ToString(CultureInfo.CurrentCulture) + " · " + string.Format(CultureInfo.CurrentCulture, Strings.PlanMonthAndOn, MonthName(0)));
        var text = new StackPanel { Orientation = Orientation.Horizontal };
        text.Children.Add(Widgets.Text(title, "TextBody", "Ink", FontWeights.Medium));
        var quiet = PlanLook.Body(words, "QuietText");
        quiet.Margin = new Thickness(14, 0, 0, 0);
        text.Children.Add(quiet);
        line.Children.Add(text);
        return line;
    }

    /// The heads of the columns in their own row: the name and the count, the bar under them, and a
    /// hairline from edge to edge under the row.
    private FrameworkElement Heads(PlanBoard board, IReadOnlyList<string> names)
    {
        var row = ThreeColumns(Shown(board).Select(column => ColumnHead(board, column, names[column.Index])).ToList());
        row.Margin = new Thickness(Edge, 0, Edge, 0);
        row.HorizontalAlignment = HorizontalAlignment.Left;
        _headGrid = row;
        _headScroll.Content = row;
        (_headScroll.Parent as Panel)?.Children.Remove(_headScroll);
        var block = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        block.Children.Add(rule);
        block.Children.Add(_headScroll);
        return block;
    }

    private FrameworkElement ColumnHead(PlanBoard board, PlanColumn column, string name)
    {
        var selected = _pick is { Kind: PlanPickKind.Column } pick && pick.Column == column.Index;
        var top = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 8) };
        var count = board.Scale == PlanScale.Day && column.Index == 0
            ? PlanLook.CountOf(column.Done, column.Count)
            : column.Count.ToString(CultureInfo.CurrentCulture);
        var number = PlanLook.Small(count, column.Over ? "Caution" : "Muted");
        DockPanel.SetDock(number, Dock.Right);
        top.Children.Add(number);
        var label = PlanLook.Small(BracketChoice.Bracketed(name, selected), selected ? "Ink" : "QuietText");
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        top.Children.Add(label);
        if (!selected)
        {
            var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush("QuietText")).Color);
            label.Foreground = ink;
            Widgets.FadeOnHover(top, ink, "QuietText", "Ink");
        }

        PlanLook.OnClick(top, () => Select(PlanPick.OfColumn(column.Index)));

        var bar = new FlatBar { Height = 8, Margin = new Thickness(0, 0, 0, 20), Background = Tokens.Brush("Background") };
        bar.Show(FlatBar.From(column.Bar, deck => Brush(deck), block => PlanSelection.Lit(_pick, column, block, board.Scale)));
        _bars.Add(bar);
        if (_lit is not null)
        {
            bar.Spot(_lit.Code, animate: false);
        }

        var head = new StackPanel();
        head.Children.Add(top);
        head.Children.Add(bar);
        return head;
    }

    /// The rows of the three columns in one scroll, grouped by deck.
    private Grid Columns(PlanBoard board)
    {
        var columns = Shown(board).Select(column => (FrameworkElement)ColumnRows(board, column)).ToList();
        var grid = ThreeColumns(columns);
        grid.Margin = new Thickness(Edge, 10, Edge - FlatScroll, 16);
        grid.HorizontalAlignment = HorizontalAlignment.Left;
        _rowGrid = grid;
        FitColumns();
        return grid;
    }

    /// The columns share the width of the stage and never get narrower than ColumnMin: past that
    /// the Plan is wider than the stage and scrolls sideways (D-595), as a deck does.
    private void FitColumns()
    {
        if (_rowGrid is null || _headGrid is null)
        {
            return;
        }

        var least = _rowGrid.MinWidth;
        var room = _scroll.ViewportWidth > 0 ? _scroll.ViewportWidth - Edge - (Edge - FlatScroll) : least;
        var width = Math.Max(least, room);
        _rowGrid.Width = width;
        _headGrid.Width = width;
    }

    /// The thin scroll bar with its room on both sides: it stands in the right edge of the stage,
    /// so the columns keep the widths of their heads.
    private const double FlatScroll = 12;

    private StackPanel ColumnRows(PlanBoard board, PlanColumn column)
    {
        var panel = new StackPanel { Background = Brushes.Transparent };
        if (column.Count == 0)
        {
            var empty = PlanLook.Small(PlanLook.EmptyWords(_scale, column.Index, Carried, Scene.NoDecks), "QuietText");
            empty.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(empty);
        }

        foreach (var group in column.Groups)
        {
            var deckSelected = _pick is { Kind: PlanPickKind.Deck } pick && pick.Deck == group.Deck;
            var veiled = new VeiledGroup();
            veiled.Rows.Children.Add(_look.DeckHead(group.Deck, group.Rows.Count, deckSelected, () => Select(PlanPick.OfDeck(group.Deck))));
            foreach (var row in group.Rows)
            {
                veiled.Rows.Children.Add(Row(board, row));
            }

            _groups.Add((group.Deck, veiled));
            panel.Children.Add(veiled);
        }

        _drag.Column(panel, panel);
        return panel;
    }

    private FrameworkElement Row(PlanBoard board, PlanRow row)
    {
        var lit = PlanSelection.Lit(_pick, row, board.Scale);
        var selected = _pick is not null && lit;
        var meta = PlanLook.Meta(row, board.Scale);
        var element = PlanLook.Row(row, meta, lit, selected);
        if (PlanSelection.Work(_pick) == row.Key)
        {
            _selectedRow = element;
        }

        var id = _shown.Count;
        _shown.Add(row);
        element.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                _opened = true;
            }
        };
        _drag.Watch(element, id, row.Column, () => ClickRow(row), () => Copy(row, meta));
        return element;
    }

    /// The row in the air while it is dragged: bright, and without the step around it, so it fills
    /// its copy as the row filled its place.
    private static FrameworkElement Copy(PlanRow row, string? meta)
    {
        var copy = PlanLook.Row(row, meta, lit: true, selected: true);
        copy.Margin = default;
        return copy;
    }

    /// The second click of a double click keeps the row selected.
    private void ClickRow(PlanRow row)
    {
        if (_opened)
        {
            _opened = false;
            return;
        }

        Select(PlanSelection.OfRow(row, _scale));
    }

    /// Whether a click came from a scroll bar: a click there keeps the selection.
    internal static bool InScrollBar(DependencyObject? element)
    {
        while (element is not null and not System.Windows.Controls.Primitives.ScrollBar)
        {
            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return element is not null;
    }

    /// Three columns of one width with the gap between them, for the heads and for the rows.
    /// The columns the screen draws: on Sunday an empty «later this week» is not one of them.
    private static IEnumerable<PlanColumn> Shown(PlanBoard board) => board.Columns.Where(column => !OfficePlan.Hides(board.Scale, column, OfficeStore.Today));

    private static Grid ThreeColumns(IReadOnlyList<FrameworkElement> columns)
    {
        var grid = new Grid { MinWidth = columns.Count * ColumnMin + Math.Max(0, columns.Count - 1) * ColumnGap };
        for (var at = 0; at < columns.Count; at++)
        {
            if (at > 0)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ColumnGap) });
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(columns[at], at * 2);
            grid.Children.Add(columns[at]);
        }

        return grid;
    }

    /// The names of the columns of the scale, the words of the row (D-588): «Сегодня», «Завтра», «На
    /// неделе» or «Этот месяц · декабрь», «Следующий · январь», «Позже».
    private IReadOnlyList<string> ColumnNames() => _scale == PlanScale.Day
        ? [.. OfficeDay.Near.Select(OfficeLook.WhenName)]
        : [string.Format(CultureInfo.CurrentCulture, Strings.PlanMonthThis, MonthName(0)), string.Format(CultureInfo.CurrentCulture, Strings.PlanMonthNext, MonthName(1)), Strings.OfficeRoadmapLater];

    /// How many open cards of the week the last new week sent to Later, in all environments.
    private int Carried => Scene.Stores.Sum(store => store.Office.Carried);

    /// The name of this month or of a month after it inside a line, as each language writes it:
    /// «декабрь», "December".
    private static string MonthName(int ahead)
    {
        var name = OfficeLook.Culture.DateTimeFormat.MonthNames[OfficeStore.Today.AddMonths(ahead).Month - 1];
        return Strings.Language == StringLanguage.Russian ? name.ToLower(OfficeLook.Culture) : name;
    }

    /// The colour of a deck; the cards without a deck are Muted.
    private Brush Brush(string deck) => OfficeLook.DeckBrush(_look.Deck(deck)?.Color);

    private void Select(PlanPick? pick)
    {
        _split.FadeNext();
        _pick = pick is null ? null : PlanSelection.Toggle(_pick, pick);
        Draw();
    }

    /// The release of the card in the panel: the Plan goes to the month scale with it selected, so
    /// Ctrl+Enter goes into its session from there (D-586). A release not in the months is opened
    /// on its deck.
    public override bool SelectRelease(OfficeStore store, int number)
    {
        var key = new PlanKey(store.Environment.Name, number);
        if (_month.Find(key) is null)
        {
            return false;
        }

        _split.FadeNext();
        _scale = Scene.PlanScale = PlanScale.Month;
        _pick = PlanPick.OfRelease(key);
        _scroll.ScrollToTop();
        Draw();
        return true;
    }

    /// ↑↓: the neighbour row of the columns shown, set and not toggled, so the edge keeps it.
    protected override void Step(int step)
    {
        _split.FadeNext();
        _pick = BoardStep.Plan(Board, _pick, step, column => !OfficePlan.Hides(Board.Scale, column, OfficeStore.Today));
        _selectedRow = null;
        Draw();
        IntoSight(_selectedRow);
    }

    private void Rescale(PlanScale scale)
    {
        if (scale == _scale)
        {
            return;
        }

        _pick = PlanSelection.Rescale(_pick, Board);
        _scale = scale;
        Scene.PlanScale = scale;
        _scroll.ScrollToTop();
        Draw();
    }

    /// A row was let go in a column: a card takes that day, a release that month, above the row of
    /// its own environment it was let go before.
    private void Dropped(int id, int column, int? beforeId)
    {
        var row = _shown[id];
        var before = OfficePlan.Before(Board.Columns[column], row.Key, beforeId is { } at ? _shown[at].Key : null);
        var scale = _scale;
        Scene.Change(Scene.StoreOf(row.Key.Environment), office => OfficePlan.Move(office, scale, row.Key.Number, column, OfficeStore.Now, before));
        _redrawAfterDrag = true;
    }

    private static readonly InputAction[] Offered =
        [InputAction.ToSession, InputAction.SwitchView, InputAction.Open, InputAction.NewRelease, InputAction.Back, InputAction.Search];

    private Action KeyRun(string key) => InputMap.ActionOf(key, Offered) switch
    {
        InputAction.ToSession => () => EnterSession(),
        InputAction.SwitchView => () => Rescale(_scale == PlanScale.Day ? PlanScale.Month : PlanScale.Day),
        InputAction.Open => OpenSelected,
        InputAction.NewRelease => NewRelease,
        InputAction.Back => () => Select(null),
        _ => () => Scene.Go(new OfficePlace(OfficePage.Search)),
    };

    /// The deck a new release goes to: the selected deck, or the deck of the selected release.
    private string? NewReleaseDeck() => _scale == PlanScale.Month ? PlanSelection.DeckOf(_pick, _month) : null;

    /// R in the month scale, as on a deck (D-567): a new release in the panel (D-579), in the
    /// selected deck and its environment, or with the deck to choose in the first environment.
    private void NewRelease()
    {
        if (_scale != PlanScale.Month)
        {
            return;
        }

        var deck = NewReleaseDeck();
        var store = _pick?.Item is { } item ? Scene.StoreOf(item.Environment)
            : Scene.Stores.FirstOrDefault(s => deck is not null && s.Office.FindDeck(deck) is not null) ?? Scene.Stores[0];
        Scene.NewRelease(store, deck);
    }

    /// Enter opens a deck selected in the Plan on its own screen; a card or a release is in the
    /// panel already (D-579).
    private void OpenSelected()
    {
        if (PlanSelection.Opens(_pick) is { } deck
            && Scene.Stores.FirstOrDefault(store => store.Office.FindDeck(deck) is not null) is { } owner)
        {
            Scene.Go(new OfficePlace(OfficePage.Deck, deck, Environment: owner.Environment.Name));
        }
    }

    /// Tab changes the scale, Enter opens the selected, N in the month scale opens a new release, Esc
    /// clears the selection; with nothing selected Esc goes on to the window, which goes back a screen.
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.OriginalSource is TextBox)
        {
            return;
        }

        // The card or release in the panel hears its keys first (D-579).
        if (PageKey(e, _split.Panel as OfficeDocumentPage))
        {
            e.Handled = true;
            return;
        }

        if (StepKey(e) || MoveKey(e))
        {
            e.Handled = true;
            return;
        }

        switch (InputKeys.Of(e, Offered))
        {
            case InputAction.ToSession:
                e.Handled = EnterSession();
                break;
            case InputAction.SwitchView:
                Rescale(_scale == PlanScale.Day ? PlanScale.Month : PlanScale.Day);
                e.Handled = true;
                break;
            case InputAction.NewRelease when _scale == PlanScale.Month:
                NewRelease();
                e.Handled = true;
                break;
            case InputAction.Open when PlanSelection.Opens(_pick) is not null:
                OpenSelected();
                e.Handled = true;
                break;
            case InputAction.Back when _pick is not null:
                Select(null);
                e.Handled = true;
                break;
        }
    }

    /// The selection of a door of the checks.
    private static PlanPick? Door(string door) => door.Split(':') switch
    {
        ["card", var environment, var number] when int.TryParse(number, out var n) => PlanPick.OfCard(new PlanKey(environment, n)),
        ["release", var environment, var number] when int.TryParse(number, out var n) => PlanPick.OfRelease(new PlanKey(environment, n)),
        ["deck", var deck] => PlanPick.OfDeck(deck),
        ["column", var column] when int.TryParse(column, out var c) => PlanPick.OfColumn(c),
        _ => null,
    };
}
