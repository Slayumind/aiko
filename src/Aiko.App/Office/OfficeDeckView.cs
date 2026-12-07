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

/// One deck (D-554): three columns of statuses with their counts and no bars, the cards grouped by
/// release in roadmap order, «Без релиза» after them, and at the end of «Готово» the shipped
/// releases folded into one line each. The heads stand in their own row over a hairline; the rows
/// scroll under it in one scroll. A click selects a card or a release, the rest fades and the panel
/// at the right shows the selected; Enter or a double click opens its window. A card is dragged
/// between the columns and inside its group. N types a new card at the top of the backlog, E edits
/// the deck, Esc clears the selection and then goes back to the register.
sealed partial class OfficeDeckView : OfficeView
{
    /// The room between two columns, and the page edge of the stage, as on the Plan.
    private const double ColumnGap = 22;
    private const double Edge = 24;

    /// The thin scroll bar with its room on both sides: it stands in the right edge of the stage,
    /// so the columns keep the widths of their heads.
    private const double FlatScroll = 12;

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly StageSplit _split;
    private readonly KeysLine _keys = new();
    private readonly ColumnDrag _drag;
    private readonly DeckPanelLayer _layer;
    private readonly PlanLook _look;
    private readonly ScrollViewer _scroll = new()
    {
        Focusable = false,
        Style = OfficeParts.StyleOf("QuietScroll"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    /// The cards on screen, by the id the drag knows them by.
    private readonly List<DeckCard> _shown = [];

    /// The release the deck was opened on, and the head of its group: it comes into view once.
    private int? _openedOn;
    private FrameworkElement? _releaseHead;

    private DeckBoard? _board;
    private DeckPick? _pick;

    /// The row of the selected card as last drawn: a step brings it into sight.
    private FrameworkElement? _selectedRow;
    private bool _redrawAfterDrag;
    private bool _opened;

    public OfficeDeckView(OfficeScene scene, string deck, int? release, int? card = null)
        : base(scene)
    {
        _split = new StageSplit(Pane.Deck, scene.Panes);
        _split.FoldChanged += Refresh;
        Deck = deck;
        _openedOn = release;
        _look = new PlanLook(Scene.Stores);
        var screen = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_keys, Dock.Bottom);
        screen.Children.Add(_keys);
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
        _layer = new DeckPanelLayer(_root, Scene);
        _root.Loaded += (_, _) =>
        {
            Scene.PreviewKeyDown += OnKey;
            _root.Dispatcher.BeginInvoke(ShowRelease, DispatcherPriority.Loaded);
        };
        _root.Unloaded += (_, _) => Scene.PreviewKeyDown -= OnKey;

        // Opened on a card or a release (D-497, D-579): it is selected, in the panel, and the group
        // of a release comes into view.
        _pick = card is { } picked ? DeckPick.OfCard(picked) : release is { } number ? DeckPick.OfRelease(number) : TryPick is { } door ? Door(door) : null;
        if (TryEdit)
        {
            Edit();
        }

        _adding = TryAdding;
    }

    /// For a picture of the checks: what is selected when the deck opens, as «card:592» or
    /// «release:64», the deck panel open on the deck, and the field of a new card open.
    internal static string? TryPick { get; set; }

    internal static bool TryEdit { get; set; }

    internal static bool TryAdding { get; set; }

    public string Deck { get; }

    public override FrameworkElement Root => _root;

    public override StageSplit Split => _split;

    protected override OfficeWork? Selected => _pick is { } pick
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
        if (_board is null || !DeckSelection.On(_pick, _board))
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
        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true };
        var head = Head();
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
        if (_board is { } board)
        {
            var heads = Heads(board);
            DockPanel.SetDock(heads, Dock.Top);
            stage.Children.Add(heads);
            _scroll.Content = Columns(board);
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
        _keys.Show(PageKeys(_split.Panel as OfficeDocumentPage) ?? _split.Keys(DeckSelection.DeckKeys(_pick is not null, _board?.Area == true, SessionRuns), pair => new KeyAction(pair, KeyRun(pair.Key))));

    protected override void ClearSelection()
    {
        _pick = null;
        Draw();
    }

    /// «[icon] Aiko  колода · 85 карточек».
    private FrameworkElement Head()
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(Edge, 18, Edge, 16) };
        line.Children.Add(_look.DeckIcon(Deck));
        line.Children.Add(Widgets.Text(_board?.Deck.Name ?? Deck, "TextBody", "Ink", FontWeights.Medium));
        if (_board is { } board)
        {
            var words = PlanLook.Body(string.Format(CultureInfo.CurrentCulture, Strings.DeckSubtitle, OfficeLook.Cards(board.Total)), "QuietText");
            words.Margin = new Thickness(14, 0, 0, 0);
            line.Children.Add(words);
        }

