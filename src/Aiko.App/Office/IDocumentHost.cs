using System.Windows.Input;
using Aiko.Core.Office;

namespace Aiko.App;

/// What a card or a release page needs from the place that shows it: a screen of the Office
/// (OfficeScene), or the session whose card stands at the right of its terminal (D-590). The page
/// is the same in both; only what its links and keys lead to differs.
interface IDocumentHost
{
    /// The Offices of every environment: a release page picks its deck among them.
    IReadOnlyList<OfficeStore> Stores { get; }

    /// The environment of an open session by its id, or null when it is not open; null for a host
    /// that does not know the sessions.
    Func<string, string?>? SessionEnvironment { get; }

    /// A link of the page leads to a screen of the Office: the deck of a card.
    void Go(OfficePlace place);

    /// A card of a release, or the release of a card, was asked for from the page.
    void OpenCard(OfficeStore store, int number);

    void OpenRelease(OfficeStore store, int number);

    /// A name in the words of a page leads to another page (D-644): it takes the place of this one in
    /// the same panel, and Esc brings this one back. open makes it from what closes it.
    void Follow(OfficeDocumentPage from, Func<Action, OfficeDocumentPage> open);

    /// Ctrl+Enter on the page: into the session of the card or release, a new one when none runs.
    void EnterSession(OfficeStore store, WorkKind kind, int number);

    /// The open session that works on the card or release, or null.
    SessionLink? SessionOf(OfficeStore store, WorkKind kind, int number);

    /// A key went up anywhere in the place: a held Space ends there.
    event KeyEventHandler PreviewKeyUp;
}
