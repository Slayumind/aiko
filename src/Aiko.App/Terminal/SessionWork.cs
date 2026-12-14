using System.Windows;
using System.Windows.Input;
using Aiko.Core.Office;

namespace Aiko.App;

/// The host of the card or release page at the right of a session's terminal (D-590). A card or a
/// release asked for from the page opens in the same panel; a link to a deck leaves for the
/// Office; Ctrl+Enter goes into the session of the card or release, as on every screen (D-570).
sealed class SessionWork(
    OfficeStore store,
    UIElement holder,
    Func<string, string?> sessionEnvironment,
    Action<OfficeDocumentPage> show,
    Action<OfficePlace> goToOffice,
    Action<string> openSession,
    Action<OfficeStore, WorkKind, int> startSession) : IDocumentHost
{
    public IReadOnlyList<OfficeStore> Stores { get; } = [store];

    public Func<string, string?>? SessionEnvironment => sessionEnvironment;

    public OfficeStore Store => store;

    public event KeyEventHandler PreviewKeyUp
    {
        add => holder.PreviewKeyUp += value;
        remove => holder.PreviewKeyUp -= value;
    }

    /// The page of a card or a release of this Office; Esc or the page itself closes it.
    public OfficeDocumentPage Page(WorkKind kind, int number, Action close) => kind == WorkKind.Release
        ? new OfficeReleasePage(this, store, number, null, close)
        : new OfficeCardPage(this, store, number, close);

    public void Go(OfficePlace place) => goToOffice(place);

    public void OpenCard(OfficeStore from, int number) => show(Page(WorkKind.Card, number, Closed));

    public void OpenRelease(OfficeStore from, int number) => show(Page(WorkKind.Release, number, Closed));

    public void Follow(OfficeDocumentPage from, Func<Action, OfficeDocumentPage> open)
    {
        var page = open(() =>
        {
            from.Refresh();
            show(from);
        });
        page.Followed = true;
        show(page);
    }

    public void EnterSession(OfficeStore from, WorkKind kind, int number)
    {
        if (SessionOf(from, kind, number) is { } link)
        {
            openSession(link.Session);
        }
        else
        {
            startSession(from, kind, number);
        }
    }

    public SessionLink? SessionOf(OfficeStore from, WorkKind kind, int number) =>
        OfficeSessions.Holder(from.Office, kind, number, id => sessionEnvironment(id) is not null);

    /// The page asked to close: it has nothing to show any more.
    public Action Closed { get; set; } = () => { };
}
