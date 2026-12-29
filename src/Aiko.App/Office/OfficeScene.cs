using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core.Office;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The screens of the Office (D-468, D-549, D-595). Plan and Dashboard are the lenses at the bottom
/// of the column; a deck opens from the column of decks; the search opens from the magnifier or by /
/// (D-555).
enum OfficePage
{
    /// The day and the month: cards by today, tomorrow and later this week, releases by month
    /// (D-549).
    Plan,

    /// One deck: the five horizons of its cards, or its releases by months (D-588, D-595).
    Deck,

    /// One release whole in the main zone, as the window of a release (D-595).
    Release,

    /// What was done and what is planned, the limits, what waits for the owner (D-550).
    Dashboard,

    /// The search of the title bar: conversations, releases, cards and the archive (D-555).
    Search,
}

/// Where the Office is: a screen, the deck of the Deck screen with the environment it lives in, and
/// the release to show first. A screen of all environments has no environment. Filter is the group
/// the search opens on: Ctrl+Shift+K opens it on the conversations (D-557).
/// Card is the card to select on the Deck screen; a Release is selected there too (D-579).
sealed record OfficePlace(OfficePage Page, string? Deck = null, int? Release = null, string? Environment = null, SearchGroup? Filter = null, int? Card = null)
{
    /// Whether the screen of this place has its card or release selected; a place that names
    /// neither asks for nothing.
    public bool Shows(OfficeWork? selected) => Card is { } card
        ? selected is { Kind: WorkKind.Card } && selected.Number == card
        : Release is not { } release || (selected is { Kind: WorkKind.Release } && selected.Number == release);
}

/// What the Office sees of the window around it: the latest limits of the agents of an environment by
/// its name, for the column of decks and the dashboard (D-595), and how many agents wait, for the
/// dashboard (D-615). The scene of a check has none.
sealed record OfficeLive(Func<string, IReadOnlyList<Aiko.Core.Terminal.AgentLimit>> Limits, Func<SessionCounts> Sessions)
{
    public static readonly OfficeLive None = new(_ => [], () => SessionCounts.None);
}

/// One screen of the Office. It draws itself from the stores of the scene, and draws itself again
/// when the Office of any environment changes, by the window or by an agent.
abstract class OfficeView
{
    protected OfficeView(OfficeScene scene) => Scene = scene;

    protected OfficeScene Scene { get; }

    /// The store of the environment of the place: the one of the deck on the Deck screen.
    protected OfficeStore Store => Scene.StoreOf(Scene.Place.Environment);

    public abstract FrameworkElement Root { get; }

    /// The keys line of the screen. The window shows it along its bottom, under the column of
    /// decks too (D-595).
    public KeysLine Keys { get; } = new();

    /// The lens the column of decks is a legend for, and the weight of each deck on it; null for
    /// a screen that weighs nothing, as a deck or the search (D-595).
    public virtual OfficeLens? Lens => null;

    public virtual IReadOnlyDictionary<DeckId, string>? Weights => null;

    /// The pointer rests on a deck of the column: its rows or divisions stay bright and the rest
    /// fades to 20 % (D-595); null brings everything back.
    public virtual void Light(DeckId? deck)
    {
    }

    /// Draws the screen again from the store. Keeps the scroll and what is selected when it can.
    public abstract void Refresh();

    /// The picture and the panel on the right of the screen (D-560, D-595).
    public abstract StageSplit Split { get; }

    /// The card or the release selected on the screen, which Ctrl+Enter goes into; null when the
    /// selection is something else or nothing.
    protected internal abstract OfficeWork? Selected { get; }

    /// For the keys line: whether a session works on the selected already, null with no card or
    /// release selected.
    protected bool? SessionRuns => Selected is { } work ? Scene.SessionOf(work.Store, work.Kind, work.Number) is not null : null;

    /// Ctrl+Enter: into the session of the selected card or release.
    protected bool EnterSession()
    {
        if (Selected is not { } work)
        {
            return false;
        }

        Scene.EnterSession(work.Store, work.Kind, work.Number);
        return true;
    }

