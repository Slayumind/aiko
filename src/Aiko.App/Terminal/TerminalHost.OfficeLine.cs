using Aiko.Core.Office;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The release or card a session works on, at the right of the terminal's top line (D-497, D-498).
/// While the window is open it watches the Office of the chosen environment, so the count of done
/// cards follows the agent; with the window closed nothing watches.
sealed partial class TerminalHost
{
    private OfficeStore? _officeWatch;

    private void WireOfficeLine()
    {
        _panel.OfficeLineOpened += OpenOfficeLine;
        _panel.OfficeLineUnlinked += () =>
        {
            if (_model.Session(_sessions) is { } session && OfficeWatch() is { } store)
            {
                store.Change(office => new OfficeResult(OfficeSessions.Unlink(office, session.Id)));

                // The cross goes with the line, and the keys it took with the press go to the terminal.
                FocusOpenTerminal();
            }
        };
    }

    /// The line of the chosen session, or null.
    private OfficeLineView? OfficeLineOf(TerminalSession? session)
    {
        if (session is not { Kind: SessionKind.Claude } || OfficeWatch() is not { } store)
        {
            return null;
        }

        var office = store.Office;
        return OfficeSessions.Line(office, session.Id) is { } line ? new OfficeLineView(line, office.FindDeck(line.Deck)) : null;
    }

    /// The Office of the chosen environment, watched while the window is open. A link of a session
    /// that is no longer in the list goes when the watch starts.
    private OfficeStore? OfficeWatch()
    {
        if (Environment() is not { OfficeFolder: not null } environment)
        {
            StopOfficeLine();
            return null;
        }

        if (_officeWatch is { } open && open.Environment.Name == environment.Name)
        {
            return open;
        }

        StopOfficeLine();
        var store = new OfficeStore(environment, _window.Dispatcher);
        store.Changed += () =>
        {
            Draw();
            KeepWork(refresh: true);
        };
        store.Watch();
        _officeWatch = store;

        var sessions = _sessions.Sessions.Where(s => !s.Closed).Select(s => s.Id).ToHashSet();
        if (store.Office.Sessions.Any(link => !sessions.Contains(link.Session)))
        {
            store.Change(office => new OfficeResult(OfficeSessions.KeepOnly(office, sessions)));
        }

        return store;
    }

    private void StopOfficeLine()
    {
        _officeWatch?.Dispose();
        _officeWatch = null;
    }

    /// The page in the panel at the right of the terminal and the session it belongs to (D-590).
    private SessionWork? _work;
    private string? _workSession;

    /// A click on the line opens its release or card in the panel at the right of the terminal,
    /// and a second click takes it away; the session stays where it is (D-590).
    private void OpenOfficeLine()
    {
        if (_panel.Work is not null)
        {
            _panel.CloseWork();
            return;
        }

        if (_model.Session(_sessions) is not { } session || OfficeWatch() is not { } store
            || OfficeSessions.Line(store.Office, session.Id) is not { } line)
        {
            return;
        }

        var work = new SessionWork(
            store,
            _panel.WorkHolder,
            id => _sessions.Find(id) is { Closed: false } open ? open.Environment : null,
            _panel.ShowWork,
            place =>
            {
                _panel.CloseWork();
                OpenOffice(place);
            },
            GoToSession,
            (from, kind, number) =>
            {
                if (kind == WorkKind.Release)
                {
                    StartForRelease(from, number);
                }
                else
                {
                    StartForCard(from, number);
                }
            });
        work.Closed = _panel.CloseWork;
        _work = work;
        _workSession = session.Id;
        _panel.ShowWork(line.Release is { } release ? work.Page(WorkKind.Release, release, work.Closed) : work.Page(WorkKind.Card, line.Card!.Value, work.Closed));
    }

    /// The page goes away when the session changes or is no longer linked; refresh: the Office changed,
    /// and the page draws what it shows again.
    private void KeepWork(bool refresh)
    {
        if (_panel.Work is not { } page)
        {
            return;
        }

        if (OfficeWatch() is not { } store || store != _work?.Store
            || !OfficeSessions.PanelStays(store.Office, _workSession, _model.Session(_sessions)?.Id))
        {
            _panel.CloseWork();
            return;
        }

        if (refresh)
        {
            page.Refresh();
        }
    }

    /// The new session of a card or a release works on it from its first message (D-481, D-497).
    /// The link goes into the Office of the card's environment: the window shows both (D-521).
    private static void LinkNew(OfficeStore store, string? session, Func<OfficeData, string, OfficeResult> link)
    {
        if (session is not null)
        {
            store.Change(office => link(office, session));
        }
    }
}
