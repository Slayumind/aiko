import AikoKit
import AppKit
import Combine

/// The environment checklist (D-165), a page of the settings window (D-177).
///
/// The model only gathers facts and keeps the answers. Which item is ready, blocked or done, and
/// which one opens next, is decided by WizardChecklist in the core. Nothing outside Aiko's own
/// settings is written before Finish, except the one thing the person asks for right away: signing
/// in, which happens in Claude Code.
///
/// The twin of the fields and the handlers of Settings/ChecklistPage.xaml.cs.
@MainActor
final class ChecklistModel: ObservableObject {
    static let installCommand = ClaudeCodeInstall.command(.macOS)

    private static var firstFolder: String {
        (Store.home as NSString).appendingPathComponent(ClaudeConfigFolder.defaultFolderName)
    }

    /// The official page on installing Claude Code, for when the command did not work.
    private static let installPage = "https://code.claude.com/docs/en/setup"

    /// Going through the checklist again starts from what is set up now, not from nothing.
    private(set) var existing = Store.environments()

    /// One item at a time, as the first run in the window shows it (D-391).
    @Published var steps = false

    // ---- facts from the disk ----

    @Published private(set) var claudeInstalled = false
    @Published private(set) var firstSignedIn = false
    @Published private(set) var claudeEmail = ""

    /// The accounts of the agents beside Claude Code in environment 1 (AIKO-721).
    private(set) var agents: [AgentConnection] = []
    private var agentChanges: Set<AnyCancellable> = []
    @Published private(set) var secondFolder: String?
    @Published private(set) var secondSignedIn = false
    @Published private(set) var candidates: [ClaudeFolder] = []

    // ---- answers ----

    /// The folders of the agents connected on this page, by agent, until the environments are written.
    private var agentFolders: [String: String] = [:]

    @Published var secondSkipped = false
    @Published var accessGranted: Bool?
    @Published var commandsWanted: Bool?
    @Published var foldersVisited = false
    @Published var personaWanted: Bool?

    /// "Meet Aiko" was answered with the second environment (D-421).
    @Published var personaSecond = false

    /// The environment «Enter turn on» names now: environment 2 rather than environment 1.
    @Published var meetSecond = false
    @Published var statsWanted: Bool?

    /// Keep the plan in the Office in every environment, or not now (D-601).
    @Published var officeWanted: Bool?

    /// Where Aiko lives was shown, here or in an earlier run of the checklist (D-421).
    @Published var placeSeen = false

    /// The step of the accounts was shown, here or in an earlier run of the checklist (AIKO-721).
    private var accountsSeen = false

    @Published var firstName = ""
    @Published var secondName = ""
    @Published var newName = ""
    @Published var projectFolders: [String] = []
    @Published var defaultIndex = 0
    @Published var island = false
    @Published var runAtStartup = true
    @Published var checkUpdates = false

    /// The command in each field, and the one the person typed when it stopped following the name.
    @Published var commandText = ["", ""]
    private var customCommand: [String?] = [nil, nil]

    // ---- what the page is showing ----

    @Published var opened: ChecklistItem?

    /// Grows each time another item opens. The page that comes plays its move once: takeArrival says
    /// whether it is still to be played, so a page made anew, as in another language, stands at once.
    @Published private(set) var turn = 0
    @Published private var arriving = false
    private var greeting = false

    /// The face of Aiko on «Meet Aiko»: it answers the person and is still otherwise (D-656).
    @Published private(set) var mood = AikoMood.neutral
    @Published var creating = false
    /// Grows each time the field of the new name is to take the keyboard.
    @Published var newNameAsked = 0
    /// Claude Code was opened for the sign-in, or did not open. Nil before that.
    @Published private(set) var claudeOpened: Bool?
    @Published var secondWaiting = false
    /// What went wrong under the sign-in button: Claude Code did not open, or the folder was not made.
    @Published var secondProblem: String?
    /// The word of the copy pair: what the last copy came to, until another step opens.
    @Published var copyWord = Strings.installCopy
    @Published var accessResult: String?

    /// Raised after Finish wrote the environments, with the words for the page that comes next.
    var onFinished: ((String) -> Void)?

    /// An answer was written in the settings.
    var onAnswerSaved: () -> Void = {}