    /// The card or the release in the panel, in place of a window (D-579): the page of the
    /// selected, kept while the same one stays selected so a field keeps its text and the red strip
    /// its question; or the page of a new release R opened. Null with nothing of the kind selected.
    private OfficeDocumentPage? _page;

    /// The page of a new release, until the selection changes or Esc.
    private OfficeReleasePage? _draft;

    /// Clears the selection of the screen and draws it again.
    protected abstract void ClearSelection();

    /// Draws the keys line of the screen again: the pairs of the page changed.
    protected abstract void DrawKeys();

    /// The keys line again, for the window: the pair of its column changed.
    public void RefreshKeys() => DrawKeys();

    /// A release asked for from the panel of a card: a screen that shows releases selects it in
    /// place and answers true; the others let the scene open its deck.
    public virtual bool SelectRelease(OfficeStore store, int number) => false;

    /// ↑ (−1) or ↓ (+1): the neighbour row of the screen is selected (D-585), from the screen or
    /// from the page in the panel. The search steps through its own rows, the register through its
    /// decks.
    protected virtual void Step(int step)
    {
    }

    /// ↑ or ↓ on the screen with no page to hear it: the screen steps itself.
    protected bool StepKey(KeyEventArgs e)
    {
        if (!InputKeys.Is(e, Aiko.Core.Series.InputAction.Pick))
        {
            return false;
        }

        Step(InputKeys.Step(e.Key));
        return true;
    }

    /// Shift+←→: the selected card one step along the row of horizons, a release one column of the
    /// months (D-588). The change refuses at an end of the row and for a done card; the selection
    /// stays on what moved.
    protected bool MoveKey(KeyEventArgs e)
    {
        if (!InputKeys.Is(e, Aiko.Core.Series.InputAction.Step) || Selected is null)
        {
            return false;
        }

        Move(InputKeys.Turn(e.Key));
        return true;
    }

    /// One step along its row: of the selected from the screen, of its own card or release from the
    /// page in the panel.
    private void Move(int direction) => Move(direction, Selected);

    private void Move(int direction, OfficeWork? moved)
    {
        if (moved is not { } work)
        {
            return;
        }

        Scene.Change(work.Store, office => work.Kind == WorkKind.Card
            ? OfficeDay.Step(office, work.Number, direction, OfficeStore.Now)
            : OfficePlan.Step(office, PlanScale.Month, work.Number, direction, OfficeStore.Now));
    }

    /// The row selected by a step comes into sight once the screen is drawn.
    protected static void IntoSight(FrameworkElement? row, ScrollViewer board) =>
        row?.Dispatcher.BeginInvoke(() => WithGutters(row, board), System.Windows.Threading.DispatcherPriority.Loaded);

    /// Brings a part of the board into sight with the gutters of the page at its sides: by the part alone, a
    /// stage as narrow as a column stopped with its words at the very edge. Where both gutters have no room the
    /// left one stays whole. The plate of a chosen row reaches out of its column, into the gutters.
    protected static void WithGutters(FrameworkElement part, ScrollViewer board)
    {
        var left = OfficeParts.Gutter + part.Margin.Left;
        var right = Math.Max(0, Math.Min(OfficeParts.Gutter + part.Margin.Right, board.ViewportWidth - part.ActualWidth - left));
        part.BringIntoView(new Rect(-left, 0, left + part.ActualWidth + right, part.ActualHeight));
    }

    /// The page for the panel now, drawn again from the store when it is kept.
    protected OfficeDocumentPage? PanelPage()
    {
        if (_followed.Count > 0 && Selected == _followedFrom)
        {
            var top = _followed.Peek();
            top.Refresh();
            return top;
        }

        _followed.Clear();
        if (Selected is { } work)
        {
            _draft = null;
            var kept = work.Kind == WorkKind.Card ? _page is OfficeCardPage : _page is OfficeReleasePage;
            if (kept && _page!.Shows(work.Store, work.Number))
            {
                _page.Refresh();
                return _page;
            }

            return _page = Wired(work.Kind == WorkKind.Card
                ? new OfficeCardPage(Scene, work.Store, work.Number, Later(ClearSelection))
                : new OfficeReleasePage(Scene, work.Store, work.Number, null, Later(ClearSelection)));
        }

        return _page = _draft;
    }

