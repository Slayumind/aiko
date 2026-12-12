import AikoKit
import Combine
import Foundation

/// What the terminal window shows, for its SwiftUI parts: the tabs of the title bar, the rows of the
/// list and which session is chosen. TerminalHost changes it; the views only read it and call back.
@MainActor
final class TerminalState: ObservableObject {
    @Published var environments: [String] = []
    @Published var environment = ""
    @Published var tabs: [TabItem] = []
    @Published var groups: [RowGroup] = []
    @Published var chosen: String?
    /// The window is narrower than WindowPlace.narrowBelow: the list opens under the tab of the
    /// chosen environment, over the terminal (D-376, D-535).
    @Published var narrow = false
    /// How much of the tabs fits the width of the window (TitleTabs).
    @Published var form = TitleTabForm.full
    /// The list of a narrow window is open under the tab of its environment, this far from the left.
    @Published var listPopOpen = false
    @Published var listPopLeft: CGFloat = 0
    /// The card of limits of the environment under the pointer (D-535), this far from the left.
    @Published var limits: LimitsPop?
    @Published var limitsLeft: CGFloat = 0
    /// Where each environment tab stands in the bar, from the left, before the zoom.
    var tabFrames: [String: CGRect] = [:]
    /// A row being dragged (D-400): the list keeps its order until the copy has landed.
    var dragging: String?
    /// Where each row stands in the list, for a self test that drags one.
    var rowFramesForCheck: [String: CGRect] = [:]
    @Published var settingsOpen = false
    /// The Office is on the place of the list and the terminal (D-468): the screen it shows, whose
    /// section is lit among the tabs; nil while the sessions are shown.
    @Published var office: OfficePage?
    /// A quiet dot on the gear while a newer version is out (D-391).
    @Published var updateDot = false
    @Published var stage = StageMessage.none

    /// The release or lone card the chosen session works on, at the right of the terminal's top
    /// line (D-497), with the icon of its deck.
    @Published var officeLine: (line: SessionLine, deck: OfficeDeck?)?

    /// The question of the guard the chosen session waits on (D-594), and the height its strip
    /// takes, before the zoom.
    @Published var guardStrip: GuardStrip?
    var onGuardHeight: ((CGFloat) -> Void)?

    var onRetry: (() -> Void)?
    var onInstallPage: (() -> Void)?

    /// The answer to the question before stopping: true stops the programs.
    var onAnswer: ((Bool) -> Void)?

    var onEnvironment: ((String) -> Void)?
    var onChoose: ((String) -> Void)?
    /// A session moved in its folder, before the one named, or to the end of it (D-400).
    var onMove: ((String, String?) -> Void)?
    /// A drag ended where it began: the list follows the sessions again.
    var onDragEnded: (() -> Void)?
    var onNew: ((String, SessionKind) -> Void)?
    var onNewInOtherFolder: (() -> Void)?
    var onRename: ((String, String) -> Void)?
    var onClose: ((String) -> Void)?

    /// Opens the folder in Finder; false when the folder is gone from the disk.
    var onOpenFolder: ((String) -> Bool)?
    var onSignIn: ((String) -> Void)?
    var onSearch: (() -> Void)?
    var onSettings: (() -> Void)?
    /// The tab of a section of the Office: Today, Roadmap, Decks or Archive (D-535).
    var onSection: ((OfficePage) -> Void)?
    /// The pointer came onto the tab of an environment or left it; onto the card of limits or off it.
    var onTabHover: ((String, Bool) -> Void)?
    var onLimitsHover: ((Bool) -> Void)?

    /// The name of the release or card at the terminal opens its window; the cross unlinks.
    var onOfficeLineOpen: (() -> Void)?
    var onOfficeLineUnlink: (() -> Void)?
}
