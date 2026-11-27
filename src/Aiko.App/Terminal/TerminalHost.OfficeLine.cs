using Aiko.Core.Office;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The release or card a session works on, at the right of the terminal's top line (D-497, D-498).
/// While the window is open it watches the Office of the chosen environment, so the count of done
/// cards follows the agent; with the window closed nothing watches.
sealed partial class TerminalHost
{
    private OfficeStore? _officeWatch;

    /// The scene the windows of a release or a card belong to when the Office is not on screen.
    private OfficeScene? _lineScene;

    private void WireOfficeLine()
    {
        _panel.OfficeLineOpened += OpenOfficeLine;
        _panel.OfficeLineUnlinked += () =>
        {
            if (_model.Session(_sessions) is { } session && OfficeWatch() is { } store)
            {
                store.Change(office => new OfficeResult(OfficeSessions.Unlink(office, session.Id)));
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
        store.Changed += () => Draw();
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
        _lineScene?.Leave();
        _lineScene = null;
        _officeWatch?.Dispose();
        _officeWatch = null;
    }

    /// A release opens in its window, a lone card in its own; over the session, without leaving it.
    private void OpenOfficeLine()
    {
        if (_model.Session(_sessions) is not { } session || OfficeWatch() is not { } store
            || OfficeSessions.Line(store.Office, session.Id) is not { } line
            || Environment() is not { } environment)
        {
            return;
        }

        if ((_officeScene ?? (_lineScene ??= NewOffice(null))) is not { } scene)
        {
            return;
        }

        var own = scene.StoreOf(environment.Name);
        if (line.Release is { } release)
        {
            OfficeWindow.OpenRelease(scene, own, release, _window);
        }
        else if (line.Card is { } card)
        {
            OfficeWindow.OpenCard(scene, own, card, _window);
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
