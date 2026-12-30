import AikoKit
import AppKit
import Combine
import SwiftTerm
import SwiftUI

/// The terminal behind its window (D-349, D-425): the sessions of terminal.json, a real terminal for
/// each session that was opened, and what is chosen. The twin of TerminalHost.cs.
///
/// The terminals live while Aiko runs: closing the window only hides it, so the agents work on and
/// their screens stay as they were. While the window is open Aiko has an icon in the Dock, as the
/// terminal window has a button on the taskbar of Windows; closed, Aiko goes back to the menu bar.
@MainActor
final class TerminalHost: NSObject, NSWindowDelegate, LocalProcessTerminalViewDelegate {
    let state = TerminalState()
    var window: NSWindow?
    let stage = NSView()
    var sessions: TerminalSessions
    var model: TerminalWindowModel
    var terminals: [String: LocalProcessTerminalView] = [:]

    /// When a program ended, for its row and for the count of stopped sessions.
    var exitedAt: [String: Int64] = [:]

    // What each session does (TerminalHost+Pulse.swift): the title of Claude Code, its last hook
    // event, when the person last looked at it and last typed into it.
    let events = TerminalEvents()

    /// The questions of the guard before a command that cannot be undone (D-594), whether the one
    /// on screen holds the keys, and the strip that shows it (TerminalHost+Guard.swift).
    let guardAsks = GuardAsks()
    var guardHolds = false
    var guardView: NSView?
    var guardTop: NSLayoutConstraint?
    var guardRoom: NSLayoutConstraint?
    var guardHeight: CGFloat = 0

    /// The review of the hooks in an agent (TerminalHost+Hooks.swift): where it stands in each running
    /// session, what it is about, the question on its way, and whether the strip holds the keys.
    var hooksAsk: [String: HooksAsk] = [:]
    var hooksAbout: [String: HooksAbout] = [:]
    var hooksChecks: [String: Task<Void, Never>] = [:]
    var hooksHold = false
    var titles: [String: ClaudeTitle] = [:]
    var lastEvents: [String: TerminalEvent] = [:]

    /// The files each session works with, for the hint of voice input.
    var files = SessionFiles()
    var seenAt: [String: Int64] = [:]
    var answeredAt: [String: Int64] = [:]
    var activities: [String: TerminalActivity] = [:]
    var sessionCounts = SessionCounts.none

    /// The counts changed: the menu bar icon and the Dock icon show them.
    var onSessionsChanged: ((SessionCounts) -> Void)?

    /// An agent came into use or out of it: its first session started, or its last one ended. The menu bar
    /// and the buttons then show other limits (D-675).
    var onAgentsInUseChanged: (() -> Void)?

    /// The agents in use at the last drawing, each as its environment and its id.
    var agentsInUse: Set<[String]> = []

    /// A session started to wait and the sound is due (D-375): the shell plays it.
    var onSound: ((StateSign) -> Void)?

    /// Why a session has no terminal, until it is started again (D-421).
    var problems: [String: StartProblem] = [:]

    /// A step that stops sessions waits for the person's answer (D-351): why, and what to do
    /// with the answer.
    var stopping: (reason: StopReason, answer: (Bool) -> Void)?

    /// The page of the settings that was open when the question came. A no opens it again.
    var settingsBeforeAsking: SettingsPage?

    /// Aiko is on its way out: the programs end because Aiko ends them, and the sessions stay as
    /// they are for the next start.
    var quitting = false

    /// Set by a self test: nothing is written to terminal.json.
    var changingNothing: Bool

    /// The limits of an environment, as the menu bar icon has them: the percentage of its tab.
    let limitsOf: (String) -> LimitSnapshot?
    let agentLimits: AgentLimitsWatch

    /// The width of the menu of the settings, and of the column before any drag.
    static let listWidth: CGFloat = 252

    /// The widths of the side panels go to terminal.json as the line is let go (D-560).
    private(set) lazy var panes = PaneMemory(
        load: { [weak self] pane in self?.sessions.paneWidth(pane) },
        save: { [weak self] pane, width in
            guard let self else { return }
            self.sessions = self.sessions.withPane(pane, width)
            self.save()
        })

