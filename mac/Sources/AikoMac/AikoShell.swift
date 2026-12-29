import AikoKit
import AppKit

/// The one owner of everything Aiko shows on macOS: the icon in the menu bar or the island at the
/// edge of the screen, and the terminal window with the settings in it. All of them show the same
/// numbers and the user swaps between the two places at will, so one class decides who is told
/// what and when.
///
/// The parts do the work: MenuBarIcon and MenuBarMenu, IslandHost, TerminalHost, ShellNumbers for what
/// the numbers are, StartupChores for what is put right at every start. This class only connects
/// them. The twin of AikoShell.cs on Windows.
@MainActor
final class AikoShell {
    /// The face on the island is drawn at the size of a ring.
    private static let islandFaceSize = IslandLayout.ringSize

    private let numbers = ShellNumbers()
    private let icon = MenuBarIcon()
    private let menu = MenuBarMenu()
    private let island = IslandHost()
    private let dock = DockIcon()

    private var watch: SnapshotWatch?

    /// The limits of Codex and the like, for the tray as well as for the window (AIKO-716).
    private let agentLimits = AgentLimitsWatch()
    private var updates: UpdateWatch?

    /// The terminal window with the sessions (D-425), made on the first click and kept while Aiko runs.
    lazy var terminal: TerminalHost = {
        let host = TerminalHost(
            limitsOf: { [weak self] name in self?.numbers.snapshot(for: name) }, agentLimits: agentLimits)
        host.onQuitAsked = { NSApp.terminate(nil) }
        host.onSettingsChanged = { [weak self] in self?.onRefresh() }
        host.onShownChanged = { [weak self] shown in
            self?.windowOpen = shown
            // The window has the Dock icon, shown or minimized: the island steps aside until the
            // window is closed (D-409, D-410).
            self?.island.followTerminal(shown)
            self?.applyPlace()
            self?.followDock(shown)
        }
        host.showUpdate(self.updates?.newerVersion != nil)
        self.terminalMade = true
        host.onSound = { [weak self] sign in self?.play(sign) }
        host.onSessionsChanged = { [weak self] counts in self?.showSessions(counts) }
        return host
    }()

    /// While the window is open it has the Dock icon, and the menu bar icon steps aside (D-410).
    private var windowOpen = false

    /// The terminal host is made on the first click; until then nothing of it is touched.
    private var terminalMade = false

    /// The face for two seconds after a session event (D-211), and the way to it and back.
    private let faces = FacePlay()
    private var mood: MoodPlay?

    private var selfTesting = false

    /// Set for a self test at the start. It must leave the machine as it found it.
    private var changingNothing = false

    init() {

        icon.faces = faces
        icon.rows = { [weak self] in self?.numbers.iconRows() ?? (nil, nil) }
        icon.tooltip = { [weak self] in
            TrayText.tooltip(
                self?.numbers.cards() ?? [], sessions: self?.sessions ?? .none, newerVersion: self?.updates?.newerVersion)
        }
        dock.faces = faces
        dock.rows = { [weak self] in self?.numbers.iconRows() ?? (nil, nil) }
        icon.onClick = { [weak self] in self?.onIconClicked() }
        icon.onMenu = { [weak self] in self?.onMenuRequested() }

        island.onClick = { [weak self] in self?.openWindow() }
        island.onWaitingClick = { [weak self] id in self?.terminal.openSession(id) }
    }