    /// The pages opened one from another by the names in their words (D-644), the last on top. They
    /// stand over the page of the selected, and go when something else is selected.
    private readonly Stack<OfficeDocumentPage> _followed = new();
    private OfficeWork? _followedFrom;

    /// A page opened from the words of the one in the panel; closed, it gives the place back, at the
    /// line where the person left it.
    public void Follow(Func<Action, OfficeDocumentPage> open)
    {
        var left = Split.PanelScroll.VerticalOffset;
        OfficeDocumentPage? page = null;
        page = Wired(open(Later(() =>
        {
            if (_followed.TryPeek(out var top) && top == page)
            {
                _followed.Pop();
                ShowFollowed();
                Split.PanelScroll.ScrollToVerticalOffset(left);
            }
        })));
        page.Followed = true;
        _followedFrom = Selected;
        _followed.Push(page);
        ShowFollowed();
    }

    private void ShowFollowed()
    {
        Split.FadeNext();
        Refresh();
    }

    /// R: a new release of a deck in the panel, where a release opens (D-579).
    public void NewRelease(OfficeStore store, string? deck)
    {
        ClearSelection();
        _draft = (OfficeReleasePage)Wired(new OfficeReleasePage(Scene, store, null, deck, Later(CloseDraft)));
        Refresh();
    }

    /// The keys line while a page is in the panel: its pairs (mock-go) and the pair of the column;
    /// a release in the panel also opens whole with Enter (D-595).
    protected IReadOnlyList<KeyAction>? PageKeys(OfficeDocumentPage? page) => page switch
    {
        null => null,
        { Deleting: true } => page.KeyActions,
        OfficeReleasePage when Selected is { Kind: WorkKind.Release } => Scene.WithColumn(WithWhole(page.KeyActions)),
        _ => Scene.KeysOf(page),
    };

    /// Enter in the panel opens the release whole (PageKey), so it stands in place of the Enter of the
    /// page itself: «to the deck» of a shipped release or a reached goal is on the whole page.
    private List<KeyAction> WithWhole(IReadOnlyList<KeyAction> actions)
    {
        var whole = new KeyAction(Aiko.Core.Series.InputMap.Pair(Aiko.Core.Series.InputAction.Open, Aiko.Core.Strings.KeysWhole), OpenWhole);
        var keys = actions.Where(action => action.Pair.Key != whole.Pair.Key).ToList();
        keys.Insert(1, whole);
        return keys;
    }

    /// Enter on a selected release: it opens whole in the main zone (D-595).
    protected void OpenWhole()
    {
        if (Selected is { Kind: WorkKind.Release } work)
        {
            Scene.OpenWhole(work.Store, work.Number);
        }
    }

    /// A key for the page in the panel first: Esc closes its question, then clears the selection;
    /// the other keys of its pairs run them. False when the page has no use for the key.
    protected bool PageKey(KeyEventArgs e, OfficeDocumentPage? page)
    {
        if (page is null)
        {
            return false;
        }

        if (InputKeys.IsKey(e.Key, Aiko.Core.Series.InputAction.Back) && InputKeys.Held == ModifierKeys.None)
        {
            if (!page.CloseQuestion())
            {
                page.Close();
            }

            return true;
        }

        if (page is OfficeReleasePage && Selected is { Kind: WorkKind.Release } && InputKeys.IsKey(e.Key, Aiko.Core.Series.InputAction.Open)
            && InputKeys.Held == ModifierKeys.None && e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase)
        {
            OpenWhole();
            return true;
        }

        return page.PressKey(InputKeys.Pressed(e), InputKeys.Held, e.IsRepeat, typing: false);
    }