    /// The left column, and Cmd+B opened it in a narrow window, where it is folded by itself.
    var columnPane: SidePane?
    var narrow = false
    var narrowShown = false
    var holderWatch: NSObjectProtocol?

    /// The buttons are being placed: the frame change this makes is not an answer to wait for.
    var placingButtons = false
    var keyWatch: Any?

    /// A zoom a self test puts on the window without writing the setting.
    var zoomForCheck: CGFloat?

    /// The loader over a terminal that has drawn nothing yet (D-368), and the terminal it is over.
    var loader: NSView?
    weak var loaderFor: NSView?

    /// The views that follow the zoom of the window, and the height of the bar, which grows with it.
    var zoomFollowers: [(CGFloat) -> Bool] = []

    /// For --try-terminal: whether each zoomed view that is still there sees its room.
    var zoomChecks: [() -> Bool?] = []
    var barRoom: NSLayoutConstraint?
    var bar: NSView?

    /// The column of sessions, for a self test that drags a row in it.
    var listView: NSView?

    /// The settings while they are open, and their panel over the list and the terminal (D-374).
    var settings: SettingsState?
    var settingsCover: NSView?
    /// Follows the field that has the keyboard while the settings are open.
    var fieldWatch: NSKeyValueObservation?
    /// The environments the sessions and the window go by: a change is followed from them.
    private var followed: EnvironmentSettings

    /// The Office while it is open, its scene over the main zone, the watch of the back button of a
    /// mouse (D-468), and the place it was left at.
    var office: OfficeScene?
    var officeCover: NSView?
    var officeMouseWatch: Any?
    var officeLeft: OfficePlace?

    /// The window was shown once: only the first time it may open on the Plan (D-549).
    var shownOnce = false

    /// The Office folders a self test shows instead of the ones of the environments, in their order.
    var officeFoldersForCheck: [String] = []

    /// What made-up sessions do, by their ids, for a picture where no program runs.
    var liveForCheck: [String: LiveTerminal] = [:]

    /// The Office of the chosen environment, watched while the window is open for the release line at
    /// the terminal (D-497).
    var officeWatch: OfficeStore?
    var officeWatchChange: AnyCancellable?

    /// The card or release at the right of the terminal (D-590): its host, the session it belongs to,
    /// its view and panel, and the watch of the mouse that gives it the keys.
    var work: SessionWork?
    var workSession: String?
    var workView: NSView?
    var workPane: SidePane?
    var workMouseWatch: Any?

    /// The first message of a new session for Claude Code, until its terminal starts (D-484, D-497).
    var firstPrompts: [String: String] = [:]

    /// New sessions that start in the plan mode, until their terminals start (D-564).
    var planning: Set<String> = []

    /// The palette over the window while it is open.
    var paletteCover: NSView?

    /// The conversations Claude Code keeps outside Aiko, for the search (D-353).
    let shelf = ConversationShelf()
    var conversations: [Conversation] = []

    /// The messages in place of the terminal. Hidden while the terminal shows, so it takes no click.
    var stageCover: NSView?

    /// The editor under the terminal (D-354), and the keys line along the bottom of the window.
    let editor = EditorView()
    var keysHost: NSView?
    var keysRoom: NSLayoutConstraint?
    var editorCollapsed: NSLayoutConstraint?

    /// The room between the frame of the terminal and the frame of the editor; none while the
    /// editor is away, as a collapsed frame on Windows takes its margin with it.
    var editorGap: NSLayoutConstraint?

    /// Where a terminal stands: inside the thin frame that names the session and its state (D-452).
    let terminalRoom = NSLayoutGuide()

    /// The bar in place of the editor when Claude Code ended by itself (D-351).
    var stoppedView: NSView?
    var stoppedRoom: NSLayoutConstraint?
    var stoppedHeight: CGFloat = 0
    var stopped = false

    /// Whether the open session has room for the editor: a terminal whose program runs.
    var editorRoom = false

    /// The blocks of each command line with the marks of its shell (D-412).
    var shells: [String: ShellPane] = [:]