    /// A self test draws one thing to be looked at and must leave the machine as it found it.
    /// So with changingNothing the start skips what writes: the note that the memory was shown
    /// (and the page opened for it), the plugin sync (which writes settings.json and runs claude)
    /// and the refresh of the commands in PATH.
    func show(changingNothing: Bool = false) {
        let watcher = SnapshotWatch(folder: Store.folders.snapshotsFolder)
        watcher.updated = { [weak self] in self?.onSnapshotsChanged() }
        watch = watcher
        numbers.watch = watcher

        faces.changed = { [weak self] in self?.onFaceStep() }
        let player = MoodPlay()
        player.faceChanged = { [weak self] face in self?.onFace(face) }
        mood = player
        self.changingNothing = changingNothing
        followMoods()

        numbers.noteWhereWeHaveNoAccess()
        applyPlace()

        let environments = Store.environments()
        Log.write("found \(environments.environments.count) environments, "
            + "\(watcher.byFile.count) snapshot files, showing the "
            + (Store.settings().place == .island ? "island" : "menu bar icon"))

        // The answer about the Office of an older file comes before the question is asked.
        if !changingNothing {
            StartupChores.prepareOffices()
        }

        openChecklistIfNothingIsSetUp(
            changingNothing ? environments : Store.environments(), Store.settings(), changingNothing: changingNothing)

        if changingNothing {
            return
        }

        terminal.guardAsks.forgetLeftovers()
        StartupChores.repairOurStatusLines(environments)
        StartupChores.refreshPluginsAndCommands(environments)
        StartupChores.clearStaleActivity()
        // The spend journal reads what Claude Code wrote since the last start, off the main thread
        // (D-556); the spend view reads again when it opens.
        SpendScan.run(Store.environments())

        // Not in a self test: the check sends a request and writes down the reported week.
        let checks = UpdateWatch()
        checks.found = { [weak self] in self?.onNewerVersion() }
        updates = checks
    }

    /// On a fresh machine the checklist opens by itself: there is nothing for the icon to show and
    /// nothing tells the person where to start. Someone who set Aiko up before an item existed is
    /// shown that one item once (D-200).
    private func openChecklistIfNothingIsSetUp(
        _ environments: EnvironmentSettings, _ app: AppSettings, changingNothing: Bool
    ) {
        if !environments.hasEnvironments {
            openSettings(at: .checklist)
        } else if WizardChecklist.opensMeetAikoOnStart(app, environments) {
            openSettings(at: .checklist, item: .meetAiko)
        } else if WizardChecklist.opensPrivacyOnStart(app, environments) {
            openSettings(at: .checklist, item: .privacy)
        } else if !changingNothing, OfficeConsent.opensOnStart(environments), !app.officeAskShown {
            // Once, for someone whose Office came on without being asked and holds nothing yet
            // (D-601). The question stays open until it is answered, so the flag keeps it to one opening.
            openSettings(at: .checklist, item: .office)
            var shown = app
            shown.officeAskShown = true
            Store.saveSettings(shown)
        } else if !changingNothing, WizardChecklist.opensMemoryOnStart(app, environments) {
            // Once, for someone who turned Aiko on before she had a memory. The page says what the
            // memory reads and writes, and it is where she can be turned off. A self test skips
            // it: the page it was asked for is the one to show, and the note is a write.
            openSettings(at: .personality)
            var shown = app
            shown.memoryShown = true
            Store.saveSettings(shown)
        } else if !changingNothing, !showTerminalOnce(), app.openTerminalAtStartup, LoginItem.isEnabled() {
            // macOS cannot tell a start at login from a start by hand, so while Aiko starts at
            // login the switch opens the window at every start; Windows only at the start with it.
            showTerminal()
        }
    }

    /// The open header shows the plan of each environment, read when the window opens, as on
    /// Windows. readAccounts was left without a caller when the card went (D-425), so the header
    /// never had the plan.
    private func showTerminal() {
        numbers.readAccounts()
        terminal.show()
    }

    /// The terminal window opens by itself once, when Aiko is set up (D-350). Says whether it
    /// opened now.
    private func showTerminalOnce() -> Bool {
        var app = Store.settings()
        guard !app.terminalShown, Store.environments().hasEnvironments else { return false }

        app.terminalShown = true
        Store.saveSettings(app)
        showTerminal()
        return true
    }

    /// Quit now, or ask first while programs run in the window: the answer comes to `answer`.
    func mayQuit(_ answer: @escaping (Bool) -> Void) -> NSApplication.TerminateReply {
        guard !selfTesting, terminal.anyRunning else {
            terminal.endForQuit()
            return .terminateNow
        }
        terminal.askToStop(.quit) { [weak self] yes in
            if yes { self?.terminal.endForQuit() }
            answer(yes)
        }
        return .terminateLater
    }

