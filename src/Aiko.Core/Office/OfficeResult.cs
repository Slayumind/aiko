namespace Aiko.Core.Office;

/// Why a change was not made. The window and the agent tools turn it into words of their own.
public enum OfficeRefusal
{
    /// No such deck, card or release.
    NotFound,

    /// The deck code is not 2 to 6 Latin letters or digits with a letter first, or it is taken.
    BadCode,
    CodeTaken,

    /// The title is empty.
    EmptyTitle,

    /// The card still has open checklist items; Count says how many (D-480).
    OpenChecklist,

    /// Only the owner may do this, or the agent on the owner's direct word (D-469).
    OwnerOnly,

    /// The release belongs to another deck than the card.
    OtherDeck,

    /// The release is shipped or the goal reached: it takes no changes.
    Shipped,

    /// Blocking would make a loop, or a card would block itself.
    BlockLoop,

    /// A done card cannot go into focus.
    DoneCard,

    /// Another session already works on this card (D-497).
    TakenBySession,

    /// The card is not repeating.
    NotRepeating,
}

/// What a change gave: the Office after it, or the reason it was refused. Number is the card or
/// release the change made or touched.
public sealed record OfficeResult(OfficeData Office, OfficeRefusal? Refusal = null, int Count = 0, int? Number = null)
{
    public bool Done => Refusal is null;

    public static OfficeResult Refused(OfficeData office, OfficeRefusal refusal, int count = 0) => new(office, refusal, count);
}

/// The Office and its archive together, for the changes that move cards between the two files.
public sealed record OfficeBook(OfficeData Office, OfficeArchive Archive);

public sealed record OfficeBookResult(OfficeBook Book, OfficeRefusal? Refusal = null)
{
    public bool Done => Refusal is null;
}