    /// Voice input of the editor (D-313, D-354), made with the window.
    var voice: VoiceDictation?

    init(limitsOf: @escaping (String) -> LimitSnapshot?, agentLimits: AgentLimitsWatch, keepsNothing: Bool) {
        self.limitsOf = limitsOf
        self.agentLimits = agentLimits
        changingNothing = keepsNothing
        followed = Store.environments()
        sessions = keepsNothing ? .empty : Store.terminal()
        model = TerminalWindowModel.opened(sessions, followed.environments.map(\.name))
        super.init()
        state.onEnvironment = { [weak self] name in self?.toEnvironment(name) }
        state.onChoose = { [weak self] id in self?.choose(id) }
        state.onMove = { [weak self] id, before in self?.move(id, before: before) }
        state.onDragEnded = { [weak self] in self?.draw() }
        state.onNew = { [weak self] folder, kind, agent in self?.start(in: folder, kind: kind, agent: agent) }
        state.onSearch = { [weak self] in self?.openSearch() }
        state.onSettings = { [weak self] in self?.toggleSettings() }
        state.onLens = { [weak self] page in self?.openOffice(at: OfficePlace(page)) }
        wireColumn()
        wireSessionActions()
        wirePulse()
        wireGuard()
        agentLimits.runsHere = { [weak self] environment, agent in self?.agentsInUseNow().contains([environment, agent]) ?? false }
        for environment in followed.environments {
            agentLimits.read(environment)
        }
    }

    var isShown: Bool { window?.isVisible == true }

    /// The window was shown or closed.
    var onShownChanged: ((Bool) -> Void)?

    /// "Quit Aiko" on the general page: the shell quits.
    var onQuitAsked: (() -> Void)?

    /// A setting was saved: the shell follows it while the settings are still open.
    var onSettingsChanged: (() -> Void)?

    /// New numbers arrived: the tabs show them.
    func limitsChanged() {
        endsOnTheLimit()
        state.tabs = tabs()
        if window?.isVisible == true {
            showOfficeLine()
            office?.windowChanged()
        }
    }

    /// A newer version is out, or stopped being out: the dot on the gear follows (D-391).
    func showUpdate(_ newer: Bool) {
        state.updateDot = newer
    }

    /// Opens the window, or brings it forward.
    func show() {
        let window = self.window ?? makeWindow()
        self.window = window
        NSApp.setActivationPolicy(.regular)
        openOnOfficeOnce()
        draw()
        window.makeKeyAndOrderFront(nil)
        // An Office left open when the window closed watches its folder again and reads what
        // agents changed meanwhile.
        office?.resume()
        showOfficeLine()
        placeWindowButtons(window)
        NSApp.activate(ignoringOtherApps: true)
        onShownChanged?(true)
        state.glitches.inView = true
    }

    /// The window goes; the programs in it go on.
    func windowShouldClose(_ sender: NSWindow) -> Bool {
        rememberPlace()
        voice?.close()
        // The Office stays open for the next show, but it stops watching its folder: a closed
        // window has nothing to draw (Aiko is not seen by the system when nothing changes).
        office?.pause()
        sender.orderOut(nil)
        stopOfficeLine()
        NSApp.setActivationPolicy(.accessory)
        onShownChanged?(false)
        state.glitches.inView = false
        return false
    }

    // ---- what the person does ----

    /// A pill shows the sessions of its environment, from the Office too (D-514).
    func toEnvironment(_ name: String) {
        closeOffice()
        model = model.toEnvironment(name, sessions)
        draw()
    }

    /// A session moved in its folder (D-400); the order is kept in terminal.json.
    func move(_ id: String, before: String?) {
        sessions = sessions.moved(id, before: before)
        save()
        draw()
    }

    func choose(_ id: String) {
        model = model.toSession(id, sessions)
        draw()
    }