    /// Log out, restart or shut down: the programs end with Aiko, and the sessions stay for the
    /// next start.
    func endForSessionEnd() {
        terminal.endForQuit()
    }

    func stop() {
        terminal.rememberPlace()
        watch?.stop()
        updates?.stop()
        mood?.stop()
        island.close()
        icon.remove()
    }

    // ---- Where Aiko sits: the menu bar icon or the island ----

    /// The icon or the island, whichever the settings say. Called again after a settings change,
    /// so a change takes effect at once. The default on macOS is the menu bar icon (D-250).
    private func applyPlace() {
        let settings = Store.settings()

        if settings.place == .island {
            icon.remove()
            island.show(numbers.cards(), at: settings.island, newerVersion: updates?.newerVersion)
        } else {
            island.close()
            if windowOpen {
                icon.remove()
            } else {
                icon.add()
            }
        }
    }

    /// The window is open and has the Dock icon, or it closed and the icon is the file again.
    private func followDock(_ shown: Bool) {
        if shown {
            dock.show()
        } else {
            dock.hide()
        }
    }

    /// New numbers or another environment in the ring: the menu bar icon and the Dock icon take them.
    private func updateIcons() {
        icon.update()
        dock.update()
    }

    /// How many sessions wait, ended a turn, stopped and work (D-364, D-409): the menu bar icon, the
    /// Dock icon and the island show them, as a number and in words.
    private(set) var sessions = SessionCounts.none

    private func showSessions(_ counts: SessionCounts) {
        sessions = counts
        icon.badge = counts.badge
        icon.updateTooltip()
        dock.badge = counts.badge
        island.showSessions(counts)
    }

    /// The menu of the Dock icon: who waits for the person, in words. A screen reader cannot read the
    /// number on the picture.
    func dockMenu() -> NSMenu? {
        let words = TrayText.waitingWords(sessions)
        guard !words.isEmpty else { return nil }
        let menu = NSMenu()
        menu.autoenablesItems = false
        let line = NSMenuItem(title: words, action: nil, keyEquivalent: "")
        line.isEnabled = false
        menu.addItem(line)
        return menu
    }

    /// Times a sound of a session was due, for --try-pulse.
    private(set) var waitingSounds = 0

    /// The sound of the colour of a sign (D-375, D-584): asks, free, stopped. A check changes nothing
    /// for the person, so it plays none.
    private func play(_ sign: StateSign) {
        guard let file = Notices.fileOf(StateSigns.tone(sign)) else { return }
        waitingSounds += 1
        if !selfTesting, let folder = Bundle.main.resourcePath {
            NSSound(contentsOfFile: (folder as NSString).appendingPathComponent(file), byReference: true)?.play()
        }
    }

    // ---- Doors for the self tests: they drive the shell through these and nothing else ----

    /// The settings panel at the zoom of the window: its frame, the bounds SwiftUI lays out in, and
    /// the height its content asks for.
    var settingsPanelForCheck: String { terminal.settingsPanelForCheck }

    /// The terminal window a self test opens the settings in. It writes nothing: no terminal.json,
    /// no change of the Office (OfficeCheck does the same).
    func holdTerminalStillForCheck() {
        terminal.changingNothing = true
    }