    private void CloseDraft()
    {
        _draft = null;
        Refresh();
    }

    /// The page tells the screen of its keys and its steps.
    protected OfficeDocumentPage Wired(OfficeDocumentPage page)
    {
        page.KeysChanged += DrawKeys;
        page.Stepped += Step;
        page.Moved += direction => Move(direction, page.Work ?? Selected);
        return page;
    }

    /// The page asks to close while it draws itself (its card was archived by an agent): the screen
    /// clears after the drawing is over.
    private Action Later(Action close) => () => Root.Dispatcher.BeginInvoke(close);
}

/// A card or a release of the Office of one environment.
sealed record OfficeWork(OfficeStore Store, WorkKind Kind, int Number);

/// The Office inside the terminal window, on the place of the list and the terminal, as the
/// settings are (D-468). It shows the Offices of all environments at once (D-521): one store per
/// environment, in the order of the settings, each with its own files. The way back is the tab of an
/// environment or Esc. Over every screen stands one line when the files are in trouble
/// (OfficeStore.Trouble): the screens do not each say it.
sealed class OfficeScene : Border, IDocumentHost
{
    private readonly Stack<OfficePlace> _back = new();
    private readonly DockPanel _frame = new();
    private readonly Grid _stack = new();
    private readonly Crossfade _switch;
    private readonly Border _trouble = new() { Visibility = Visibility.Collapsed };
    private readonly DeckLegend _legend = new();
    private readonly DeckPanelLayer _layer;
    private OfficeView? _view;

    /// The refusal of the last change on a screen without a header of its own, until the next
    /// change or another screen.
    private string? _said;

    public OfficeScene(OfficeStore store, OfficePlace? place = null)
        : this([store], place)
    {
    }

    public OfficeScene(IReadOnlyList<OfficeStore> stores, OfficePlace? place = null, OfficeLive? live = null, PaneMemory? panes = null)
    {
        if (stores.Count == 0)
        {
            throw new ArgumentException("The Office needs at least one environment.", nameof(stores));
        }

        Stores = stores;
        Live = live ?? OfficeLive.None;
        Panes = panes ?? new PaneMemory();
        Background = Tokens.Brush("Background");
        Focusable = true;
        FocusVisualStyle = null;
        DockPanel.SetDock(_trouble, Dock.Top);
        _frame.Children.Add(_trouble);
        _stack.Children.Add(_frame);
        _switch = new Crossfade(_stack);
        _layer = new DeckPanelLayer(_stack, this, () => ScreenKeys);
        Child = _stack;
        _legend.Picked += deck => Go(new OfficePlace(OfficePage.Deck, deck.Code, Environment: deck.Environment));
        _legend.Lit += deck => _view?.Light(deck);
        _legend.NewDeckAsked += NewDeck;
        foreach (var store in Stores)
        {
            store.Changed += () =>
            {
                Redraw();
                ShowTrouble();
            };
            store.Watch();
        }

        Place = place ?? new OfficePlace(OfficePage.Plan);
        ShowPlace();

        // An Office with no deck yet answers N on every screen: the first deck (D-602).
        PreviewKeyDown += (_, e) =>
        {
            if (!e.Handled && NoDecks && e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase
                && InputKeys.Of(e, [Aiko.Core.Series.InputAction.New]) == Aiko.Core.Series.InputAction.New)
            {
                NewDeck(Stores[0]);
                e.Handled = true;
            }
        };
        PreviewMouseDown += (_, e) =>
        {
            // The side button "back" of a mouse goes back a screen, as in a browser.
            if (e.ChangedButton == MouseButton.XButton1 && CanGoBack)
            {
                e.Handled = true;
                Back();
            }
        };
    }

    /// The stores of all environments, the first environment of the settings first.
    public IReadOnlyList<OfficeStore> Stores { get; }

    /// The store of an environment by its name, or the first one for a name it does not know.
    public OfficeStore StoreOf(string? environment) =>
        Stores.FirstOrDefault(store => store.Environment.Name == environment) ?? Stores[0];

