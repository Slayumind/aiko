using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// One deck (D-554, D-588): five columns of the row, Today to Done, with their counts and no bars,
/// the cards grouped by release in roadmap order, «Без релиза» after them, and at the end of
/// «Готово» the shipped releases folded into one line each. The heads stand in their own row over a
/// hairline; the rows scroll under it in one scroll. A column keeps a width that reads: in a narrow
/// window the board scrolls sideways, heads and rows together, and the vertical bar stays at the
/// right edge of the stage. A click selects a card or a release, the rest fades and the panel at the
/// right shows the selected. A card is dragged between the columns and inside its group, or moved
/// with Shift+←→. N types a new card at the top of Later, E edits the deck, Esc clears the
/// selection and then goes back to the register.
sealed partial class OfficeDeckView : OfficeView
{
    /// The room between two columns, and the page edge of the stage, as on the Plan.
    private const double ColumnGap = 22;
    private static double Edge => OfficeParts.Gutter;

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly StageSplit _split;
    private readonly ColumnDrag _drag;
    private readonly DeckPanelLayer _layer;
    private readonly PlanLook _look;
    private readonly ScrollViewer _scroll = new()
    {
        Focusable = false,
        Style = OfficeParts.StyleOf("BoardScroll"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
    };

    /// The heads ride the sideways offset of the rows and never scroll up or down.
    private readonly ScrollViewer _headScroll = new()
    {
        Focusable = false,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
    };

    private Grid? _headGrid;
    private Grid? _rowGrid;

    /// The cards on screen, by the id the drag knows them by.
    private readonly List<DeckCard> _shown = [];

    /// The release the deck was opened on, and the head of its group: it comes into view once.
    private int? _openedOn;
    private FrameworkElement? _releaseHead;

    /// The heads of the columns, small while a column is narrower than OfficeParts.HeadRoom (the Plan's rule).
    private readonly List<Head> _heads = [];

    private DeckBoard? _board;
    private DeckPick? _pick;
    private DeckScale _scale;

    /// The row of the selected card as last drawn: a step brings it into sight.
    private FrameworkElement? _selectedRow;
    private bool _redrawAfterDrag;
    private bool _opened;

    public OfficeDeckView(OfficeScene scene, string deck, int? release, int? card = null)
        : base(scene)
    {
        _split = new StageSplit(Pane.Deck, scene.Panes);
        _split.Dismissed += ClearSelection;
        Deck = deck;
        _openedOn = release;
        _look = new PlanLook(Scene.Stores);
        var screen = new DockPanel { LastChildFill = true };
        screen.Children.Add(_split);
        _root.Children.Add(screen);
        _drag = new ColumnDrag(_root);
        _drag.Dropped += (id, column, before) =>
        {
            if (_scale == DeckScale.Month)
            {
                DroppedRelease(id, column, before);
            }
            else
            {
                Dropped(id, column, before);
            }
        };
        _drag.Ended += () =>
        {
            if (_redrawAfterDrag)
            {
                Refresh();
            }
        };
        _layer = new DeckPanelLayer(_root, Scene, () => Keys);
        _root.Loaded += (_, _) =>
        {
            Scene.PreviewKeyDown += OnKey;
            _root.Dispatcher.BeginInvoke(ShowRelease, DispatcherPriority.Loaded);
        };
        _root.Unloaded += (_, _) => Scene.PreviewKeyDown -= OnKey;
        SidewaysWheel.Attach(_scroll, _headScroll);
        ScrollEdges.Attach(_scroll);
        _scroll.ScrollChanged += (_, e) =>
        {
            _headScroll.ScrollToHorizontalOffset(_scroll.HorizontalOffset);
            if (e.ViewportWidthChange != 0)
            {
                FitColumns();
            }
        };

        // Opened on a card or a release (D-497, D-579): it is selected, in the panel, and the group
        // of a release comes into view.
        _pick = card is { } picked ? DeckPick.OfCard(picked) : release is { } number ? DeckPick.OfRelease(number) : TryPick is { } door ? Door(door) : null;
        if (TryEdit)
        {
            Edit();
        }

        _adding = TryAdding;
        // A card stands only in the days; the scale the decks were left in stays for the next one.
        _scale = card is not null ? DeckScale.Day : release is not null ? Scene.DeckScale : TryScale ?? Scene.DeckScale;
    }

    /// For a picture of the checks: the scale the deck opens in.
    internal static DeckScale? TryScale { get; set; }

    /// For a picture of the checks: what is selected when the deck opens, as «card:592» or
    /// «release:64», the deck panel open on the deck, and the field of a new card open.
    internal static string? TryPick { get; set; }

    internal static bool TryEdit { get; set; }

    internal static bool TryAdding { get; set; }

    public string Deck { get; }

    public override FrameworkElement Root => _root;

    public override StageSplit Split => _split;

    public override OfficeLens? Lens => OfficeLens.Deck;

    protected internal override OfficeWork? Selected => _pick is { } pick
        ? new OfficeWork(Store, pick.Kind == DeckPickKind.Card ? WorkKind.Card : WorkKind.Release, pick.Number)
        : null;

    public override void Refresh()
    {
        if (_drag.Dragging)
        {
            _redrawAfterDrag = true;
            return;
        }

        _redrawAfterDrag = false;
        _board = OfficeBoard.Board(Store.Office, Deck, OfficeStore.Today, Scene.SessionSign);
        _months = DeckMonths.Board(Store.Office, Deck, OfficeStore.Today);
        if (_board is null || !DeckSelection.On(_pick, _board) || (_scale == DeckScale.Month && _pick is { Kind: DeckPickKind.Card }))
        {
            _pick = null;
        }

        Draw();
    }

    private void Draw()
    {
        var offset = _scroll.VerticalOffset;
        _drag.Clear();
        _shown.Clear();
        _heads.Clear();
        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true };
        var head = Head();
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
        if (_board is { } board)
        {
            var heads = _scale == DeckScale.Month ? MonthHeads() : Heads(board);
            DockPanel.SetDock(heads, Dock.Top);
            stage.Children.Add(heads);
            _scroll.Content = _scale == DeckScale.Month ? MonthColumns() : Columns(board);
            // The scroll keeps its offset from one drawing to the next: it leaves the stage drawn before.
            (_scroll.Parent as Panel)?.Children.Remove(_scroll);
            stage.Children.Add(_scroll);
            _split.Panel = PanelPage();
        }

        stage.MouseLeftButtonUp += (_, e) =>
        {
            // A click on empty space clears the selection; the scroll bar keeps it.
            if (!e.Handled && _pick is not null && !OfficePlanView.InScrollBar(e.OriginalSource as DependencyObject))
            {
                Select(null);
            }
        };
        _split.Stage = stage;
        DrawKeys();
        _scroll.ScrollToVerticalOffset(offset);
    }