    /// A new session in a folder, in the environment of the window. The first message, when there
    /// is one, goes to the agent as its prompt. agent is the one picked at the plus; nil is the agent
    /// of the environment (D-648). Gives the id of the session.
    @discardableResult
    func start(
        in folder: String, kind: SessionKind, prompt: String = "", planning: Bool = false, agent: String? = nil
    ) -> String {
        let environment = Store.environments().environments.first { $0.name == model.environment }
        let id = UUID().uuidString.lowercased()
        let name = SessionName.defaultName(folder, taken: sessions.namesIn(model.environment, folder))
        sessions = sessions.add(
            id: id, environment: model.environment, folder: folder, name: name, now: Self.now(), kind: kind,
            agent: agent ?? environment?.defaultAgent ?? AgentCatalog.claudeId)
        if !prompt.isEmpty {
            firstPrompts[id] = prompt
        }
        if planning {
            self.planning.insert(id)
        }
        save()
        model = model.toSession(id, sessions)
        draw()
        return id
    }

    /// A folder from the dialog of the system, starting at the folder of the open session.
    func chooseFolder() -> String? {
        let panel = NSOpenPanel()
        panel.message = Strings.terminalChooseFolder
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        panel.allowsMultipleSelection = false
        panel.directoryURL = URL(fileURLWithPath: model.session(sessions)?.folder ?? Store.home)
        guard panel.runModal() == .OK, let url = panel.url else { return nil }
        return url.path
    }

    /// The list from the core, and the terminal of the chosen session on the stage.
    func draw() {
        let all = Store.environments().environments
        let environments = all.map(\.name)
        let shownEnvironment = all.first { $0.name == model.environment }
        let officeFolder = officeFolder(of: model.environment)
        state.persona = all.contains(where: \.persona)
        state.environments = environments
        state.environment = model.environment
        state.chosen = model.sessionId
        state.agentChoices = Self.agents(of: shownEnvironment)
        state.program = model.session(sessions).map { Self.agentOf($0).program } ?? AgentCatalog.claude.program
        keepShown()

        // A question or a message takes the place of the terminals rather than covering them. The
        // terminal is started first, so a session that cannot start says why at once.
        var shown: LocalProcessTerminalView?
        if stageMessage() == .none, let session = model.session(sessions) {
            shown = terminal(for: session)
        }
        state.stage = stageMessage()

        // The rows after the terminal is started: a session that starts now is running in its row.
        state.tabs = tabs()
        // A row being dragged keeps the list as it is until the copy has landed (D-400).
        if state.dragging == nil {
            state.groups = SessionRows.of(
                sessions, model.environment, live: { [weak self] id in self?.live(id) }, pinned: officeFolder,
                bound: shownEnvironment?.projectFolders ?? [])
        }
        stageCover?.isHidden = state.stage == .none
        for view in terminals.values where view !== shown {
            view.isHidden = true
        }
        // The question of closing belongs to the chosen session: another choice takes it back.
        if let closing = state.closing, closing != model.sessionId || state.stage != .none {
            dropQuestion()
        }
        showProblem(for: model.session(sessions))
        showHooks(for: shown == nil ? nil : model.session(sessions))
        showGuard(for: shown == nil ? nil : model.session(sessions))
        showEditor(for: model.session(sessions), terminal: shown)
        markSeen()
        notice()
        showKeys()
        state.glitches.set(state.limitStep)
        // The line follows the chosen session and environment, as the view of Windows does in Draw.
        if window?.isVisible == true {
            showOfficeLine()
            office?.windowChanged()
        }

        guard let terminal = shown else {
            showShell(for: nil, terminal: nil)
            showLoader(over: nil)
            return
        }
        if terminal.superview !== stage {
            terminal.translatesAutoresizingMaskIntoConstraints = false
            stage.addSubview(terminal, positioned: .below, relativeTo: editor)
            NSLayoutConstraint.activate([
                terminal.leadingAnchor.constraint(equalTo: terminalRoom.leadingAnchor),
                terminal.trailingAnchor.constraint(equalTo: terminalRoom.trailingAnchor),
                terminal.topAnchor.constraint(equalTo: terminalRoom.topAnchor),
                terminal.bottomAnchor.constraint(equalTo: terminalRoom.bottomAnchor),
            ])
        }
        terminal.isHidden = false
        // After the terminal is in the stage: the loader and the blocks are tied to its place. The
        // blocks come last, so a command line keeps its terminal out of sight under them.
        showLoader(over: terminal as? AikoTerminalView)
        showShell(for: model.sessionId, terminal: terminal)
        focusOpenTerminal()
    }