    public OfficePlace Place { get; private set; }

    /// The limits of the window, for the column of decks and the dashboard.
    public OfficeLive Live { get; }

    /// The widths of the panels on the right of the screens and which are folded (D-560).
    public PaneMemory Panes { get; }

    /// A key went down in the window while the keyboard is nowhere in the Office (D-573): the window
    /// lost it, or never gave it after it came to the front. The screens hear their keys on the
    /// scene, so the scene takes the keyboard and hears this key now, the same way the settings
    /// hear theirs (D-558). A field elsewhere that takes text keeps its keys.
    public bool KeyDownInWindow(KeyEventArgs e)
    {
        if (e.Handled || IsKeyboardFocusWithin || !IsVisible || Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase)
        {
            return false;
        }

        Focus();
        var preview = new KeyEventArgs(e.KeyboardDevice, e.InputSource, e.Timestamp, e.Key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        RaiseEvent(preview);
        if (preview.Handled)
        {
            return true;
        }

        var down = new KeyEventArgs(e.KeyboardDevice, e.InputSource, e.Timestamp, e.Key) { RoutedEvent = Keyboard.KeyDownEvent };
        RaiseEvent(down);
        return down.Handled;
    }

    /// For a picture of the checks: the pointer rests on a deck of the column.
    internal void LightForCheck(Aiko.Core.Office.DeckId? deck) => _view?.Light(deck);

    /// A new deck in an environment, the others to choose from: the «+» at its name in the column.
    /// The keys line of the screen shown now; null before the first screen.
    internal KeysLine? ScreenKeys => _view?.Keys;

    public void NewDeck(OfficeStore store) => _layer.Open(new OfficeNewDeckPanel([store, .. Stores.Where(other => other != store)]));

    /// The column of decks: the legend of the screen (D-595). The window puts it in its left column.
    public FrameworkElement Legend => _legend.Root;

    /// The keys line of the screen that is open. The window puts it along its bottom.
    public ContentControl KeysHost { get; } = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };

    /// Whether the left column of the window is folded, and how Ctrl+B folds it: the window gives
    /// both, so every line of the Office starts with the same pair (D-595).
    public Func<bool> ColumnFolded { get; set; } = () => false;

    public Action ColumnToggle { get; set; } = () => { };

    /// The pairs of a screen as a keys line, the pair of the column last.
    public IReadOnlyList<KeyAction> Keys(IReadOnlyList<Aiko.Core.Series.KeyPair> pairs, Func<Aiko.Core.Series.KeyPair, KeyAction> act) =>
        WithColumn(NoDecks ? [NewDeckKey, .. pairs.Select(act)] : [.. pairs.Select(act)]);

    /// Whether no environment has a deck yet (D-602): the column, the Plan, the dashboard and the
    /// keys line say how to make the first one.
    public bool NoDecks => Aiko.Core.Office.OfficeDecks.NoneIn(Stores.Select(store => store.Office));

    /// Whether no environment has a card: the Plan says how to make the first one.
    public bool NoCards => Stores.All(store => store.Office.Cards.Count == 0);

    /// «N новая колода»: the first deck, in the first environment, the others to choose from.
    private KeyAction NewDeckKey => new(Aiko.Core.Office.OfficeDecks.NewDeckPair, () => NewDeck(Stores[0]));

    /// One line over the Plan after the first run, what Aiko set up (D-602). It stays while this
    /// Office is open. A new line draws the screen again at once: the drawn state does not hold it.
    public string? Notice
    {
        get => _notice;
        set
        {
            _notice = value;
            _view?.Refresh();
        }
    }

    private string? _notice;

    /// The keys line of a page: the pair of the column last, and only the answers while it asks.
    public IReadOnlyList<KeyAction> KeysOf(OfficeDocumentPage page) => page.Deleting ? page.KeyActions : WithColumn(page.KeyActions);