    /// The pairs of the card or release in the panel, or the keys of the deck (D-579).
    protected override void DrawKeys() =>
        Keys.Show(PageKeys(_split.Panel as OfficeDocumentPage) ?? Scene.Keys(DeckSelection.DeckKeys(_pick is not null, _board?.Area == true, SessionRuns), pair => new KeyAction(pair, KeyRun(pair.Key))));

    protected override void ClearSelection()
    {
        _pick = null;
        Draw();
    }

    /// «[icon] Aiko  продукт · 85 карточек · Harness for two 14 из 28» and «[день] месяц» at the right
    /// (D-595). The release of this month selects it, as a click on its row does. A long name is cut
    /// first; the words, the release and the scale keep their letters.
    private StageTop Head()
    {
        var name = Name();
        var words = PlanLook.Body(_board is { } board ? (board.Area ? Strings.DecksArea : Strings.DecksProduct) + " · " + OfficeLook.Cards(board.Total) : "", "QuietText");
        var head = new StageTop { Cut = name, Grow = words, Margin = OfficeParts.Head };
        head.Children.Add(name);
        head.Children.Add(words);
        if (_board?.Releases.FirstOrDefault() is { } now && OfficeReleases.ColumnOf(now, OfficeStore.Today) == RoadmapColumn.ThisMonth)
        {
            head.Children.Add(NowRelease(now));
        }

        var scale = new BracketChoice([Strings.DeckScaleDay, Strings.DeckScaleMonth], (int)_scale);
        scale.Picked += index => Rescale((DeckScale)index);
        head.Children.Add(scale);
        return head;
    }

