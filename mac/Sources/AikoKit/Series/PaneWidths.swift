import Foundation

/// A side panel of the window whose width the person sets: the list of sessions on the left, and
/// the panel on the right of each screen of the Office (D-560), and the card or release of a
/// session at the right of its terminal (D-590). The twin of Pane in PaneWidths.cs;
/// the raw value is its key in terminal.json.
public enum Pane: String, CaseIterable, Sendable {
    case sessions
    case plan
    case decks
    case deck
    case dashboard
    case search
    case work
}

/// Where a drag of the line of a panel ends: the panel folds away, or stands at this width.
public struct PaneDrop: Sendable, Equatable {
    public let folded: Bool
    public let width: Double

    public init(folded: Bool, width: Double) {
        self.folded = folded
        self.width = width
    }
}

/// The rule of the width of a side panel (D-560). A drag of its line sets the width between
/// min and maxShare of the window; let go far under min, the panel folds away, as Cmd+B does.
/// A narrow window squeezes the width it shows, and the saved width stays as it was. The twin of
/// PaneWidths.cs.
public enum PaneWidths {
    /// The narrowest a panel stands: its words still read.
    public static let min: Double = 200

    /// The widest a panel stands, as a share of the window: the picture keeps the larger part.
    public static let maxShare: Double = 0.45

    /// A drag that ends under this width folds the panel away.
    public static let foldBelow: Double = 120

    /// The width before any drag, and after a double click on the line.
    public static func defaultWidth(_ pane: Pane) -> Double { pane == .sessions ? 252 : 280 }

    /// The name of the panel in the file of the sessions: "sessions", "dashboard".
    public static func key(_ pane: Pane) -> String { pane.rawValue }

    /// The width a panel shows in a window this wide: the saved one or the default, kept between
    /// min and maxShare of the window. A window too narrow for both still gives min.
    public static func shown(_ pane: Pane, saved: Double?, window: Double) -> Double {
        clamp(saved ?? defaultWidth(pane), window: window)
    }

    /// The panel while its line is dragged to this width, and where it stays when the line is let go.
    public static func dropped(_ width: Double, window: Double) -> PaneDrop {
        width < foldBelow ? PaneDrop(folded: true, width: 0) : PaneDrop(folded: false, width: clamp(width, window: window))
    }

    /// The keys line of a screen with a panel: "Cmd+B collapse", or "Cmd+B expand" while the panel
    /// is folded, just before "/ search", or at the end of a line without it.
    public static func withToggle(_ keys: [KeyPair], folded: Bool) -> [KeyPair] {
        let toggle = KeyPair(InputMap.key(.togglePanel), folded ? Strings.keysUnfold : Strings.keysFold)
        let at = keys.firstIndex { $0.key == KeyPairs.search.key } ?? keys.count
        return Array(keys[..<at]) + [toggle] + Array(keys[at...])
    }

    private static func clamp(_ width: Double, window: Double) -> Double {
        let widest = Swift.max(min, (window * maxShare).rounded(.down))
        return Swift.min(Swift.max(width, min), widest).rounded()
    }
}