    /// A keys line made elsewhere, as the one of a card in the panel, with the pair of the column last.
    public IReadOnlyList<KeyAction> WithColumn(IReadOnlyList<KeyAction> actions) =>
        [.. actions, new KeyAction(Aiko.Core.Series.PaneWidths.Toggle(ColumnFolded()), ColumnToggle)];

    /// The column of decks again: the weights of the screen and the deck that is open. The screens
    /// call it when what they weigh changed: a scale, a window, a change of the files.
    public void ShowLegend() =>
        _legend.Show(Stores, _view?.Weights, Place.Page == OfficePage.Deck && Place.Deck is { } deck ? new Aiko.Core.Office.DeckId(StoreOf(Place.Environment).Environment.Name, deck) : null, LimitOf, NoDecks ? NewDeckKey : null);

    /// The limit of an environment, as its chip shows it; null without numbers.
    public Aiko.Core.Terminal.LimitBadge? LimitOf(string environment) =>
        Aiko.Core.Terminal.LimitBadge.Nearest(Live.Limits(environment), DateTimeOffset.Now);

    /// The column of the window folded or came back: its pair in the keys line says it.
    public void KeysChanged() => _view?.RefreshKeys();

    /// The sessions of the window changed: a screen whose rows carry the sign of a session draws
    /// again when one of those signs changed (D-578).
    public void SessionsChanged() => Redraw();

    /// The sign of an open session by its id, for the row of the card or release it works on, or
    /// null when it is not open (StateSigns.OfSession). The window gives it; without a window the
    /// rows carry no session sign. Given after the first screen was drawn, it draws it again.
    public Func<string, Aiko.Core.Series.StateSign?>? SessionSign
    {
        get => _sessionSign;
        set
        {
            _sessionSign = value;
            Redraw();
        }
    }

    private Func<string, Aiko.Core.Series.StateSign?>? _sessionSign;

    /// The signs of the sessions linked in the Offices: a part of what the screen is drawn from.
    private string Signs() => SessionSign is not { } sign
        ? ""
        : string.Join(",", Stores.SelectMany(store => store.Office.Sessions).Select(link => link.Session + "=" + sign(link.Session)));

    /// What the screen says of the window around it: the limits of the environments, and on the
    /// dashboard who waits for the person (D-615).
    private string Around() =>
        string.Join(",", Stores.Select(store => LimitOf(store.Environment.Name) is { } limit ? limit.Agent + limit.Percent : ""))
        + (Place.Page == OfficePage.Dashboard && Live.Sessions() is { Waiting: > 0 } sessions ? $";{sessions.Waiting} {sessions.FirstWaiting}" : "");

    public bool CanGoBack => _back.Count > 0;

    /// A session is to be started for a card: in the folder of its deck, on its release (D-481, D-497).
    public event Action<OfficeStore, int>? SessionAsked;

    public void Go(OfficePlace place)
    {
        if (place == Place)
        {
            // The person may have selected something else there since: the card asked for opens again.
            if (!place.Shows(_view?.Selected))
            {
                ShowPlace();
                return;
            }

            Redraw();
            return;
        }

        _back.Push(Place);
        Place = place;
        ShowPlace();
    }

    public void Back()
    {
        if (_back.TryPop(out var place))
        {
            Place = place;
            ShowPlace();
        }
    }

    /// A card opens on its deck, selected, with the card in the panel (D-579). A number alone does
    /// not name a card: each environment counts its own. A card without a deck has no screen to
    /// open on, and nothing happens.
    public void OpenCard(OfficeStore store, int number) => Go(PlaceOf(store.Office, store.Environment.Name, WorkKind.Card, number));

    /// A release or a goal opens on its deck the same way, unless the screen shows it in place: the
    /// Plan selects it in the month scale (D-586).
    public void OpenRelease(OfficeStore store, int number)
    {
        if (_view?.SelectRelease(store, number) != true)
        {
            Go(PlaceOf(store.Office, store.Environment.Name, WorkKind.Release, number));
        }
    }

    public void Follow(OfficeDocumentPage from, Func<Action, OfficeDocumentPage> open) => _view?.Follow(open);