    /// The settings changed the environments under the open window: the sessions go with a renamed one,
    /// as they are known by its name, and the window stays on it.
    func followEnvironments() {
        let now = Store.environments()
        let before = followed
        guard now != before else { return }
        followed = now
        sessions = sessions.follow(before, now)
        let names = now.environments.map(\.name)
        if !names.contains(model.environment) {
            let folders = before.environments.first { $0.name == model.environment }?.configDirectories
            let renamed = now.environments.first { $0.configDirectories == folders }
            model = renamed.map { model.renamed($0.name) } ?? TerminalWindowModel.opened(sessions, names)
        }
        save()
    }

    /// What stands in place of the terminal: the question before stopping first, then the empty
    /// environment.
    func stageMessage() -> StageMessage {
        if let stopping {
            return .ask(StopQuestion.of(stopping.reason))
        }
        return model.view(sessions) == .terminal ? .none : .noSessions(environment: model.environment)
    }

    /// Why the chosen session has no terminal (D-421); nil when it runs or something stands in its place.
    var problem: StartProblem? {
        guard state.stage == .none else { return nil }
        return model.session(sessions).flatMap { problems[$0.id] }
    }

    private func showProblem(for session: TerminalSession?) {
        let words = session.flatMap { session in
            problem.map { StartWords.of($0, shell: session.kind == .shell, folder: session.folder, program: Self.agentOf(session).program) }
        }
        if words != state.problemStrip {
            state.problemStrip = words
        }
    }

    /// The tabs: each environment with the limit closer to its end (D-355) and the sessions that want
    /// attention.
    func tabs() -> [TabItem] {
        let now = Date()
        return Store.environments().environments.map { environment in
            let agents = limitsOfAgents(environment)
            let selected = environment.name == model.environment
            let session = selected ? model.session(sessions) : nil
            return TabItem(
                name: environment.name,
                selected: selected,
                limit: LimitBadge.nearest(agents, now),
                open: LimitBadge.open(agents, session?.kind == .agent ? session.map { Self.agentOf($0).id } : nil, now),
                room: LimitBadge.room(agents, now),
                sessions: SessionCounts(
                    working: working(environment.name),
                    waiting: SessionRows.waiting(sessions, environment.name) { [weak self] id in self?.live(id) },
                    done: SessionRows.done(sessions, environment.name) { [weak self] id in self?.live(id) },
                    stopped: SessionRows.stopped(sessions, environment.name) { [weak self] id in self?.live(id) },
                    firstWaiting: nil))
        }
    }

    /// What is known of the limits of every agent of an environment, the agent of the environment first.
    func limitsOfAgents(_ environment: AikoEnvironment) -> [AgentLimit] {
        agentLimits.all(environment, limitsOf(environment.name))
    }

    /// A session of an agent beside Claude Code did something: its file may hold a new limit.
    func readLimits(of id: String) {
        guard let session = sessions.find(id), session.kind == .agent, session.agent != AgentCatalog.claudeId,
              let environment = Store.environments().environments.first(where: { $0.name == session.environment })
        else { return }
        agentLimits.read(environment)
    }

    private func working(_ environment: String) -> Int {
        sessions.sessions.filter { !$0.closed && $0.environment == environment && live($0.id)?.activity == .working }.count
    }

    // ---- the terminals ----

