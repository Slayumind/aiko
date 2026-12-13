import Foundation

/// Why a change was not made. The window and the agent tools turn it into words of their own.
public enum OfficeRefusal: Sendable, Equatable {
    /// No such deck, card or release.
    case notFound

    /// The deck code is not 2 to 6 Latin letters or digits with a letter first, or it is taken.
    case badCode
    case codeTaken

    /// The title is empty.
    case emptyTitle

    /// The card still has open checklist items; count says how many (D-480).
    case openChecklist

    /// The release still has criteria without a tick; count says how many. It ships, or the goal
    /// is reached, only with every criterion ticked, as a card is done only with its checklist
    /// closed (D-480, D-515).
    case openCriteria

    /// Only the owner may do this, or the agent on the owner's direct word (D-469).
    case ownerOnly

    /// The card is not in the release of the session.
    case otherDeck

    /// An open blocker holds the criterion; count says how many (D-564).
    case heldCriterion

    /// The release is shipped or the goal reached: it takes no changes.
    case shipped

    /// Blocking would make a loop, or a card would block itself.
    case blockLoop

    /// A step along the row past its end, or a step of a done card: «done» is a decision of its
    /// own (D-588).
    case edge

    /// Another session already works on this card (D-497).
    case takenBySession

    /// The card is not repeating.
    case notRepeating

    /// The Office files could not be read or written just now: another program holds them, or
    /// there are no rights. Nothing was changed.
    case busy
}

/// What a change gave: the Office after it, or the reason it was refused. Number is the card or
/// release the change made or touched.
public struct OfficeResult: Sendable, Equatable, OfficeRecord {
    public var office: OfficeData
    public var refusal: OfficeRefusal?
    public var count: Int
    public var number: Int?

    public init(_ office: OfficeData, refusal: OfficeRefusal? = nil, count: Int = 0, number: Int? = nil) {
        self.office = office
        self.refusal = refusal
        self.count = count
        self.number = number
    }

    public var done: Bool { refusal == nil }

    public static func refused(_ office: OfficeData, _ refusal: OfficeRefusal, count: Int = 0) -> OfficeResult {
        OfficeResult(office, refusal: refusal, count: count)
    }
}

/// The Office and its archive together, for the changes that move cards between the two files.
public struct OfficeBook: Sendable, Equatable, OfficeRecord {
    public var office: OfficeData
    public var archive: OfficeArchive

    public init(_ office: OfficeData, _ archive: OfficeArchive) {
        self.office = office
        self.archive = archive
    }
}

public struct OfficeBookResult: Sendable, Equatable {
    public var book: OfficeBook
    public var refusal: OfficeRefusal?

    public init(_ book: OfficeBook, refusal: OfficeRefusal? = nil) {
        self.book = book
        self.refusal = refusal
    }

    public var done: Bool { refusal == nil }
}