    /// The Office was accepted in the settings and is there to open.
    var onOfficeAccepted: () -> Void = {}

    /// Another language was picked on the first run.
    var onLanguage: (AikoLanguage) -> Void = { _ in }

    private var waiter: Waiter?

    /// `openFirst` is the item to open: the second environment when the person asked to add one,
    /// and any item for a screenshot. Nil opens the next item that needs an answer.
    init(openFirst: ChecklistItem?) {
        gatherFacts()
        fillFromExisting()
        makeAgents()
        open(openFirst ?? WizardChecklist.nextToOpen(facts))
    }

    // ---- facts ----

    func gatherFacts() {
        claudeInstalled = ClaudeLauncher.findClaude() != nil
        firstSignedIn = signedIn(Self.firstFolder)
        claudeEmail = Store.account(in: Self.firstFolder).email ?? ""
        if let secondFolder {
            secondSignedIn = signedIn(secondFolder)
        }

        candidates = ClaudeFolders.find()
            .filter { !ClaudeConfigFolder.isDefault(.macOS, $0.fullPath, Store.home) && $0.hasCredentials }
            .sorted { ($0.lastUsed ?? .distantPast) > ($1.lastUsed ?? .distantPast) }
    }

    var facts: WizardFacts {
        var facts = WizardFacts()
        facts.claudeInstalled = claudeInstalled
        facts.firstSignedIn = firstSignedIn
        facts.offersAgent = !accountsSeen && agents.contains { !$0.isConnected }
        facts.secondSignedIn = secondFolder != nil && secondSignedIn
        facts.secondSkipped = secondSkipped
        facts.accessGranted = accessGranted
        facts.commandsWanted = commandsWanted
        facts.foldersVisited = foldersVisited
        facts.boundFolders = projectFolders.count
        facts.personaWanted = personaWanted
        facts.officeWanted = officeWanted
        facts.statsWanted = statsWanted
        facts.placeSeen = placeSeen
        return facts
    }

    var words: ChecklistWords {
        var words = ChecklistWords()
        words.secondName = secondNameText
        words.connected = agents.filter { $0.isConnected }.map { $0.agent }
        words.commands = commandsInUse
        words.boundFolders = projectFolders.count
        words.island = island
        return words
    }

    var firstNameText: String {
        let trimmed = firstName.trimmingCharacters(in: .whitespacesAndNewlines)
        return trimmed.isEmpty ? Strings.environmentPlainName : trimmed
    }