    /// The scale the Plan was left in: it opens there again while the window lives (D-586).
    public PlanScale PlanScale { get; set; } = OfficePlanView.TryScale;

    /// The scale a deck was left in: day or month (D-595), the same for every deck while the window lives.
    public DeckScale DeckScale { get; set; }

    /// The lens the Office came through to the screen that is open: a release opened whole keeps
    /// the chip of the Plan or the dashboard lit (D-595); a deck and the search light none.
    public OfficePage? Lens => Place.Page is OfficePage.Plan or OfficePage.Dashboard ? Place.Page
        : Place.Page == OfficePage.Release ? _lens : null;

    private OfficePage? _lens = OfficePage.Plan;

    /// Enter on a selected release (D-595): the release whole in the main zone, Esc back.
    public void OpenWhole(OfficeStore store, int release) =>
        Go(new OfficePlace(OfficePage.Release, Release: release, Environment: store.Environment.Name));

    /// The Deck screen with a card or a release of an environment selected; the Plan when it has no
    /// deck.
    public static OfficePlace PlaceOf(OfficeData office, string environment, WorkKind kind, int number)
    {
        var deck = kind == WorkKind.Card ? office.FindCard(number)?.Deck : office.FindRelease(number)?.Deck;
        if (deck is not { Length: > 0 })
        {
            return new OfficePlace(OfficePage.Plan);
        }

        return kind == WorkKind.Card
            ? new OfficePlace(OfficePage.Deck, deck, Environment: environment, Card: number)
            : new OfficePlace(OfficePage.Deck, deck, number, environment);
    }

    public void StartSession(OfficeStore store, int number) => SessionAsked?.Invoke(store, number);

    /// A new empty session in the folder of a deck, without a first message (D-565).
    public event Action<OfficeStore, string>? DeckSessionAsked;

    public void StartDeckSession(OfficeStore store, string deck) => DeckSessionAsked?.Invoke(store, deck);

    /// A session is to be started for a release: in the folder of its deck, with the agent told to
    /// take its next card.
    public event Action<OfficeStore, int>? ReleaseSessionAsked;


    /// The conversations of all environments that the session search finds for a query (D-556),
    /// with the sign of each session. The window gives them; until it does the search finds none.
    public Func<string, IReadOnlyList<SearchConversation>> FindConversations { get; set; } = _ => [];

    /// A conversation the search chose is to go on in its own environment, as the palette did.
    public event Action<string>? ConversationAsked;

    public void OpenConversation(string id) => ConversationAsked?.Invoke(id);

    /// The conversations were read again: the screen finds once more.
    public void ConversationsRead() => _view?.Refresh();

    /// R: a new release in the panel of the screen, in this deck or in one chosen there (D-579).
    public void NewRelease(OfficeStore store, string? deck) => _view?.NewRelease(store, deck);

    public void StartReleaseSession(OfficeStore store, int number) => ReleaseSessionAsked?.Invoke(store, number);

    /// The open session of this id is to come forward, in place of a second one for the same work.
    public event Action<string>? SessionOpenAsked;

    public void OpenSession(string session) => SessionOpenAsked?.Invoke(session);

    /// The open session that works on a card or a release of an environment, or null.
    public SessionLink? SessionOf(OfficeStore store, WorkKind kind, int number) =>
        OfficeSessions.Holder(store.Office, kind, number, id => SessionEnvironment is not { } lookup || lookup(id) is not null);

    /// Ctrl+Enter on a card or a release, on every screen: the open session that works on it comes
    /// forward in its own environment, or a new one starts (D-570); never a second one.
    public void EnterSession(OfficeStore store, WorkKind kind, int number)
    {
        if (SessionOf(store, kind, number) is { } link)
        {
            OpenSession(link.Session);
        }
        else if (kind == WorkKind.Card)
        {
            StartSession(store, number);
        }
        else
        {
            StartReleaseSession(store, number);
        }
    }

