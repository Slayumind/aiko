using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The Office inside the window (D-468, D-595): the second branch. It comes on the main zone, its
/// column of decks in the left column, and shows the Offices of all environments.
sealed partial class TerminalHost
{
    private OfficeScene? _officeScene;

    /// The window has been shown once: the Plan opens only the first time (D-549, D-607).
    private bool _shownOnce;

    public bool OfficeOpen => _officeScene is not null;

    /// Where the Office was left: the branch opens there again while the window lives.
    private OfficePlace? _officeLeft;

    /// A chip of the branches or Ctrl+1 and Ctrl+2 (D-595): the agents of the chosen environment, or
    /// the Office where it was left, the Plan the first time.
    private void ToBranch(WindowBranch branch)
    {
        if (branch == WindowBranch.Agents)
        {
            CloseSettings();
            CloseOffice();
            Draw();
            return;
        }

        OpenOffice(_officeScene is null ? _officeLeft ?? new OfficePlace(OfficePage.Plan) : null);
    }

    /// Whether some environment has an Office folder.
    private bool HasOffice => _settings.Environments.Any(environment => environment.OfficeFolder is not null);

    /// A new window opens on the Plan while no session runs (D-549, D-607); later shows keep what the
    /// window shows. A window opened for a screen of the Office or for the settings keeps that place.
    private void OpenOnOfficeOnce()
    {
        if (_shownOnce)
        {
            return;
        }

        _shownOnce = true;
        var running = _terminals.Values.Count(terminal => terminal.IsRunning);
        var placeAsked = _officeScene is not null || SettingsOpen;
        if (TerminalWindowModel.OpensOnOffice(running, HasOffice, placeAsked) && NewOffice(new OfficePlace(OfficePage.Plan)) is { } scene)
        {
            _officeScene = scene;
            _panel.ShowOffice(scene);
            _window.Dispatcher.BeginInvoke(() => scene.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    /// The magnifier and / (D-555): the search of the Office. Ctrl+Shift+K opens it on the
    /// conversations, where the palette of sessions was (D-557).
    private void OpenSearch() => OpenOffice(new OfficePlace(OfficePage.Search));

    private void OpenConversationSearch() => OpenOffice(new OfficePlace(OfficePage.Search, Filter: SearchGroup.Conversations));

    /// For --try-shell: the screen of the Office that is open, or null.
    internal OfficePage? OfficePageForCheck => _officeScene?.Place.Page;

    /// Opens the Office of all environments at a place, or moves the open one there (D-521). The
    /// settings close: one scene stands on the place of the terminal at a time.
    public void OpenOffice(OfficePlace? place = null)
    {
        CloseSettings();
        if (_officeScene is { } open)
        {
            if (place is not null)
            {
                open.Go(place);
            }
        }
        else if (NewOffice(place) is { } scene)
        {
            _officeScene = scene;
            _panel.ShowOffice(_officeScene);
        }
        else
        {
            // No environment has its Office on: the branch asks the question of the checklist,
            // in the same place and words (D-601).
            OpenChecklist(Aiko.Core.ChecklistItem.Office);
            return;
        }

        Draw();
        Show();
        _window.Focus();
        _officeScene.Focus();
    }

    /// Back to the same session, as it was.
    public void CloseOffice()
    {
        if (_officeScene is not { } office)
        {
            return;
        }

        _officeLeft = office.Place;
        office.Leave();
        _officeScene = null;
        _panel.ShowOffice(null);
        Draw();
        _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void WireOffice()
    {
        // Esc goes back a screen in the Office; on its first screen it stays: the Office is a
        // branch, and the agents are Ctrl+1 away (D-595).
        _window.KeyDown += (_, e) =>
        {
            if (!InputKeys.IsKey(e.Key, InputAction.Back) || e.Handled || _officeScene is not { } office || !office.CanGoBack)
            {
                return;
            }

            e.Handled = true;
            office.Back();
        };
    }

    /// The Office of every environment that has an Office folder, in the order of the settings, or
    /// null when none has. The first line of its keys folds the left column of the window.
    private OfficeScene? NewOffice(OfficePlace? place)
    {
        var stores = _settings.Environments
            .Where(environment => environment.OfficeFolder is not null)
            .Select(environment => new OfficeStore(environment, _window.Dispatcher))
            .ToList();
        if (stores.Count == 0)
        {
            return null;
        }

        var scene = new OfficeScene(stores, place, new OfficeLive(_limitsOf, () => _counts), _panes)
        {
            ColumnFolded = () => _model.ListFolded,
            ColumnToggle = ToggleList,
        };
        scene.SessionAsked += StartForCard;
        scene.DeckSessionAsked += StartForDeck;
        scene.ReleaseSessionAsked += StartForRelease;
        scene.SessionOpenAsked += GoToSession;
        scene.SessionEnvironment = id => _sessions.Find(id) is { Closed: false } session ? session.Environment : null;
        scene.SessionSign = id => _sessions.Find(id) is { Closed: false } && Live(id) is var live
            ? StateSigns.OfSession(live?.Activity)
            : null;

        scene.FindConversations = FindConversations;
        scene.ConversationAsked += id =>
        {
            CloseOffice();
            OpenFound(id);
        };

        // The lit section in the title bar follows the screen; the search reads the conversations
        // again each time it opens.
        scene.PlaceChanged += () =>
        {
            Draw();
            if (scene.Place.Page == OfficePage.Search)
            {
                ReadConversations(scene);
            }
        };
        if (scene.Place.Page == OfficePage.Search)
        {
            ReadConversations(scene);
        }

        return scene;
    }

    /// Enter in the window of a card or a release whose session is open: that session comes
    /// forward, in its environment, and no second one starts.
    private void GoToSession(string id)
    {
        if (_sessions.Find(id) is not { Closed: false } session)
        {
            return;
        }

        CloseOffice();
        Change(_model.ToEnvironment(session.Environment, _sessions).ToSession(id, _sessions));
    }

    /// A session for a card starts in the plan mode: the agent reads the card and proposes a plan
    /// first (D-564).
    private void StartForCard(OfficeStore store, int number)
    {
        if (store.Office.FindCard(number) is { } card)
        {
            LinkNew(store, StartForOffice(store, card.Deck, "", planning: true), (office, session) => OfficeSessions.LinkToCard(office, session, number, OfficeStore.Now));
        }
    }

    /// Ctrl+Shift+T on a deck: with no first message and no plan mode, for a task the owner says
    /// himself (D-565).
    private void StartForDeck(OfficeStore store, string code) => StartForOffice(store, code, "", planning: false);

    /// A session for a release: its first message asks the agent to take the next card of the
    /// release (D-497, D-515).
    private void StartForRelease(OfficeStore store, int number)
    {
        if (store.Office.FindRelease(number) is not { } release)
        {
            return;
        }

        var code = store.Office.FindDeck(release.Deck)?.Code ?? release.Deck;
        var prompt = string.Format(System.Globalization.CultureInfo.CurrentCulture, Aiko.Core.Strings.OfficeReleaseSessionPrompt, release.Name, code);
        LinkNew(store, StartForOffice(store, release.Deck, prompt, planning: true), (office, session) => OfficeSessions.LinkToRelease(office, session, number, OfficeStore.Now));
    }

    /// Every session the Office starts: in the first folder of the deck, or in the Office folder when
    /// the deck has none (D-481), and in the environment of that Office, whichever tab was open
    /// (D-570). The window leaves the Office for the session.
    private string? StartForOffice(OfficeStore store, string? deck, string prompt, bool planning)
    {
        var folder = OfficeRefs.SessionFolder(store.Office, deck, store.Folder);
        CloseOffice();
        _model = _model.ToEnvironment(store.Environment.Name, _sessions);
        return StartIn(folder, SessionKind.Claude, prompt, planning);
    }

    /// The conversations Claude Code keeps in the folders of the environments, read in the
    /// background (D-353): the search finds the sessions of Aiko at once and the rest as soon as
    /// they are read.
    private async void ReadConversations(OfficeScene scene)
    {
        var home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        var folders = _settings.Environments
            .Select(environment => (environment.Name, environment.ConfigDirectories.FirstOrDefault() ?? ClaudeConfigFolder.Resolve(null, home)))
            .ToList();
        _conversations = await _shelf.LoadAsync(folders);
        if (ReferenceEquals(_officeScene, scene))
        {
            scene.ConversationsRead();
        }
    }

    /// What the session search finds for the search of the Office, open sessions with the sign of
    /// their row (`?` when the agent asked), closed ones and the ones started outside Aiko asleep.
    private IReadOnlyList<SearchConversation> FindConversations(string query)
    {
        var found = SessionSearch.Find(_sessions, _conversations, query);
        var rows = _settings.Environments
            .SelectMany(environment => SessionRows.For(_sessions, environment.Name, Live))
            .SelectMany(group => group.Rows)
            .ToDictionary(row => row.Id);
        return
        [
            .. found.Open.Select(hit => new SearchConversation(hit, rows.TryGetValue(hit.Id, out var row) ? SessionRows.Sign(row) : StateSigns.OfSession(null))),
            .. found.Closed.Concat(found.Outside).Select(hit => new SearchConversation(hit, StateSigns.OfSession(null))),
        ];
    }

    /// A conversation the search chose: a session of the list opens, a closed one comes back, and a
    /// conversation started outside Aiko joins the list and continues with --resume.
    private void OpenFound(string id)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // A conversation a session went on in opens that session, never a second one beside it.
        id = _sessions.OwnerOfConversation(id)?.Id ?? id;
        if (_sessions.Find(id) is not null)
        {
            _sessions = _sessions.Reopen(id, now);
        }
        else if (_conversations.FirstOrDefault(conversation => conversation.Id == id) is { } conversation)
        {
            _sessions = _sessions.Found(conversation, now);
        }

        if (_sessions.Find(id) is not { } session)
        {
            return;
        }

        Save();
        Change(_model.ToEnvironment(session.Environment, _sessions).ToSession(id, _sessions));
    }
}