    /// The icon and the name of the deck as one part of the head.
    private Grid Name()
    {
        var part = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() } };
        var name = PlanLook.Lined(Widgets.Text(_board?.Deck.Name ?? Deck, "TextBody", "Ink", FontWeights.Medium));
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(name, 1);

        // The name comes first: the head reads the baseline of the part from its first text.
        part.Children.Add(name);
        part.Children.Add(_look.DeckIcon(Deck));
        return part;
    }

    /// «Harness for two 14 из 28»: the release of this month in the head, apart from the words before it
    /// by the gap of the line; a click selects it.
    private FrameworkElement NowRelease(OfficeRelease release)
    {
        var selected = _pick is { Kind: DeckPickKind.Release } pick && pick.Number == release.Number;
        var text = PlanLook.Body("", "QuietText");
        text.Inlines.Add(new System.Windows.Documents.Run(BracketChoice.Bracketed(release.Name, selected)) { Foreground = Tokens.Brush(BracketChoice.Tone(selected)) });
        text.Inlines.Add(new System.Windows.Documents.Run(" " + ProgressWords.Of(release.Criteria, c => c.Done)) { Foreground = Tokens.Brush("QuietText") });
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        var holder = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = text };
        Hover.On(holder);
        PlanLook.OnClick(holder, () => Select(DeckPick.OfRelease(release.Number)));
        return holder;
    }

    /// Day or month (D-595): the selection of a card does not go to the months; a release stays.
    private void Rescale(DeckScale scale)
    {
        if (scale == _scale)
        {
            return;
        }

        _scale = Scene.DeckScale = scale;
        if (_scale == DeckScale.Month && _pick is { Kind: DeckPickKind.Card })
        {
            _pick = null;
        }

        _split.FadeNext();
        Draw();
    }

    /// «Сегодня 2 из 6 | Завтра 8 | На неделе 5 | Позже 12 | Готово 51» in their own row, a hairline
    /// from edge to edge under it. The row rides the sideways scroll of the board.
    private FrameworkElement Heads(DeckBoard board)
    {
        _headGrid = BoardColumns([.. board.Columns.Select(ColumnHead)]);
        _headGrid.Margin = new Thickness(Edge, 0, Edge, 16);
        _headGrid.HorizontalAlignment = HorizontalAlignment.Left;
        _headScroll.Content = _headGrid;
        (_headScroll.Parent as Panel)?.Children.Remove(_headScroll);
        var block = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        block.Children.Add(rule);
        block.Children.Add(_headScroll);
        return block;
    }

    /// The name of the column and its count; Today counts its done cards of the day too: «2 из 6».
    private FrameworkElement ColumnHead(DeckColumn column)
    {
        var count = column.When == Horizon.Today && column.Count > 0
            ? PlanLook.CountOf(column.Done, column.Count)
            : column.Total.ToString(CultureInfo.CurrentCulture);
        // Done has no bar: a bar is the work in hand, and a hundred done cards do not read.
        return Headline(OfficeLook.WhenName(column.When), count, above: null, column.When == Horizon.Done ? null : column.Bar);
    }

    /// A head of the set and its count, and the bar of the column under them, as over a column of the Plan.
    private FrameworkElement Headline(string name, string count, string? above, IReadOnlyList<BarBlock>? bar)
    {
        var (top, head) = OfficeParts.Headline(name, count, "Muted", above);
        _heads.Add(head);
        // On the foot of the row of heads: a head with a month over its count is taller, and the others
        // stand on its line, not over it.
        var block = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        block.Children.Add(top);
        top.Margin = new Thickness(0, 0, 0, Tokens.Get<double>("Space10"));
        if (bar is null)
        {
            // Done and Shipped have no bar, only its room: their heads stand on the line of the others.
            block.Children.Add(new Border { Height = FlatBar.Thick });
            return block;
        }

        var line = new FlatBar { Height = FlatBar.Thick, Background = Tokens.Brush("Background") };
        var colour = OfficeLook.DeckBrush(_board?.Deck.Color);
        line.Show(FlatBar.From(bar, _ => colour));
        block.Children.Add(line);
        return block;
    }

    /// The rows of the five columns in one scroll.
    private Grid Columns(DeckBoard board)
    {
        _rowGrid = BoardColumns([.. board.Columns.Select((column, at) => (FrameworkElement)ColumnRows(board, column, at))]);
        _rowGrid.Margin = new Thickness(Edge, 10, Edge - OfficeParts.BarRoom, 16);
        _rowGrid.HorizontalAlignment = HorizontalAlignment.Left;
        FitColumns();
        return _rowGrid;
    }

    /// The columns share the width of the stage, and never get narrower than OfficeParts.ColumnMin: past that
    /// the board is wider than the stage and scrolls sideways.
    private void FitColumns()
    {
        if (_rowGrid is null || _headGrid is null || _board is null)
        {
            return;
        }

        var columns = _scale == DeckScale.Month ? _months.Count : _board.Columns.Count;
        var least = (columns * OfficeParts.ColumnMin) + ((columns - 1) * ColumnGap);
        var room = _scroll.ViewportWidth > 0 ? _scroll.ViewportWidth - Edge - (Edge - OfficeParts.BarRoom) : least;
        var width = Math.Max(least, room);
        _rowGrid.Width = width;
        _headGrid.Width = width;
        var column = (width - ((columns - 1) * ColumnGap)) / columns;
        foreach (var head in _heads)
        {
            head.Small = column < OfficeParts.HeadRoom;
        }
    }

    private StackPanel ColumnRows(DeckBoard board, DeckColumn column, int index)
    {
        var panel = new StackPanel { Background = Brushes.Transparent };
        if (column.When == Horizon.Later && _adding)
        {
            panel.Children.Add(AddField());
        }

        if (column.Count == 0 && column.Shipped.Count == 0 && !(column.When == Horizon.Later && _adding))
        {
            panel.Children.Add(PlanLook.EmptyColumn(InputMap.Fill(EmptyWords(board, column.When)), PlanLook.HeadStep));
        }

        foreach (var group in column.Groups)
        {
            panel.Children.Add(GroupHead(group));
            foreach (var card in group.Cards)
            {
                panel.Children.Add(Row(card, index));
            }
        }

        if (column.Shipped.Count > 0)
        {
            panel.Children.Add(Head(Strings.DecksShipped, column.Shipped.Count.ToString(CultureInfo.CurrentCulture), selected: false));
            foreach (var shipped in column.Shipped)
            {
                panel.Children.Add(ShippedLine(shipped));
            }
        }

        _drag.Column(panel, panel);
        return panel;
    }

    /// The head of a group: the name of its release and «13/28» of its criteria. A click selects the
    /// release; the second click of a double click keeps it selected.
    private FrameworkElement GroupHead(DeckGroup group)
    {
        var area = _board!.Area;
        var name = group.Release?.Name ?? (area ? Strings.OfficeNoGoal : Strings.OfficeNoRelease);
        var head = Head(name, group.Meta, DeckSelection.Selected(_pick, group));
        if (group.Release is not { } release)
        {
            return head;
        }

        head.Cursor = Cursors.Hand;
        if (!DeckSelection.Selected(_pick, group))
        {
            Widgets.FadeOnHover(head, head.Children.OfType<TextBlock>().Last(), "Muted");
        }

        head.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                _opened = true;
            }
        };
        PlanLook.OnClick(head, () => Once(() => Select(DeckPick.OfRelease(release.Number))));
        if (release.Number == _openedOn)
        {
            _releaseHead ??= head;
        }

        return head;
    }

    /// A name over its rows and a quiet count at the right; selected, the name is in brackets.
    private static DockPanel Head(string name, string? meta, bool selected)
    {
        var row = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(0, PlanLook.HeadStep, 0, 4) };
        if (meta is not null)
        {
            var number = PlanLook.Small(meta, "QuietText");
            number.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
        }

        var words = PlanLook.Lined(BracketChoice.Option(name, selected));
        words.TextTrimming = TextTrimming.CharacterEllipsis;
        words.ToolTip = name;
        row.Children.Add(words);
        return row;
    }

    private FrameworkElement Row(DeckCard card, int column)
    {
        var lit = DeckSelection.Lit(_pick, card);
        var selected = _pick is not null && lit;
        var element = PlanLook.Row(card.Sign, card.Card.Title, card.Card.Done, card.Meta, lit, selected);
        if (_pick == DeckPick.OfCard(card.Card.Number))
        {
            _selectedRow = element;
        }

        var id = _shown.Count;
        _shown.Add(card);
        element.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                _opened = true;
            }
        };
        _drag.Watch(element, id, column, () => Once(() => Select(DeckPick.OfCard(card.Card.Number))), () => Copy(card));
        return element;
    }

    /// The card in the air while it is dragged: bright, and without the step around it.
    private static FrameworkElement Copy(DeckCard card)
    {
        var copy = PlanLook.Row(card.Sign, card.Card.Title, card.Card.Done, card.Meta, lit: true, selected: true);
        copy.Margin = default;
        return copy;
    }

    /// «[x] Terminal: Shells & Sessions · v0.6.0   27»: a shipped release folded, with its cards.
    private static FrameworkElement ShippedLine(DeckShipped shipped)
    {
        var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PlanLook.SignWidth + PlanLook.SignGap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var mark = PlanLook.Lined(SignMark.Create(Aiko.Core.Series.StateSign.Done));
        mark.HorizontalAlignment = HorizontalAlignment.Left;
        grid.Children.Add(mark);
        var name = shipped.Release.ToVersion is { Length: > 0 } version ? shipped.Release.Name + " · " + version : shipped.Release.Name;
        var words = PlanLook.Small(name, "QuietText");
        words.TextTrimming = TextTrimming.CharacterEllipsis;
        words.ToolTip = name;
        Grid.SetColumn(words, 1);
        grid.Children.Add(words);
        var count = PlanLook.Small(shipped.Cards.ToString(CultureInfo.CurrentCulture), "QuietText");
        count.Margin = new Thickness(PlanLook.SignGap, 0, 0, 0);
        Grid.SetColumn(count, 2);
        grid.Children.Add(count);
        return grid;
    }

    /// Why a column is empty and what to do (AIKO-623, D-588). A deck without a single card says it
    /// once, in Later, where a new card goes.
    private static string EmptyWords(DeckBoard board, Horizon when) => when switch
    {
        Horizon.Today => Strings.DeckEmptyToday,
        Horizon.Tomorrow => Strings.OfficeEmptyTomorrow,
        Horizon.Week => Strings.DeckEmptyWeek,
        Horizon.Later => board.Total == 0 ? Strings.DeckEmptyDeck : Strings.DeckEmptyLater,
        _ => Strings.DeckEmptyDone,
    };

    /// The columns of one width with the gap between them, for the heads and for the rows.
    private static Grid BoardColumns(IReadOnlyList<FrameworkElement> columns)
    {
        var grid = new Grid();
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

    /// The second click of a double click opened the window: it does not change the selection.
    private void Once(Action click)
    {
        if (_opened)
        {
            _opened = false;
            return;
        }

        click();
    }

    private void Select(DeckPick? pick)
    {
        _split.FadeNext();
        _pick = pick is null ? null : DeckSelection.Toggle(_pick, pick);
        Draw();
    }

    /// ↑↓: the neighbour card of the deck, set and not toggled, so the edge keeps it.
    protected override void Step(int step)
    {
        if (_board is null)
        {
            return;
        }

        _split.FadeNext();
        _pick = _scale == DeckScale.Month ? BoardStep.Months(_months, _pick, step) : BoardStep.Deck(_board, _pick, step);
        _selectedRow = null;
        Draw();
        IntoSight(_selectedRow, _scroll);
    }

    /// A card was let go in a column: it takes that place of the row and stays in its group, above
    /// the card of its group it was let go before. Let go where it was, nothing changes.
    private void Dropped(int id, int column, int? beforeId)
    {
        var card = _shown[id];
        var when = OfficeBoard.Row[column];
        var target = _board!.Columns[column];
        var before = OfficeBoard.Before(target, card, beforeId is { } at ? _shown[at].Card.Number : null);
        if (when == card.Card.When && before == target.NextInGroup(card))
        {
            return;
        }

        Scene.Change(Store, office => OfficeBoard.Drop(office, card.Card.Number, when, before, OfficeStore.Now));
        _redrawAfterDrag = true;
    }

    /// The group of the release the deck was opened on comes into view once.
    private void ShowRelease()
    {
        if (_releaseHead is { } head)
        {
            WithGutters(head, _scroll);
        }

        _releaseHead = null;
        _openedOn = null;
    }

    private void Escape()
    {
        switch (DeckSelection.Escape(_pick is not null, onDeck: true))
        {
            case DeckEscape.Clear:
                Select(null);
                break;
            case DeckEscape.Back when Scene.CanGoBack:
                Scene.Back();
                break;
        }
    }

    /// The actions of the keys line of a deck, by the input map (D-567).
    private Action KeyRun(string key) => InputMap.ActionOf(key, Offered) switch
    {
        InputAction.ToSession => () => SessionHere(),
        InputAction.SwitchView => () => Rescale(_scale == DeckScale.Day ? DeckScale.Month : DeckScale.Day),
        InputAction.Open => OpenWhole,
        InputAction.New => StartAdding,
        InputAction.NewRelease => NewRelease,
        InputAction.Edit => Edit,
        InputAction.Back => Escape,
        _ => () => Scene.Go(new OfficePlace(OfficePage.Search)),
    };

    private static readonly InputAction[] Offered =
        [InputAction.ToSession, InputAction.SwitchView, InputAction.Open, InputAction.New, InputAction.NewRelease, InputAction.Edit, InputAction.Back, InputAction.Search];

    /// Ctrl+Enter (D-589): into the session of the selected card or release; with nothing of the
    /// kind selected, a new empty session in the folder of the deck (D-565).
    private void SessionHere()
    {
        if (!EnterSession())
        {
            StartSession();
        }
    }

    /// The card or release in the panel hears its keys first (D-579). Then Ctrl+Enter goes into the
    /// session of the selected or starts one of the deck, N types a new card, R opens a new release of the deck in the panel,
    /// E edits the deck, Tab turns day and month, Enter opens the selected release whole, Esc clears
    /// the selection or goes back a screen.
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.OriginalSource is TextBox || _layer.IsOpen)
        {
            return;
        }

        if (PageKey(e, _split.Panel as OfficeDocumentPage) || StepKey(e) || MoveKey(e))
        {
            e.Handled = true;
            return;
        }

        // Every other key is a pair of the line: what it offers runs, nothing else (D-609).
        e.Handled = Keys.Press(e);
    }

    private void NewRelease() => Scene.NewRelease(Store, Deck);

    /// The release of a card in the panel (D-586, AIKO-654): a release of this deck is selected in
    /// place, in the month it stands in.
    public override bool SelectRelease(OfficeStore store, int number)
    {
        if (store != Store || store.Office.FindRelease(number)?.Deck != Deck)
        {
            return false;
        }

        _split.FadeNext();
        _pick = DeckPick.OfRelease(number);
        Draw();
        return true;
    }

    /// The selection of a door of the checks.
    private static DeckPick? Door(string door) => door.Split(':') switch
    {
        ["card", var number] when int.TryParse(number, out var n) => DeckPick.OfCard(n),
        ["release", var number] when int.TryParse(number, out var n) => DeckPick.OfRelease(n),
        _ => null,
    };
}