    /// The terminal of a session, started the first time it is shown. Nil when the program cannot
    /// start: no Claude Code, or the folder is gone.
    func terminal(for session: TerminalSession) -> LocalProcessTerminalView? {
        if let running = terminals[session.id] {
            return running
        }
        guard problems[session.id] == nil else { return nil }

        guard FileManager.default.fileExists(atPath: session.folder) else {
            problems[session.id] = .folderGone
            return nil
        }
        guard let environment = Store.environments().environments.first(where: { $0.name == session.environment })
        else { return nil }

        let config = environment.configDirectories.first ?? ClaudeConfigFolder.resolve(.macOS, nil, Store.home)
        let executable: String
        let arguments: [String]
        let plan: AgentLaunchPlan
        var shell: ShellLaunch?
        var review: HooksAbout?
        switch session.kind {
        case .shell:
            let launch = ShellLaunch.find()
            shell = launch
            executable = launch.executable
            arguments = launch.arguments
            plan = .forShell(.macOS, configDirectory: config, userProfile: Store.home,
                             inheritedVariables: ProcessEnvironment.inheritedNames)
        case .agent:
            // Claude Code keeps its account in the folder of the environment; the others in their own.
            let agent = Self.agentOf(session)
            let home = agent.account == nil ? config : environment.agentFolders[agent.id]
            let program = agent.account == nil ? ClaudeLauncher.findClaude() : AgentSignIn.find(agent)
            guard let home, let program else {
                problems[session.id] = .noClaude
                return nil
            }
            executable = program
            // After /clear the session goes on in a new conversation. One that was never saved is
            // not there to come back to, so the session keeps the one it has.
            var conversation = TerminalEvents.lastConversation(session.id)
            if conversation.isEmpty { conversation = session.conversation }
            if !conversation.isEmpty, !Self.conversationOnDisk(agent, home, conversation) {
                conversation = ""
            }
            let request = LaunchRequest(
                configDirectory: home, userProfile: Store.home, environmentName: session.environment,
                sessionId: session.id, started: session.started, hooksFile: TerminalEvents.hooksFile(),
                onDisk: Self.conversationOnDisk(agent, home, agent.conversationOf(session.id, conversation)),
                conversationId: conversation, picturesFolder: Store.folders.picturesFolder(session.id),
                firstPrompt: firstPrompts.removeValue(forKey: session.id) ?? "",
                planning: planning.remove(session.id) != nil,
                bridgePath: BridgePath.current() ?? "", account: config, office: environment.officeFolder != nil,
                persona: environment.persona)
            plan = .forRequest(.macOS, agent, request, inheritedVariables: ProcessEnvironment.inheritedNames)
            arguments = plan.arguments
            review = HooksAbout(
                agent: agent, account: home, folder: session.folder,
                arguments: AgentLaunchPlan.hooksArguments(.macOS, agent, request))
        }

        let view = AikoTerminalView(frame: stage.bounds)
        view.processDelegate = self
        if session.kind == .agent, Store.environments().environments.first(where: { $0.name == session.environment })?.persona == true {
            view.tint = Self.voiceTint()
        }
        wire(view, session.id)
        if let shell {
            wireShell(view, session, shell)
        }
        view.nativeBackgroundColor = Theme.nsBackground
        view.nativeForegroundColor = Theme.nsInk
        view.selectedTextBackgroundColor = Theme.nsBarTrack
        view.installColors(Theme.terminalAnsi.map {
            SwiftTerm.Color(red8: UInt16($0.red), green8: UInt16($0.green), blue8: UInt16($0.blue))
        })
        view.font = Self.terminalFont()
        view.startProcess(
            executable: executable,
            args: arguments,
            environment: ProcessEnvironment.with(plan.variables + (shell?.variables ?? [])),
            execName: nil,
            currentDirectory: session.folder)
        terminals[session.id] = view
        if let review {
            askHooks(session.id, review)
        }
        let resumed = session.started && (arguments.contains("--resume") || arguments.contains("resume"))
        sessions = sessions.markStarted(session.id).used(session.id, now: Self.now())
        save()
        TerminalLog.started(
            environment: session.environment, agent: Self.agentIn(session),
            resumed: resumed)
        return view
    }

    private static func voiceTint() -> VoiceTint? {
        guard let voice = NSColor(Theme.voiceInk).usingColorSpace(.sRGB) else { return nil }
        func byte(_ part: CGFloat) -> UInt8 { UInt8((min(max(part, 0), 1) * 255).rounded()) }
        return VoiceTint(red: byte(voice.redComponent), green: byte(voice.greenComponent), blue: byte(voice.blueComponent))
    }

