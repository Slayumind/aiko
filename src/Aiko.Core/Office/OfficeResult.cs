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

    /// The release still has criteria without a tick; Count says how many. It ships, or the goal
    /// is reached, only with every criterion ticked, as a card is done only with its checklist
    /// closed (D-480, D-515).
    OpenCriteria,

    /// Only the owner may do this, or the agent on the owner's direct word (D-469).
    OwnerOnly,

    /// The card is not in the release of the session.
    OtherDeck,

    /// An open blocker holds the criterion; Count says how many (D-564).
    HeldCriterion,

    /// The release is shipped or the goal reached: it takes no changes.
    Shipped,

    /// Blocking would make a loop, or a card would block itself.
    BlockLoop,

    /// A step along the row past its end, or a step of a done card: «done» is a decision of its
    /// own (D-588).
    Edge,

    /// Today already holds the daily norm: the agent asks the owner before it takes one more card
    /// (D-588).
    TodayFull,

    /// Another session already works on this card (D-497).
    TakenBySession,

    /// The card is not repeating.
    NotRepeating,

    /// The Office files could not be read or written just now: another program holds them, or
    /// there are no rights. Nothing was changed.
    Busy,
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
