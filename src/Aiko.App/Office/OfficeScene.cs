using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core.Office;

namespace Aiko.App;

/// The screens of the Office (D-468, D-549). Plan, Decks and Dashboard are the sections in the
/// title bar of the window; a deck opens from Decks; the search opens from the magnifier or by /
/// (D-555).
enum OfficePage
{
    /// The day and the month: cards by today, tomorrow and later this week, releases by month
    /// (D-549).
    Plan,

    /// The register of all decks (D-475, D-554).
    Decks,

    /// One deck: three columns of statuses, cards grouped by releases (D-477).
    Deck,

    /// What was done and what is planned, the limits, what waits for the owner (D-550).
    Dashboard,

    /// The search of the title bar: conversations, releases, cards and the archive (D-555).
    Search,
}

/// Where the Office is: a screen, the deck of the Deck screen with the environment it lives in, and
/// the release to show first. A screen of all environments has no environment. Filter is the group
/// the search opens on: Ctrl+Shift+K opens it on the conversations (D-557).
sealed record OfficePlace(OfficePage Page, string? Deck = null, int? Release = null, string? Environment = null, SearchGroup? Filter = null);

/// What the Office sees of the window around it, for the dashboard (D-549): the latest limits of an
/// environment by its name, the sessions that run now, and the way to open one. The scene of a
/// check has none of them.
sealed record OfficeLive(Func<string, Aiko.Core.LimitSnapshot?> Limits, Func<IReadOnlyList<LiveSession>> Sessions, Action<string> OpenSession)
{
    public static readonly OfficeLive None = new(_ => null, () => [], _ => { });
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

    /// Draws the screen again from the store. Keeps the scroll and what is selected when it can.
    public abstract void Refresh();

    /// The picture and the panel on the right of the screen, whose panel Ctrl+B folds (D-560).
    public abstract StageSplit Split { get; }

    /// The card or the release selected on the screen, which Ctrl+Enter goes into; null when the
    /// selection is something else or nothing.
    protected abstract OfficeWork? Selected { get; }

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
}

/// A card or a release of the Office of one environment.
sealed record OfficeWork(OfficeStore Store, WorkKind Kind, int Number);

/// The Office inside the terminal window, on the place of the list and the terminal, as the
/// settings are (D-468). It shows the Offices of all environments at once (D-521): one store per
/// environment, in the order of the settings, each with its own files. The way back is the tab of an
/// environment or Esc. Over every screen stands one line when the files are in trouble
/// (OfficeStore.Trouble): the screens do not each say it.
sealed class OfficeScene : Border
{
    private readonly Stack<OfficePlace> _back = new();
    private readonly DockPanel _frame = new();
    private readonly Grid _stack = new();
    private readonly Crossfade _switch;
    private readonly Border _trouble = new() { Visibility = Visibility.Collapsed };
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
        Child = _stack;
        foreach (var store in Stores)
        {
            store.Changed += () =>
            {
                Redraw();
                ShowTrouble();
            };
            store.Watch();
        }

        Place = place ?? new OfficePlace(OfficePage.Decks);
        ShowPlace();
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

    /// The limits and the sessions of the window, for the dashboard.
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

    /// Ctrl+B: the panel on the right of the screen folds away or comes back.
    public void TogglePanel() => _view?.Split.ToggleFold();

    /// Ctrl+Shift+T on a deck starts its session; elsewhere the key is the window's (D-565).
    public bool StartDeckSessionHere()
    {
        if (_view is not OfficeDeckView deck)
        {
            return false;
        }

        deck.StartSession();
        return true;
    }

    /// The sessions of the window changed: the dashboard says again who waits, and a screen whose
    /// rows carry the sign of a session draws again when one of those signs changed (D-578).
    public void SessionsChanged()
    {
        (_view as OfficeDashboardView)?.SessionsChanged();
        Redraw();
    }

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

    public bool CanGoBack => _back.Count > 0;

    /// A card of an environment is to be opened in its own window (D-479). A number alone does not
    /// name a card: each environment counts its own.
    public event Action<OfficeStore, int>? CardAsked;

    /// A session is to be started for a card: in the folder of its deck, on its release (D-481, D-497).
    public event Action<OfficeStore, int>? SessionAsked;

    public void Go(OfficePlace place)
    {
        if (place == Place)
        {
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

    public void OpenCard(OfficeStore store, int number) => CardAsked?.Invoke(store, number);

    public void StartSession(OfficeStore store, int number) => SessionAsked?.Invoke(store, number);

    /// A new empty session in the folder of a deck, without a first message (D-565).
    public event Action<OfficeStore, string>? DeckSessionAsked;

    public void StartDeckSession(OfficeStore store, string deck) => DeckSessionAsked?.Invoke(store, deck);

    /// A release or a goal is to be opened in its own window (D-515).
    public event Action<OfficeStore, int>? ReleaseAsked;

    /// The window of a new release is to open, in this deck or in one chosen in the window.
    public event Action<OfficeStore, string?>? NewReleaseAsked;

    /// A session is to be started for a release: in the folder of its deck, with the agent told to
    /// take its next card.
    public event Action<OfficeStore, int>? ReleaseSessionAsked;

    public void OpenRelease(OfficeStore store, int number) => ReleaseAsked?.Invoke(store, number);

    /// The conversations of all environments that the session search finds for a query (D-556),
    /// with the sign of each session. The window gives them; until it does the search finds none.
    public Func<string, IReadOnlyList<SearchConversation>> FindConversations { get; set; } = _ => [];

    /// A conversation the search chose is to go on in its own environment, as the palette did.
    public event Action<string>? ConversationAsked;

    public void OpenConversation(string id) => ConversationAsked?.Invoke(id);

    /// The conversations were read again: the screen finds once more.
    public void ConversationsRead() => _view?.Refresh();

    public void NewRelease(OfficeStore store, string? deck) => NewReleaseAsked?.Invoke(store, deck);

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
        if (_drawn.Changed(Place, Stores.Select(store => store.Book).ToList(), Stores.Select(store => store.Trouble).ToList(), Signs()))
        {
            _view?.Refresh();
        }
    }

    private void ShowPlace()
    {
        _drawn.Changed(Place, Stores.Select(store => store.Book).ToList(), Stores.Select(store => store.Trouble).ToList(), Signs());
        // The old screen lies over the new one and fades: no empty frame between them, and nothing
        // of another screen shows through (D-566).
        _switch.Keep(_frame);
        _said = null;
        _view = Place.Page switch
        {
            OfficePage.Deck => new OfficeDeckView(this, Place.Deck ?? "", Place.Release),
            OfficePage.Plan => new OfficePlanView(this),
            OfficePage.Dashboard => new OfficeDashboardView(this),
            OfficePage.Search => new OfficeSearchView(this),
            _ => new OfficeDecksView(this),
        };
        _view.Refresh();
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
