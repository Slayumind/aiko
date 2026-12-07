using Aiko.Core.Office;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The Office inside the terminal window (D-468): it comes on the place of the list and the
/// terminal, as the settings do, and shows the Office of the chosen environment.
sealed partial class TerminalHost
{
    private OfficeScene? _officeScene;

    /// The window has been shown once: the dashboard opens only the first time (D-549).
    private bool _shownOnce;

    public bool OfficeOpen => _officeScene is not null;

    /// Whether some environment has an Office folder.
    private bool HasOffice => _settings.Environments.Any(environment => environment.OfficeFolder is not null);

    /// A new window opens on the dashboard while no session runs (D-549); later shows keep what the
    /// window shows.
    private void OpenOnDashboardOnce()
    {
        if (_shownOnce)
        {
            return;
        }

        _shownOnce = true;
        var running = _terminals.Values.Count(terminal => terminal.IsRunning);
        if (TerminalWindowModel.OpensOnDashboard(running, HasOffice) && NewOffice(new OfficePlace(OfficePage.Dashboard)) is { } scene)
        {
            _officeScene = scene;
            _panel.ShowOffice(scene);
            _window.Dispatcher.BeginInvoke(() => scene.Focus(), System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    /// The magnifier and / (D-555): the search of the Office. Without an Office it is the palette of
    /// sessions, the search there is.
    private void OpenSearch()
    {
        if (HasOffice)
        {
            OpenOffice(new OfficePlace(OfficePage.Search));
        }
        else
        {
            OpenSessionPalette();
        }
    }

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

        office.Leave();
        _officeScene = null;
        _panel.ShowOffice(null);
        Draw();
        _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void WireOffice()
    {
        // / opens the search on a screen of the Office (D-555). A field that takes text keeps it,
        // and the sessions keep / for the commands of Claude Code.
        _window.TextInput += (_, e) =>
        {
            if (e.Text == "/" && !e.Handled && _officeScene is not null)
            {
                e.Handled = true;
                OpenSearch();
            }
        };

        // Esc goes back a screen in the Office, and from its first screen back to the session.
        _window.KeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Escape || e.Handled || _officeScene is not { } office)
            {
                return;
            }

            e.Handled = true;
            if (office.CanGoBack)
            {
                office.Back();
            }
            else
            {
                CloseOffice();
            }
        };
    }

    /// The Office of every environment that has an Office folder, in the order of the settings, or
    /// null when none has.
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

        var scene = new OfficeScene(stores, place);
        scene.CardAsked += (store, number) => OfficeWindow.OpenCard(scene, store, number, _window);
        scene.SessionAsked += StartForCard;
        scene.ReleaseAsked += (store, number) => OfficeWindow.OpenRelease(scene, store, number, _window);
        scene.NewReleaseAsked += (store, deck) => OfficeWindow.NewRelease(scene, store, deck, _window);
        scene.ReleaseSessionAsked += StartForRelease;
        scene.SessionOpenAsked += GoToSession;
        scene.SessionEnvironment = id => _sessions.Find(id) is { Closed: false } session ? session.Environment : null;

        // The lit section in the title bar follows the screen.
        scene.PlaceChanged += () => Draw();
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

    /// A session for a card starts in the first folder of its deck, or in the Office folder when the
    /// deck has none (D-481).
    private void StartForCard(OfficeStore store, int number)
    {
        if (store.Office.FindCard(number) is not { } card)
        {
            return;
        }

        var folder = store.Office.FindDeck(card.Deck)?.Folders.FirstOrDefault() ?? store.Folder;
        CloseOffice();
        LinkNew(store, StartIn(folder, SessionKind.Claude, ""), (office, session) => OfficeSessions.LinkToCard(office, session, number, OfficeStore.Now));
    }

    /// A session for a release starts where a session for its cards would, and its first message
    /// asks the agent to take the next card of the release (D-497, D-515).
    private void StartForRelease(OfficeStore store, int number)
    {
        if (store.Office.FindRelease(number) is not { } release)
        {
            return;
        }

        var deck = store.Office.FindDeck(release.Deck);
        var folder = deck?.Folders.FirstOrDefault() ?? store.Folder;
        var prompt = string.Format(System.Globalization.CultureInfo.CurrentCulture, Aiko.Core.Strings.OfficeReleaseSessionPrompt, release.Name, deck?.Code ?? release.Deck);
        CloseOffice();
        LinkNew(store, StartIn(folder, SessionKind.Claude, prompt), (office, session) => OfficeSessions.LinkToRelease(office, session, number, OfficeStore.Now));
    }
}