    /// Proof that the app starts, reads the snapshots and draws the icon, for a machine nobody is
    /// looking at. The shim has the same door under AIKO_SHIM_SELF_TEST.
    func selfTest(_ what: String, value: String? = nil) {
        selfTesting = true
        ShipSound.silent = true
        island.changingNothing = true
        // A check opens the screen it looks at; the window does not start on the Plan.
        terminal.shownOnce = true

        // AIKO_TRY_SESSIONS="waiting,done,stopped,working" puts counts on the island and the icon for
        // a snapshot, with no sessions running.
        if let asked = ProcessInfo.processInfo.environment["AIKO_TRY_SESSIONS"] {
            let n = asked.split(separator: ",").map { Int($0) ?? 0 } + [0, 0, 0, 0]
            showSessions(SessionCounts(working: n[3], waiting: n[0], done: n[1], stopped: n[2], firstWaiting: n[0] > 0 ? "check" : nil))
        }

        if what == "settings" || what == "wizard" {
            SettingsCheck.run(what, value: value, shell: self)
            return
        }

        if what == "first-run" || what == "remove" {
            FirstRunCheck.run(what, value, self)
            return
        }

        if what == "terminal" {
            TerminalCheck.run(terminal) { [weak self] in self?.icon.isShown ?? false }
            return
        }

        if what == "office" {
            OfficeCheck.run(terminal, value)
            return
        }

        if what == "look" {
            LookCheck.run(terminal, value ?? NSTemporaryDirectory())
            return
        }

        if what == "calm" {
            CalmCheck.run(terminal)
            return
        }

        if what == "idle" {
            IdleCheck.run(terminal)
            return
        }

        if what == "site" {
            SiteCheck.run(terminal, value ?? "plan")
            return
        }

        if what == "editor" {
            EditorCheck.run(terminal)
            return
        }

        if what == "shell" {
            ShellCheck.run(terminal)
            return
        }

        if what == "stopped" {
            StoppedCheck.run(terminal)
            return
        }

        if what == "pulse" {
            PulseCheck.run(terminal) { [weak self] in self?.waitingSounds ?? 0 }
            return
        }

        if what == "guard" {
            GuardCheck.run(terminal, hold: value == "hold")
            return
        }

        if what == "spend" {
            SpendCheck.run()
            return
        }

        if what == "voice" {
            VoiceCheck.run(terminal, wav: value)
            return
        }

        if what == "dock" {
            DockCheck.run(self, value)
            return
        }

        if what == "menu" {
            pickSettingsInTheMenu()
            return
        }

        if what != "1" {
            IslandCheck.run(what, shell: self)
            return
        }

        let rows = numbers.iconRows()
        Log.write("self test: icon \(describe(icon.frame))")
        Log.write("self test: tooltip \"\(icon.tooltipForCheck)\"")
        Log.write("self test: ring \(describe(rows.ring)), dot \(describe(rows.dot))")

        // Long enough for a new snapshot to arrive, then away: nothing here stays on screen.
        DispatchQueue.main.asyncAfter(deadline: .now() + 3) { NSApp.terminate(nil) }
    }