    /// The size of the terminal is the size of the screen the blocks are cut from.
    nonisolated func sizeChanged(source: LocalProcessTerminalView, newCols: Int, newRows: Int) {
        Task { @MainActor [weak self] in
            guard let self, let id = self.terminals.first(where: { $0.value === source })?.key else { return }
            self.shells[id]?.screen.resize(columns: newCols, rows: newRows)
            self.shells[id]?.blocks.refresh()
        }
    }

    nonisolated func setTerminalTitle(source: LocalProcessTerminalView, title: String) {
        Task { @MainActor [weak self] in
            guard let self, let id = self.terminals.first(where: { $0.value === source })?.key else { return }
            self.titleCame(id, title)
        }
    }

    nonisolated func hostCurrentDirectoryUpdate(source: TerminalView, directory: String?) {}

    /// Claude Code ended by itself: its row says so, and Enter brings it back (D-351). A shell that
    /// ended leaves the list.
    nonisolated func processTerminated(source: TerminalView, exitCode: Int32?) {
        Task { @MainActor [weak self] in
            // On the way out every program ends because Aiko ends it: the list stays as it is.
            guard let self, !self.quitting, let id = self.terminals.first(where: { $0.value === source })?.key,
                  let session = self.sessions.find(id) else { return }
            TerminalLog.exited(
                environment: session.environment, agent: Self.agentIn(session), exitCode: exitCode.map(Int.init))
            if session.kind == .shell {
                self.closeSession(id)
                return
            }
            self.exitedAt[id] = Self.nowMs
            self.draw()
        }
    }

    /// A stopped Claude Code starts again in the same place, with --resume.
    func resume() {
        guard let session = model.session(sessions), exitedAt.removeValue(forKey: session.id) != nil else { return }
        if let old = terminals.removeValue(forKey: session.id) {
            old.removeFromSuperview()
        }
        draw()
    }

    // ---- doors for --try-terminal ----

    /// A session for a self test, never written to terminal.json; its id.
    @discardableResult
    func startForCheck(in folder: String, kind: SessionKind = .shell) -> String? {
        changingNothing = true
        start(in: folder, kind: kind)
        return model.sessionId
    }

    /// The text of the open terminal, row by row.
    var screenForCheck: String {
        guard let terminal = openTerminal() else { return "" }
        // An empty cell is a zero, not a space.
        return String(decoding: terminal.getTerminal().getBufferAsData(), as: UTF8.self)
            .replacingOccurrences(of: "\u{0}", with: " ")
    }

    func closeForCheck() {
        if let window { _ = windowShouldClose(window) }
    }

    var terminalCountForCheck: Int { terminals.count }

    var settingsOpenForCheck: Bool { settings != nil }

    /// The width of the window in points, before the zoom is taken out.
    var windowWidthForCheck: CGFloat { window?.frame.width ?? 0 }

    /// The window at this width, as a drag of its edge would leave it.
    func resizeForCheck(width: CGFloat) {
        guard let window else { return }
        var frame = window.frame
        frame.size.width = width
        window.setFrame(frame, display: true)
        followWidth()
    }

    var listWidthForCheck: CGFloat { columnPane?.room.constant ?? -1 }

    /// The page of the open settings, or nil when they are closed.
    var settingsPageForCheck: SettingsPage? { settings?.page }

    /// The environment of a session, for a question about it.
    func environmentForCheck(_ id: String) -> String? { sessions.find(id)?.environment }

    /// Whether the session is in the list and closed.
    func closedForCheck(_ id: String) -> Bool { sessions.find(id)?.closed == true }

    /// Whether the loader stands over the terminal now.
    var loaderShownForCheck: Bool { loader?.superview != nil }

    /// Puts the window where a saved place says and tells where it stands, from the top left.
    func placeForCheck(_ saved: WindowPlace?) -> ScreenArea? {
        guard let window else { return nil }
        place(window, saved)
        return Screens.area(window.frame)
    }