        return line;
    }

    /// «Бэклог 20 | Сделать 14 | Готово 18» in their own row, a hairline from edge to edge under it.
    private static FrameworkElement Heads(DeckBoard board)
    {
        var row = ThreeColumns([.. board.Columns.Select(ColumnHead)]);
        row.Margin = new Thickness(Edge, 0, Edge, 16);
        var block = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        block.Children.Add(rule);
        block.Children.Add(row);
        return block;
    }

    private static FrameworkElement ColumnHead(DeckColumn column)
    {
        var top = new DockPanel();
        var number = PlanLook.Small(column.Count.ToString(CultureInfo.CurrentCulture), "Muted");
        DockPanel.SetDock(number, Dock.Right);
        top.Children.Add(number);
        var label = PlanLook.Small(OfficeLook.ColumnName(column.Status), "QuietText");
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        top.Children.Add(label);
        return top;
    }

    /// The rows of the three columns in one scroll.
    private Grid Columns(DeckBoard board)
    {
        var grid = ThreeColumns([.. board.Columns.Select((column, at) => (FrameworkElement)ColumnRows(column, at))]);
        grid.Margin = new Thickness(Edge, 10, Edge - FlatScroll, 16);
        return grid;
    }

    private StackPanel ColumnRows(DeckColumn column, int index)
    {
        var panel = new StackPanel { Background = Brushes.Transparent };
        if (column.Status == CardStatus.Backlog && _adding)
        {
            panel.Children.Add(AddField());
        }

        if (column.Count == 0 && column.Shipped.Count == 0)
        {
            panel.Children.Add(PlanLook.Small(Strings.OfficeFocusEmpty, "QuietText"));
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
        var row = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(0, 8, 0, 3) };
        if (meta is not null)
        {
            var number = PlanLook.Small(meta, "QuietText");
            number.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
        }

        var words = PlanLook.Small(BracketChoice.Bracketed(name, selected), selected ? "Ink" : "Muted");
        words.TextTrimming = TextTrimming.CharacterEllipsis;
        words.ToolTip = name;
        row.Children.Add(words);
        return row;
    }

    private FrameworkElement Row(DeckCard card, int column)
    {
        var lit = DeckSelection.Lit(_pick, card);
        var selected = _pick is not null && lit;
        var element = PlanLook.Row(card.Sign, card.Card.Title, card.Card.Status == CardStatus.Done, card.Meta, lit, selected);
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
        var copy = PlanLook.Row(card.Sign, card.Card.Title, card.Card.Status == CardStatus.Done, card.Meta, lit: true, selected: true);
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

    /// Three columns of one width with the gap between them, for the heads and for the rows.
    private static Grid ThreeColumns(IReadOnlyList<FrameworkElement> columns)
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
        _pick = BoardStep.Deck(_board, _pick, step);
        _selectedRow = null;
        Draw();
        IntoSight(_selectedRow);
    }

    /// A card was let go in a column: it takes that status and stays in its group, above the card of
    /// its group it was let go before. Let go where it was, nothing changes.
    private void Dropped(int id, int column, int? beforeId)
    {
        var card = _shown[id];
        var status = OfficeBoard.Statuses[column];
        var target = _board!.Columns[column];
        var before = OfficeBoard.Before(target, card, beforeId is { } at ? _shown[at].Card.Number : null);
        if (status == card.Card.Status && before == target.NextInGroup(card))
        {
            return;
        }

        Scene.Change(Store, office => OfficeBoard.Drop(office, card.Card.Number, status, before, OfficeStore.Now));
        _redrawAfterDrag = true;
    }

    /// The group of the release the deck was opened on comes into view once.
    private void ShowRelease()
    {
        _releaseHead?.BringIntoView();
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
            case DeckEscape.ToRegister:
                Scene.Go(new OfficePlace(OfficePage.Decks));
                break;
        }
    }

    /// The actions of the keys line of a deck, by the input map (D-567). Ctrl+Shift+T, a new
    /// session, is heard by the window itself.
    private Action KeyRun(string key) => InputMap.ActionOf(key, Offered) switch
    {
        InputAction.ToSession => () => EnterSession(),
        InputAction.New => StartAdding,
        InputAction.NewRelease => NewRelease,
        InputAction.Edit => Edit,
        InputAction.Back => Escape,
        InputAction.NewSession => StartSession,
        _ => () => Scene.Go(new OfficePlace(OfficePage.Search)),
    };

    private static readonly InputAction[] Offered =
        [InputAction.ToSession, InputAction.New, InputAction.NewRelease, InputAction.Edit, InputAction.Back, InputAction.NewSession, InputAction.Search];

    /// The card or release in the panel hears its keys first (D-579). Then Ctrl+Enter goes into the
    /// session of the selected, N types a new card, R opens a new release of the deck in the panel,
    /// E edits the deck, Esc clears the selection or goes back to the register.
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.OriginalSource is TextBox || _layer.IsOpen)
        {
            return;
        }

        if (PageKey(e, _split.Panel as OfficeDocumentPage) || StepKey(e))
        {
            e.Handled = true;
            return;
        }

        if (InputKeys.Is(e, InputAction.ToSession))
        {
            e.Handled = EnterSession();
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (InputKeys.Of(e, Offered))
        {
            case InputAction.New:
                StartAdding();
                break;
            case InputAction.NewRelease:
                NewRelease();
                break;
            case InputAction.Edit:
                Edit();
                break;
            case InputAction.Back:
                Escape();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void NewRelease() => Scene.NewRelease(Store, Deck);

    /// The selection of a door of the checks.
    private static DeckPick? Door(string door) => door.Split(':') switch
    {
        ["card", var number] when int.TryParse(number, out var n) => DeckPick.OfCard(n),
        ["release", var number] when int.TryParse(number, out var n) => DeckPick.OfRelease(n),
        _ => null,
    };
}