    var secondNameText: String {
        secondName.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    var commandCount: Int { secondFolder == nil ? 1 : 2 }

    var commandsInUse: [String] {
        Array(commandText.prefix(commandCount)).filter { !$0.isEmpty }
    }

    var configFolders: [String] {
        secondFolder == nil ? [Self.firstFolder] : [Self.firstFolder, secondFolder!]
    }

    var canFinish: Bool { WizardChecklist.canFinish(facts) }

    var progress: (done: Int, total: Int) { WizardChecklist.progress(facts) }

    func state(of item: ChecklistItem) -> ItemState { WizardChecklist.stateOf(item, facts) }

    private func fillFromExisting() {
        firstName = existing.first(.macOS, Store.home)?.name ?? Strings.environmentPlainName

        // What is already in place counts as answered, so adding a second environment asks only
        // about the second environment.
        // Somebody who finished it before connects an agent on the page of the environment.
        placeSeen = existing.hasEnvironments
        accountsSeen = existing.hasEnvironments
        if existing.hasEnvironments {
            accessGranted = existing.environments.flatMap(\.configDirectories)
                .allSatisfy(ClaudeSettingsFile.hasOurLine) ? true : nil
            commandsWanted = CommandFolder.isSetUp ? true : nil
        }

        // An environment that is already set up brings its command along (D-180).
        customCommand = [existing.first(.macOS, Store.home), existing.second(.macOS, Store.home)].map {
            EnvironmentEdits.startingCommand($0, commandsInstalled: CommandFolder.isSetUp)
        }

        if let second = existing.second(.macOS, Store.home), let folder = second.configDirectories.first {
            choose(second: folder, named: second.name)
            projectFolders = second.projectFolders

            // The default list starts at the default in use, not at environment 1.
            defaultIndex = existing.defaultEnvironmentIn(.macOS, Store.home) == second ? 1 : 0
        }

        let app = Store.settings()

        // A persona that is on stays on. Someone who has seen this item before already had their
        // chance to say yes, so it does not ask again by opening itself.
        personaWanted = existing.environments.contains(where: \.persona) ? true
            : (existing.hasEnvironments && app.meetAikoShown ? false : nil)

        // Answered once is answered: going through the checklist again does not reopen the consent.
        statsWanted = app.privacyAsked ? app.sendStats : nil
        officeWanted = existing.officeWanted

        island = app.place == .island
        runAtStartup = existing.hasEnvironments ? LoginItem.isEnabled() : app.runAtStartup
        checkUpdates = app.checkUpdates

        fillCommandFields()
    }

    // ---- the rows ----

    /// One item open at a time, so the window stays the size of what is being done.
    func open(_ item: ChecklistItem?) {
        // A wait belongs to the item it was started on: another item stops it.
        let another = item != opened
        if another {
            stopWaiting()
            stopLookingAtAgents()
            secondWaiting = false
            copyWord = Strings.installCopy
            arriving = true
            greeting = item == .meetAiko
            turn += 1
        }
        if item != opened { passFolders() }
        opened = item

        if item == .place {
            placeSeen = true
        }

        if another && item == .firstAccount {
            accountsSeen = true
            lookAtAccounts()
        }

        if item == .install && !claudeInstalled {
            wait(Waiter.forClaude { [weak self] in
                self?.claudeInstalled = true
                self?.moveOn()
            })
        }
    }

    /// Somebody who is set up answers one question in the settings, such as the Office after an
    /// update. The first run writes nothing before its last page.
    private var keepsAnswers: Bool { !steps && existing.hasEnvironments }

    /// An answer in the settings is written at once: Finish stands at the foot of the page, out of
    /// sight. A second environment still waiting for its account is not written before Finish.
    private func answered() {
        saveAnswers()
        moveOn()
    }

    private func saveAnswers() {
        if keepsAnswers && (secondFolder == nil || secondSignedIn) {
            _ = save()
            existing = Store.environments()
            onAnswerSaved()
        }
    }

    func toggle(_ item: ChecklistItem) {
        open(opened == item ? nil : item)
    }

    /// The person goes on from the folders: the step has its answer, even with no folder bound.
    private func passFolders() {
        if opened == .projectFolders { foldersVisited = true }
    }

    /// The move of the page that came is still to start: its first frame shows the start of the move, not
    /// its end.
    var startsArrival: Bool { arriving && !Motion.reduceMotion }

    func takeArrival() -> Bool {
        defer { arriving = false }
        return arriving
    }

    /// «Meet Aiko» came to the page: Aiko looks up once.
    func greet() {
        guard greeting else { return }
        greeting = false
        changeFace()
    }

    private func changeFace() {
        mood = FaceShuffle.next(mood, roll: .random(in: 0..<1))
    }

    /// Where Aiko speaks, picked by the person.
    func pickMeet(second: Bool) {
        guard second != meetSecond else { return }
        meetSecond = second
        changeFace()
    }

    /// After an item gets its answer, the next open one unfolds by itself.
    func moveOn() {
        passFolders()
        gatherFacts()
        fillCommandFields()
        open(WizardChecklist.nextToOpen(facts))
    }

    /// Stops waiting for Claude Code or a sign-in, and a sign-in of an agent that runs. The page lives on
    /// while the person looks at other pages, so this is called when the window closes, not when the
    /// page hides.
    func close() {
        stopWaiting()
        agents.forEach { $0.leave() }
    }

    func stopWaiting() {
        waiter?.stop()
        waiter = nil
    }

    private func wait(_ next: Waiter) {
        waiter?.stop()
        waiter = next
    }

    // ---- the accounts of environment 1 (AIKO-721) ----

    private func makeAgents() {
        agents = AgentCatalog.all.filter { $0.account != nil }.map { agent in
            AgentConnection(
                agent,
                settings: { [weak self] in self?.buildSettings() ?? EnvironmentSettings([]) },
                environment: { [weak self] in self?.buildSettings().environments.first },
                connected: { [weak self] _, folder in self?.keepAccount(agent.id, folder) })
        }

        // The keys line, the note and the list of steps follow the stage of every agent.
        for account in agents {
            account.objectWillChange.sink { [weak self] in self?.objectWillChange.send() }.store(in: &agentChanges)
        }
    }

    /// The step came to the page: the accounts are looked at again, as the person may have signed in
    /// meanwhile.
    private func lookAtAccounts() {
        claudeOpened = nil
        gatherFacts()
        lookAtAgents()
    }

    func lookAtAgents() {
        if opened == .firstAccount && firstSignedIn { agents.forEach { $0.look() } }
    }

    func stopLookingAtAgents() { agents.forEach { $0.stopLooking() } }

    func signInFirst() {
        // A Claude Code that did not open is said in the frame, never left in silence.
        claudeOpened = ClaudeLauncher.open(configFolder: Self.firstFolder, workingDirectory: Store.home)
        guard claudeOpened == true else { return }

        // The step stays: the name and the other agents have just come to it, and Enter leads on.
        wait(Waiter.forSignIn(Self.firstFolder) { [weak self] in self?.lookAtAccounts() })
    }

    /// The person signed in to an agent beside Claude Code. The first run keeps the folder among the
    /// answers until its last page; somebody who is set up has it written at once.
    private func keepAccount(_ agent: String, _ folder: String) {
        agentFolders[agent] = folder
        saveAnswers()
    }

    /// The rows of the account of Claude Code: its state, and the email once it is signed in.
    var claudeRows: [AccountRow] {
        let state = AccountRow(
            name: Strings.accountStateLabel, value: firstSignedIn ? Strings.stateConnected : Strings.stateSignInNeeded,
            signedIn: firstSignedIn)
        return firstSignedIn && !claudeEmail.isEmpty ? [state, AccountRow(name: Strings.emailLabel, value: claudeEmail)] : [state]
    }

    /// The quiet words of that account: what Aiko never sees, then how the sign-in went.
    var claudeSaid: String {
        if firstSignedIn { return "" }
        guard let claudeOpened else { return Strings.loginNever }
        return claudeOpened ? Strings.loginHow : Strings.claudeDidNotOpen
    }

    /// The quiet words under the name of a step.
    func note(of item: ChecklistItem) -> String {
        item == .firstAccount
            ? ChecklistKeys.accountsNote(claudeSignedIn: firstSignedIn, later: agents.filter { !$0.isConnected }.map { $0.agent })
            : ChecklistKeys.stepNote(item)
    }

    /// The pairs of the step. In the settings the pair of an agent stands in its own frame.
    private var accountAnswers: [KeyAction] {
        guard firstSignedIn else {
            return [KeyAction(ChecklistKeys.answer(Strings.signIn)) { [weak self] in self?.signInFirst() }]
        }

        return steps ? agents.compactMap { account in account.line.named.map { KeyAction($0) { account.act() } } } : []
    }

    // ---- environment 2 ----

    func choose(second folder: String, named name: String) {
        secondFolder = folder
        secondSkipped = false
        creating = false
        secondSignedIn = signedIn(folder)
        secondName = existing.environments.first { $0.holds(folder) }?.name ?? name
        fillCommandFields()
    }

    /// The folder name is shown while typing, so nobody is surprised by .claude-osnovnaya later.
    var newFolderNote: String {
        let name = newName.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !name.isEmpty else { return "" }

        let folder = ClaudeInstall.newConfigFolder(
            .macOS, environmentName: name, userProfile: Store.home,
            folderExists: { FileManager.default.fileExists(atPath: $0) })
        return Strings.format(Strings.folderIs, (folder as NSString).lastPathComponent)
    }

    func createSecond() {
        let name = newName.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !name.isEmpty else {
            newNameAsked += 1
            return
        }

        let folder = ClaudeInstall.newConfigFolder(
            .macOS, environmentName: name, userProfile: Store.home,
            folderExists: { FileManager.default.fileExists(atPath: $0) })

        do {
            try FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        } catch {
            Log.write("checklist: could not create \((folder as NSString).lastPathComponent)")
            secondProblem = Strings.format(Strings.folderNotMade, (folder as NSString).lastPathComponent)
            return
        }

        choose(second: folder, named: name)
        guard ClaudeLauncher.open(configFolder: folder, workingDirectory: Store.home) else {
            secondProblem = Strings.claudeDidNotOpen
            return
        }

        secondProblem = nil
        secondWaiting = true
        wait(Waiter.forSignIn(folder) { [weak self] in
            self?.secondWaiting = false
            self?.moveOn()
        })
    }

    /// «Create a new one» chosen among the folders: its name is typed next.
    func startCreating() {
        creating = true
        newNameAsked += 1
    }

    func skipSecond() {
        secondSkipped = true
        secondFolder = nil
        moveOn()
    }

    func suggestedName(for folder: ClaudeFolder) -> String {
        EnvironmentScan.suggestName(folder.folderName, Strings.environmentPlainName)
    }

    // ---- project folders ----

    func addProject() {
        guard let picked = FolderPicker.pick(title: Strings.pickProject),
              !projectFolders.contains(where: { RealClaude.sameFolder($0, picked) })
        else {
            return
        }

        projectFolders.append(picked)
    }

    var explicitWins: String {
        let commands = commandsInUse
        guard commands.count == 2, !secondNameText.isEmpty else { return "" }
        return Strings.format(Strings.explicitWins, commands[0], firstNameText)
    }

    // ---- access ----

    var accessLine: String {
        guard let bridge = BridgePath.current() else { return Strings.wizardBridgeNotFound }
        return ClaudeSettingsFile.lineFor(bridge)
    }

    var filesToChange: [String] { configFolders.map(ClaudeSettingsFile.pathIn).map(PageText.shortPath) }

    func grantAccess() {
        guard BridgePath.current() != nil else {
            accessResult = Strings.accessNoBridge
            return
        }

        accessGranted = true
        answered()
    }

    // ---- the answers of the items ----

    func leaveAccess() {
        accessGranted = false
        answered()
    }

    func answerCommands(_ wanted: Bool) {
        commandsWanted = wanted
        answered()
    }

    func answerPersona(_ wanted: Bool) {
        personaWanted = wanted
        if wanted {
            personaSecond = secondSignedIn && meetSecond
            changeFace()
        }
        answered()
    }

    func answerOffice(_ wanted: Bool) {
        officeWanted = wanted
        let shows = wanted && keepsAnswers
        answered()

        // In the settings the yes shows what it was said to, once nothing else is asked.
        if shows && WizardChecklist.nextToOpen(facts) == nil { onOfficeAccepted() }
    }

    func answerStats(_ wanted: Bool) {
        statsWanted = wanted
        answered()
    }

    private func copyInstall() {
        NSPasteboard.general.clearContents()
        // The verb of the pair answers: «copied», or that it did not work (D-609).
        copyWord = NSPasteboard.general.setString(Self.installCommand, forType: .string) ? Strings.copied : Strings.copyFailed
    }

    private func openInstallPage() {
        if let url = URL(string: Self.installPage) { NSWorkspace.shared.open(url) }
    }

    /// The answers of an item as they stand now, the main one on Enter (D-616): the keys line of the
    /// first run and the blocks of the settings draw the same ones.
    func answers(of item: ChecklistItem) -> [KeyAction] {
        switch item {
        case .install where !claudeInstalled:
            return [
                KeyAction(ChecklistKeys.answer(Strings.installRun)) { ClaudeLauncher.runInstall() },
                KeyAction(KeyPair(ChecklistKeys.copyCommand.key, ChecklistKeys.verb(copyWord))) { [weak self] in self?.copyInstall() },
                KeyAction(ChecklistKeys.installPage) { [weak self] in self?.openInstallPage() },
            ]
        case .firstAccount:
            return accountAnswers
        case .secondEnvironment where !(secondFolder != nil && secondSignedIn):
            let main = creating
                ? KeyAction(ChecklistKeys.answer(Strings.createSignIn)) { [weak self] in self?.createSecond() }
                : KeyAction(ChecklistKeys.answer(Strings.createNew)) { [weak self] in self?.startCreating() }
            return [main, KeyAction(ChecklistKeys.notNow(Strings.later)) { [weak self] in self?.skipSecond() }]
        case .access:
            return [
                KeyAction(ChecklistKeys.answer(Strings.accessAdd)) { [weak self] in self?.grantAccess() },
                KeyAction(ChecklistKeys.notNow(Strings.notNow)) { [weak self] in self?.leaveAccess() },
            ]
        case .commands:
            let add = ChecklistKeys.answer(Strings.pathAdd)
            return [
                KeyAction(commandsAreGood ? add : KeyPair(add.key, add.verb, tone: .closed)) { [weak self] in self?.answerCommands(true) },
                KeyAction(ChecklistKeys.notNow(Strings.noCommands)) { [weak self] in self?.answerCommands(false) },
            ]
        case .projectFolders:
            return [KeyAction(ChecklistKeys.addFolder) { [weak self] in self?.addProject() }]
        case .meetAiko:
            let name = secondSignedIn && meetSecond ? secondNameText : firstNameText
            return [
                KeyAction(ChecklistKeys.answer(Strings.format(Strings.meetAikoTurnOn, name))) { [weak self] in self?.answerPersona(true) },
                KeyAction(ChecklistKeys.notNow(Strings.later)) { [weak self] in self?.answerPersona(false) },
            ]
        case .office:
            return [
                KeyAction(ChecklistKeys.answer(Strings.officeStepYes)) { [weak self] in self?.answerOffice(true) },
                KeyAction(ChecklistKeys.notNow(Strings.officeStepNotNow)) { [weak self] in self?.answerOffice(false) },
            ]
        case .privacy:
            return [
                KeyAction(ChecklistKeys.answer(Strings.statsAccept)) { [weak self] in self?.answerStats(true) },
                KeyAction(ChecklistKeys.notNow(Strings.statsDecline)) { [weak self] in self?.answerStats(false) },
            ]
        default:
            return []
        }
    }

    /// The keys line of the first run (D-616): the answers of the open step, or the one action of the
    /// last page, then the steps and the language.
    func line(_ field: OpenField?) -> [KeyAction] {
        guard let opened else {
            return [
                KeyAction(ChecklistKeys.start(office: officeWanted == true)) { [weak self] in self?.finish() },
                KeyAction(KeyPair(InputMap.key(.pick), Strings.keysChecklistStep)) { [weak self] in self?.stepBy(-1) },
            ]
        }

        let answers = answers(of: opened)
        var pairs = ChecklistKeys.line(answers.map(\.pair))
        if let field { pairs = ChecklistKeys.inField(pairs, empty: field.empty) }
        return pairs.map { pair in
            // With the caret in an empty name Enter has nothing to create, and the line says so.
            let nothing = opened == .secondEnvironment && creating && field != nil && pair.key == InputMap.key(.open)
                && newName.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
            let shown = nothing ? KeyPair(pair.key, pair.verb, tone: .closed) : pair
            if let answer = answers.first(where: { $0.pair.key == pair.key }) { return KeyAction(shown, answer.run) }
            if pair.key == InputMap.key(.language) { return KeyAction(shown) { [weak self] in self?.switchLanguage() } }
            return KeyAction(shown) { [weak self] in self?.stepBy(1) }
        }
    }

    // ---- the language of the first run (D-616) ----

    static let languages: [AikoLanguage] = [.russian, .english]

    static var languageNow: Int { Strings.language == .russian ? 0 : 1 }

    func switchLanguage() { pickLanguage(Self.languages[1 - Self.languageNow]) }

    /// A name Aiko gave by itself comes in the new language; a name the person typed stays.
    func pickLanguage(_ language: AikoLanguage) {
        let plain = firstName.trimmingCharacters(in: .whitespacesAndNewlines) == Strings.environmentPlainName
        onLanguage(language)
        copyWord = Strings.installCopy
        if plain { firstName = Strings.environmentPlainName }
        fillCommandFields()
    }

    // ---- commands ----

    /// One field per environment. The command follows the name until the person types their own,
    /// and "Use the name" hands it back to the name (D-166).
    func fillCommandFields() {
        let names = [firstNameText, secondNameText]
        for index in 0..<2 {
            let wanted = customCommand[index] ?? LaunchCommand.fromEnvironmentName(names[index])
            if commandText[index] != wanted {
                commandText[index] = wanted
            }
        }
    }

    func commandTyped(_ index: Int) {
        let names = [firstNameText, secondNameText]
        let byName = LaunchCommand.fromEnvironmentName(names[index])
        customCommand[index] = commandText[index] == byName ? nil : commandText[index]
    }

    func followsTheName(_ index: Int) -> Bool { customCommand[index] == nil }

    func useTheName(_ index: Int) {
        customCommand[index] = nil
        fillCommandFields()
    }

    func problem(_ index: Int) -> CommandProblem {
        let others = (0..<commandCount).filter { $0 != index }.map { commandText[$0] }
        return LaunchCommand.check(commandText[index], others)
    }

    var commandsAreGood: Bool {
        (0..<commandCount).allSatisfy { problem($0) == .none }
    }

    // ---- finish ----

    func finish() {
        guard canFinish else { return }

        let (settings, problems, commands) = save()
        Log.write("checklist finished: \(settings.environments.count) environments, "
            + "access=\(describe(accessGranted)), commands=\(describe(commandsWanted)), "
            + "bound=\(projectFolders.count), persona=\(describe(personaWanted)), office=\(describe(officeWanted)), "
            + "stats=\(describe(statsWanted))")

        close()
        onFinished?(doneNote(problems, commands))
    }

    /// Writes the answers given so far; a question with no answer changes nothing.
    private func save() -> (EnvironmentSettings, [PatchProblem], String?) {
        var settings = buildSettings()
        if let officeWanted, officeWanted != settings.officeWanted {
            settings = OfficeConsent.answer(settings, officeWanted, .macOS, Store.home)
        }
        settings = Store.saveEnvironments(settings)

        let problems = accessGranted == true ? EnvironmentSetup.applyAccess(settings) : []
        let commands = commandsWanted == true ? EnvironmentSetup.applyCommands(settings) : nil
        applyPlace()

        // Installs the persona plugin when it was turned on here. With the persona off everywhere
        // it only reads a few files.
        PluginSync.request("checklist finished")

        return (settings, problems, commands)
    }

    /// One short paragraph for the environment page that opens after Finish.
    private func doneNote(_ problems: [PatchProblem], _ commands: String?) -> String {
        var parts = [Strings.setupDone]
        if let commands {
            parts.append(Strings.format(Strings.doneCommands, commands))
        }

        if problems.isEmpty {
            parts.append(accessGranted == true
                ? Strings.wizardDoneFirstNumbers
                : Strings.wizardDoneNoAccess)
        } else {
            var seen: [PatchProblem] = []
            for problem in problems where !seen.contains(problem) { seen.append(problem) }
            parts.append(seen.map(ClaudeSettingsFile.words).joined(separator: " "))
        }

        return parts.joined(separator: " ")
    }

    private func buildSettings() -> EnvironmentSettings {
        func keep(_ name: String, _ folder: String, _ index: Int, _ projects: [String]) -> AikoEnvironment {
            // "Meet Aiko" turns the persona on in the environment it named.
            EnvironmentEdits.fromSetup(
                existing.environments.first { $0.holds(folder) }, name: name, folder: folder,
                command: customCommand[index], projects: projects,
                meetsAiko: index == (personaSecond ? 1 : 0) && personaWanted == true,
                connected: index == 0 ? agentFolders : [:])
        }

        // The checklist only edits the folders of environment 2. Those of environment 1 stay as
        // they were: a live run lost the personal projects binding here.
        let firstFolders = existing.first(.macOS, Store.home)?.projectFolders ?? []
        var environments = [keep(firstNameText, Self.firstFolder, 0, firstFolders)]
        if let secondFolder {
            environments.append(keep(secondNameText, secondFolder, 1, projectFolders))
        }

        // A default that was written down stays written down, under its current name.
        let defaultName = defaultIndex > 0 && environments.count > 1
            ? environments[1].name
            : (existing.defaultEnvironment == nil ? nil : environments[0].name)

        // The ring keeps the environment the person put there, when it is still in the list.
        let ring = environments.contains { $0.name == existing.ringEnvironment }
            ? existing.ringEnvironment
            : environments[0].name

        var settings = EnvironmentSettings(environments, ringEnvironment: ring, defaultEnvironment: defaultName)
        settings.officeWanted = existing.officeWanted
        return settings
    }

    // ---- one step at a time (D-391) ----

    /// The next or the previous item that can be opened, from the open one; from the page with every
    /// answer, back goes to the last item.
    func step(_ way: Int) -> ChecklistItem? {
        let order = WizardChecklist.order
        let from = opened.flatMap { order.firstIndex(of: $0) } ?? (way < 0 ? order.count : -1)
        var next = from + way
        while next >= 0 && next < order.count {
            if state(of: order[next]) != .locked { return order[next] }
            next += way
        }
        return nil
    }

    /// ↑ or ↓: the item before or after the open one; past the last, the first still without an
    /// answer. Every step after the install needs Claude Code, so down waits for it (D-421).
    func stepBy(_ way: Int) {
        if way > 0 && opened == .install && !claudeInstalled { return }
        let next = step(way) ?? (way > 0 ? WizardChecklist.nextToOpen(facts) : nil)
        if next != nil || way > 0 { open(next) }
    }

    /// For a picture of the last page: every item answered, with nothing written.
    func showDoneForCheck() {
        (accessGranted, commandsWanted, personaWanted, officeWanted, statsWanted) = (true, false, true, true, false)
        (claudeInstalled, firstSignedIn, foldersVisited, placeSeen) = (true, true, true, true)
        accountsSeen = true
        open(nil)
    }

    // ---- what Finish is about to do ----

    /// What Finish is about to change outside Aiko, one line each, from the answers given (D-421).
    var summary: [String] {
        var lines: [String] = []
        let names = secondFolder == nil ? firstNameText : "\(firstNameText), \(secondNameText)"
        if accessGranted == true {
            lines.append(Strings.format(Strings.wizardSummaryAccess, names))
        }
        if commandsWanted == true, !commandsInUse.isEmpty {
            lines.append(Strings.format(Strings.wizardSummaryCommands, commandsInUse.joined(separator: ", ")))
        }
        if secondFolder != nil, !projectFolders.isEmpty {
            lines.append(Strings.format(Strings.wizardSummaryFolders, projectFolders.count, secondNameText))
        }
        // An Office that is already on is not news.
        if officeWanted == true, existing.officeWanted != true {
            let names = secondFolder == nil ? [firstNameText] : [firstNameText, secondNameText]
            lines.append(Strings.format(Strings.wizardSummaryOffice, names.joined(separator: ", ")))
        }
        // A persona that is already on somewhere is not news.
        if personaWanted == true, !existing.environments.contains(where: \.persona) {
            lines.append(Strings.format(Strings.wizardSummaryPersona, personaSecond ? secondNameText : firstNameText))
        }
        return lines.enumerated().map { at, line in "· " + line + (at == lines.count - 1 ? "." : ";") }
    }

    /// The folders the Office step says it will make (D-601), one for each environment.
    var officeFolders: String {
        buildSettings().environments
            .map { $0.officeFolder ?? $0.officeParked ?? OfficeFolders.defaultFolder(.macOS, Store.home, $0) }
            .map(PageText.pathInText)
            .joined(separator: Strings.officeStepAnd)
    }

    /// The count rides on the same request only with statistics on, so only then is it said.
    var updatesWhat: String {
        statsWanted == true
            ? Strings.wizardUpdatesVersion + " " + Strings.wizardUpdatesCount
            : Strings.wizardUpdatesVersion
    }

    private func applyPlace() {
        LoginItem.set(runAtStartup)

        var app = Store.settings()
        app.place = island ? .island : .tray
        app.runAtStartup = runAtStartup
        app.checkUpdates = checkUpdates
        app.sendStats = statsWanted == true
        // The question was put, whichever way it was answered. Leaving it unanswered is not
        // possible: the checklist does not finish until the item has a state.
        app.privacyAsked = statsWanted != nil
        app.meetAikoShown = true

        // "Meet Aiko" says what the memory does, so whoever finishes the checklist has read it.
        app.memoryShown = true
        Store.saveSettings(app)
    }

    private func signedIn(_ folder: String) -> Bool {
        Store.isSignedIn(folder)
    }

    private func describe(_ answer: Bool?) -> String {
        answer.map { $0 ? "true" : "false" } ?? "none"
    }
}