    var settingsPanelForCheck: String {
        guard let panel = settingsCover else { return "none" }
        return "frame \(Int(panel.frame.width))x\(Int(panel.frame.height)), "
            + "bounds \(Int(panel.bounds.width))x\(Int(panel.bounds.height)), fitting \(Int(panel.fittingSize.height))"
    }

    /// Where the bar and the window buttons stand, in points from the top of the window.
    var barForCheck: String {
        guard let window, let bar, let close = window.standardWindowButton(.closeButton),
              let content = window.contentView else { return "no window" }
        let barFrame = bar.convert(bar.bounds, to: nil)
        let button = close.convert(close.bounds, to: nil)
        let top = content.frame.height
        let rooms = zoomChecks.compactMap { $0() }
        return "zoom \(Int((zoom * 100).rounded())) %, views seeing their room \(rooms.filter { $0 }.count) of \(rooms.count), bar \(Int(top - barFrame.maxY))..\(Int(top - barFrame.minY)), "
            + "close button middle \(Int(top - button.midY)), list \(Int(columnPane?.room.constant ?? -1))"
    }

    /// Each row of the list with its state, and what stands in place of the terminal.
    var rowsForCheck: String {
        let rows = state.groups.flatMap(\.rows).map { "\($0.state)" }.joined(separator: " ")
        return "rows [\(rows)], stage \(state.stage)"
    }

    var runningForCheck: Bool { terminals.values.contains { $0.process.running } }

    /// The session leader of the program of a session, and a line typed into it, for --try-terminal.
    func leaderForCheck(_ id: String) -> pid_t { terminals[id]?.process.shellPid ?? 0 }

    func typeForCheck(_ id: String, _ line: String) {
        terminals[id]?.send(txt: line)
    }

    /// What the window asks about now, when the question is on the stage.
    var askingForCheck: StopReason? { state.stage == stageMessage() ? stopping?.reason : nil }

    // ---- small parts ----

    /// The environment and the session on screen are the ones to come back to: back in this environment,
    /// and when Aiko starts again. Written only when they change.
    private func keepShown() {
        let shown = sessions.showing(model.environment, model.session(sessions)?.id)
        if shown != sessions {
            sessions = shown
            save()
        }
    }

    func save() {
        if !changingNothing {
            Store.saveTerminal(sessions)
        }
    }

    /// The agents of an environment for the plus: its own first.
    static func agents(of environment: AikoEnvironment?) -> [AgentDescription] {
        guard let environment else { return [AgentCatalog.claude] }
        let all = environment.agents.compactMap(AgentCatalog.find)
        return all.filter { $0.id == environment.defaultAgent } + all.filter { $0.id != environment.defaultAgent }
    }

    /// Whether the agent saved the conversation (ConversationSaved). It writes the file only after the
    /// first message, so a session closed before one has nothing to resume. Only names are looked at.
    static func conversationOnDisk(_ agent: AgentDescription, _ config: String, _ id: String) -> Bool {
        ConversationSaved.onDisk(agent.saved, config, id) { path in
            var isFolder: ObjCBool = false
            guard FileManager.default.fileExists(atPath: path, isDirectory: &isFolder), isFolder.boolValue else { return nil }
            guard let names = try? FileManager.default.contentsOfDirectory(atPath: path) else { return .unreadable }
            return FolderLook(names)
        }
    }

    /// Seconds, as terminal.json keeps them on both systems: the day of the second line and the
    /// start of a session for --resume read them so.
    static func now() -> Int64 {
        Int64(Date().timeIntervalSince1970)
    }

    /// The room of every screen without the menu bar and the Dock, counted from the top left as the
    /// core counts it (Screens).
    static func screens() -> [ScreenArea] {
        NSScreen.screens.map { Screens.area($0.visibleFrame) }
    }

    /// The window remembers where it stood, as on Windows: closed or with Aiko quitting, it opens
    /// there again, on any screen that still has it.
    func rememberPlace() {
        guard let window, window.isVisible else { return }
        let area = Screens.area(window.frame)
        sessions = sessions.placed(WindowPlace(
            left: area.left, top: area.top, width: area.width, height: area.height, maximized: window.isZoomed))
        save()
    }
}