    /// The environment of an open session by its id, or null when it is not open. The window of a
    /// card says where its linked session runs. Without a terminal around it (a snapshot), every
    /// link counts as open, in the environment of its Office.
    public Func<string, string?>? SessionEnvironment { get; set; }

    /// The scene went to another screen: the tab of its section is lit in the title bar.
    public event Action? PlaceChanged;

    /// One change by the person on a screen without a place of its own for words (the plan, the
    /// search): a refusal is said in the line over the screen until the next change.
    public OfficeResult Change(OfficeStore store, Func<OfficeData, OfficeResult> change)
    {
        var result = store.Change(change);
        Say(OfficeLook.Refusal(result));
        return result;
    }

    /// The same for a change that moves cards between the Office and its archive.
    public OfficeBookResult ChangeBook(OfficeStore store, Func<OfficeBook, OfficeBookResult> change)
    {
        var result = store.ChangeBook(change);
        Say(OfficeLook.Refusal(result));
        return result;
    }

    /// The scene goes off screen: the watch of every folder goes with it.
    public void Leave()
    {
        foreach (var store in Stores)
        {
            store.Dispose();
        }
    }

    private void Say(string? words)
    {
        _said = words;
        ShowTrouble();
    }

    /// The screen is drawn again only when the Offices it shows changed (DrawGate, D-566): a click
    /// on the section already open, or a file saved with the same cards, leaves it as it is.
    private readonly DrawGate _drawn = new();

    private void Redraw()
    {
        if (_drawn.Changed(Place, Stores.Select(store => store.Book).ToList(), Stores.Select(store => store.Trouble).ToList(), Signs(), Around()))
        {
            _view?.Refresh();
            ShowLegend();
        }
    }

    private void ShowPlace()
    {
        _drawn.Changed(Place, Stores.Select(store => store.Book).ToList(), Stores.Select(store => store.Trouble).ToList(), Signs(), Around());
        // The old screen lies over the new one and fades: no empty frame between them, and nothing
        // of another screen shows through (D-566).
        _switch.Keep(_frame);
        _said = null;
        if (Place.Page is OfficePage.Plan or OfficePage.Dashboard)
        {
            _lens = Place.Page;
        }

        _view = Place.Page switch
        {
            OfficePage.Release => new OfficeReleaseView(this, StoreOf(Place.Environment), Place.Release ?? 0),
            OfficePage.Deck => new OfficeDeckView(this, Place.Deck ?? "", Place.Release, Place.Card),
            OfficePage.Plan => new OfficePlanView(this),
            OfficePage.Dashboard => new OfficeDashboardView(this),
            _ => new OfficeSearchView(this),
        };
        _view.Refresh();
        KeysHost.Content = _view.Keys;
        ShowLegend();
        if (_frame.Children.Count > 1)
        {
            _frame.Children.RemoveAt(1);
        }

        _frame.Children.Add(_view.Root);
        ShowTrouble();
        PlaceChanged?.Invoke();
    }

    /// The words of the trouble in the colour of waiting, the page gutter on both sides, a
    /// hairline under them. Gone when the files are well again. Without trouble the line says the
    /// refusal of the last change, if a screen gave one. With two environments the trouble names the
    /// one whose files it is about.
    private void ShowTrouble()
    {
        var troubled = Stores.FirstOrDefault(store => store.Trouble is not null);
        var trouble = troubled is null ? null : Stores.Count > 1 ? troubled.Environment.Name + ": " + troubled.Trouble : troubled.Trouble;
        if ((trouble ?? _said) is not { } words)
        {
            _trouble.Visibility = Visibility.Collapsed;
            _trouble.Child = null;
            return;
        }

        var text = Widgets.Text(words, "TextSmall", "Caution", FontWeights.Normal);
        text.TextWrapping = TextWrapping.Wrap;
        var line = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        line.Children.Add(rule);
        line.Children.Add(new Border { Padding = new Thickness(OfficeParts.Gutter, 8, OfficeParts.Gutter, 8), Child = text });
        _trouble.Child = line;
        _trouble.Visibility = Visibility.Visible;
    }
}
