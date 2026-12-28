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
    /// Cmd+B folded the column away, or a narrow window did by itself (D-558, D-595).
    @Published var columnFolded = false

    /// Aiko is on in some environment: the chip of the agents has her face (D-199).
    @Published var persona = false

    /// The first run has nothing to switch: its title bar keeps only the window buttons (D-394).
    @Published var firstRun = false

    /// The card or release at the right of the terminal (D-590).
    @Published var workPage: DocumentPage?

    /// The search of the title bar is open: its button is lit.
    @Published var searching = false

    /// The one keys line at the bottom of the window (D-557, D-589).
    @Published var keys: [KeyAction] = []

    /// The pairs of the page in place of a terminal; their keys work while it is shown (D-609).
    @Published var mainActions: [KeyAction] = []

    /// The session whose row asks «close?» now, and the hold that closes it (D-557, D-589).
    @Published var closing: String?
    @Published var closeHold = HoldModel()

    /// The hold of the question before every session stops (D-561).
    @Published var stopHold = HoldModel()

    /// The session whose name is being changed in the list, and what is typed so far.
    @Published var renaming: String?
    var newName = ""

    /// The names that break as the limit of the environment runs out (D-614).
    let glitches = LimitGlitches()

    /// A row being dragged (D-400): the list keeps its order until the copy has landed.
    var dragging: String?
    /// Where each row stands in the list, for a self test that drags one.
    var rowFramesForCheck: [String: CGRect] = [:]

    /// Where the list starts in the column, under the chips of the branches.
    var listTopForCheck: CGFloat = 0
    @Published var settingsOpen = false
    /// The settings on the screen now: the keys line says «Saved» for them.
    @Published var openedSettings: SettingsState?
    /// The Office in the main zone (D-595); nil while the agents are shown.
    @Published var scene: OfficeScene?

    /// The lens of the Office whose chip is lit, the Plan or the dashboard; a deck and the search light
    /// none.
    @Published var lens: OfficePage?
    /// A quiet dot on the gear while a newer version is out (D-391).
    @Published var updateDot = false
    @Published var stage = StageMessage.none

    /// The width of the window in points before the zoom: the head of an empty screen follows it.
    @Published var windowWidth: CGFloat = 1000

    /// The release or lone card the chosen session works on, at the right of the terminal's top
    /// line (D-497), with the icon of its deck.
    @Published var officeLine: (line: SessionLine, deck: OfficeDeck?)?

    /// Why the program of the chosen session did not start (D-421, D-665).
    @Published var problemStrip: StartWords?

    /// The question of the guard the chosen session waits on (D-594).
    @Published var guardStrip: GuardStrip?

    /// The review of the hooks of Aiko in the agent of the chosen session (D-649).
    @Published var hooksStrip: HooksStrip?

    /// The agents of the environment for the plus of a folder: its own first (D-648).
    @Published var agentChoices: [AgentDescription] = [AgentCatalog.claude]

    /// For a picture: the plus of every folder stands open, as under the mouse.
    var plusOpenForCheck = false

    /// The program of the chosen session in a sentence: «Claude Code», «Codex».
    @Published var program = AgentCatalog.claude.program

    /// Enter or the pair of a session whose program ended (MainKeys.resume).
    var onResume: (() -> Void)?

    var onEnvironment: ((String) -> Void)?
    var onChoose: ((String) -> Void)?
    /// A session moved in its folder, before the one named, or to the end of it (D-400).
    var onMove: ((String, String?) -> Void)?
    /// A drag ended where it began: the list follows the sessions again.
    var onDragEnded: (() -> Void)?
    /// The agent is the id the person picked at the plus; nil for a command line.
    var onNew: ((String, SessionKind, String?) -> Void)?
    /// A double click on a name asks to change it; then the new name, or nil for the old one.
    var onAskRename: ((String) -> Void)?
    var onRenamed: ((String, String?) -> Void)?

    /// Opens the folder in Finder; false when the folder is gone from the disk.
    var onOpenFolder: ((String) -> Bool)?
    var onSearch: (() -> Void)?
    var onSettings: (() -> Void)?
    /// A chip of the column: a branch of the window, or a lens of the Office (D-595).
    var onBranch: ((WindowBranch) -> Void)?
    var onLens: ((OfficePage) -> Void)?

    /// The name of the release or card at the terminal opens its window; the cross unlinks.
    var onOfficeLineOpen: (() -> Void)?
    var onOfficeLineUnlink: (() -> Void)?
}

extension TerminalState {
    /// The words after «Aiko» in the title bar.
    var `where`: String { BranchChips.where(scene == nil ? .agents : .office, folded: columnFolded, scene == nil ? environment : "") }

    /// All agents of both environments, for the face of the Agents chip and its mark.
    var agents: SessionCounts {
        SessionCounts(
            working: tabs.map(\.sessions.working).reduce(0, +), waiting: tabs.map(\.sessions.waiting).reduce(0, +),
            done: tabs.map(\.sessions.done).reduce(0, +), stopped: tabs.map(\.sessions.stopped).reduce(0, +), firstWaiting: nil)
    }
}

/// An environment on its chip: the limit closer to its end, of the agent closer to its end, and what its
/// agents do. open is the limit the window speaks for (LimitBadge.open): of the agent of the open talk,
/// of Claude with no talk open; the frame and the names of the folders follow it. room is how full the
/// freest agent of the environment is, for the face.
struct TabItem: Equatable {
    let name: String
    let selected: Bool
    let limit: LimitBadge?
    let open: LimitBadge?
    let room: Int?
    let sessions: SessionCounts

    var tone: LimitTone { open?.tone ?? .unknown }
}