    /// The menu of the icon, built the way a right click builds it. It is not put on screen: a
    /// shown menu waits for a person. "Settings" is picked in it, and the window has to open.
    private func pickSettingsInTheMenu() {
        let items = menu.build(otherEnvironment: ShellNumbers.otherEnvironment()) { [weak self] command in
            self?.run(command)
        }

        let titles = items.items.map { $0.isSeparatorItem ? "-" : $0.title }
        Log.write("self test: menu \(titles.joined(separator: " | "))")

        if let at = items.items.firstIndex(where: { $0.title == Strings.settings }) {
            items.performActionForItem(at: at)
        }

        Log.write("self test: menu picked \"\(Strings.settings)\", settings open: \(terminal.settingsOpenForCheck)")
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) { NSApp.terminate(nil) }
    }

    /// The island the self test drives, made if the settings have Aiko in the menu bar.
    func islandForCheck() -> IslandWindow {
        if !island.isShown {
            icon.remove()
            island.show(numbers.cards(), at: Store.settings().island, newerVersion: updates?.newerVersion)
        }

        return island.window!
    }

    /// One face, without waiting for a session to do anything. Only the self test calls it.
    func showFaceForCheck(_ face: AikoFace?) {
        onFace(face)
    }

    /// The picture the menu bar holds right now, so a self test can see it change.
    var iconPictureForCheck: Data? { icon.pictureForCheck }

    /// The Dock icon, for --try-dock.
    var dockForCheck: DockIcon { dock }

    private func describe(_ row: CardRow?) -> String {
        guard let row else { return "none" }
        return "\(row.percent)% \(row.tone)"
    }

    private func describe(_ rect: NSRect?) -> String {
        guard let rect else { return "nowhere" }
        let size = "\(Int(rect.width))x\(Int(rect.height))"
        return size + " at \(Int(rect.minX)),\(Int(rect.minY))"
    }

    // ---- The numbers arrive ----

    private func onSnapshotsChanged() {
        mood?.onLimits(Store.environments().environments.map { ($0.name, agentLimits.all($0, numbers.snapshot(for: $0.name))) })

        updateIcons()
        island.update(numbers.cards())
        if windowOpen {
            terminal.limitsChanged()
        }

        if selfTesting {
            Log.write("self test: new numbers, tooltip \"\(icon.tooltipForCheck)\"")
        }
    }

    /// The daily check found a newer version, or stopped seeing one. Only the words change.
    private func onNewerVersion() {
        icon.update()
        island.update(numbers.cards(), newerVersion: updates?.newerVersion)
        if terminalMade {
            terminal.showUpdate(updates?.newerVersion != nil)
        }
    }

    /// Aiko started again while it runs (D-419): Spotlight, Launchpad or the Finder open the window
    /// of this copy, the same as a click on the menu bar icon. A full menu bar or the notch may hide
    /// the icon, and this is the way back then.
    func openAskedByAnotherStart() {
        openWindow()
    }

    // ---- The face (D-211) ----

    /// A face comes or goes, on the menu bar icon or on the island, wherever Aiko lives.
    private func onFace(_ face: AikoFace?) {
        guard let face else {
            faces.hide()
            return
        }

        // The island is always dark, whatever the menu bar is. The icon follows the menu bar, which
        // follows the person's appearance.
        // While the window is open the face plays on the plate of the Dock icon, which is dark too.
        let ground: FaceGround = dock.isShown || island.isShown || isDarkMenuBar ? .dark : .light
        let size = dock.isShown ? Double(DockIcon.size)
            : island.isShown ? Self.islandFaceSize : Double(MenuBarIcon.size)
        faces.show(FaceArt.draw(face, ground, points: size))
    }

    private var isDarkMenuBar: Bool {
        NSApp.effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua
    }

    /// One step of the way to a face and back. Only the picture changes, nothing is read again.
    private func onFaceStep() {
        dock.redraw()
        if island.isShown {
            island.draw(faces)
        } else {
            icon.redraw()
        }
    }

    // ---- The icon is clicked ----

    /// A click on the icon or the island opens the terminal window, as on Windows (D-399, D-425);
    /// before the first environment, the first run.
    private func onIconClicked() {
        openWindow()
    }

    private func openWindow() {
        if Store.environments().environments.isEmpty {
            _ = openSettings(at: nil)
        } else {
            showTerminal()
        }
    }

    private func onMenuRequested() {

        let items = menu.build(otherEnvironment: ShellNumbers.otherEnvironment()) { [weak self] command in
            self?.run(command)
        }
        icon.show(items)
    }

    private func run(_ command: TrayCommand) {
        switch command {
        case .swapRing:
            // The swap is saved, and a self test saves nothing.
            if !changingNothing, ShellNumbers.swapRing() {
                updateIcons()
            }

        case .open:
            openWindow()
        case .settings:
            openSettings(at: nil)
        case .exit:
            NSApp.terminate(nil)
        }
    }

    /// Called after every change in the settings and from the menu: everything that depends
    /// on the settings is worked out again.
    private func onRefresh() {
        numbers.noteWhereWeHaveNoAccess()
        followMoods()
        applyPlace()
        updateIcons()
        island.update(numbers.cards())
    }

    private func followMoods() {
        // A self test shows the faces it asks for. A session at work on this machine would bring
        // its own in the middle of a step.
        if !changingNothing {
            mood?.follow(Store.environments())
        }
        // The limits of Codex and the like: their files are read again after a change of the settings.
        agentLimits.changed = { [weak self] in self?.onSnapshotsChanged() }
        for environment in Store.environments().environments {
            agentLimits.read(environment)
        }
    }

    // ---- The settings ----

    /// The settings live in the terminal window (D-374): a second ask moves the open ones to the
    /// page asked for, so two copies can never disagree about what is saved.
    @discardableResult
    func openSettings(at page: SettingsPage?, item: ChecklistItem? = nil) -> SettingsState {
        terminal.openSettings(at: page, item: item)
    }
}
