import AikoKit
import AppKit
import Combine
import SwiftUI

/// The environments while the settings window is open.
///
/// There is no Save button (D-179): every change comes through `commit`, which writes the file and
/// puts the change into effect outside Aiko right away. What a change means for the list is decided
/// in AikoKit.EnvironmentEdits; this class only does the writing. The twin of EnvironmentsEditor.cs.
@MainActor
final class EnvironmentsEditor {
    private(set) var current = Store.environments()

    /// Called after every change that was saved.
    var onChanged: (() -> Void)?

    /// Installed commands are known to terminals and scripts, so a rename leaves them alone (D-180).
    var commandsInstalled: Bool { CommandFolder.isSetUp }

    /// The line in the log names the change, never the environment: names are the person's words.
    func commit(_ wanted: EnvironmentSettings, _ what: String) {
        guard wanted != current else { return }

        // In memory the settings as they were written, with the Office folder of each environment,
        // so the next change starts from the file and not from an older copy.
        let before = current
        let next = Store.saveEnvironments(wanted)
        current = next

        if CommandFolder.isSetUp && commands(before) != commands(next) {
            CommandFolder.sync(next)
        }

        if !hasBindings(before) && hasBindings(next) {
            addReminderHooks(next)
        }

        if personaFolders(before) != personaFolders(next) {
            PluginSync.request("persona switched")
        } else if before.environments.map(\.agentFolders.count).reduce(0, +) != next.environments.map(\.agentFolders.count).reduce(0, +) {
            PluginSync.request("an agent connected")
        }

        Log.write("settings: \(what)")
        onChanged?()
    }

    /// Takes Aiko's line out of the environment's folder first, then the environment out of the
    /// list. Answers whether the folder went to the Trash.
    func remove(_ environment: String, toTrash: Bool) -> Bool {
        guard let removed = current.environments.first(where: { $0.name == environment }),
              EnvironmentEdits.canRemove(.macOS, current, environment, Store.home)
        else {
            return false
        }

        for folder in removed.configDirectories {
            _ = ClaudeSettingsFile.removeAiko(folder)
        }

        commit(EnvironmentEdits.remove(.macOS, current, environment, Store.home), "removed an environment")

        // A folder in the Trash took its plugins with it. Only a folder that stayed is worth
        // asking Claude Code about.
        let trashed = toTrash && removed.configDirectories.allSatisfy(Trash.send)
        if !trashed {
            PluginSync.remove(removed.configDirectories, "removed an environment")
        }

        return trashed
    }

    /// Reads the file again after the checklist wrote it.
    func reload() {
        current = Store.environments()
        onChanged?()
    }

    /// Takes back everything Aiko set up for the environments and forgets them. The accounts stay
    /// in their folders.
    func startOver(trashSecond: Bool) {
        let before = current
        for folder in before.environments.flatMap(\.configDirectories) {
            _ = ClaudeSettingsFile.removeAiko(folder)
        }

        EnvironmentSetup.undo()
        current = .empty
        Store.saveEnvironments(current)
        Log.write("settings: started over")

        let trashed = trashSecond
            ? (before.second(.macOS, Store.home)?.configDirectories ?? [])
            : []
        for folder in trashed {
            _ = Trash.send(folder)
        }

        // The persona file stays: the temperament and the skills are kept for next time.
        PluginSync.remove(
            before.environments.flatMap(\.configDirectories).filter { folder in
                !trashed.contains { RealClaude.sameFolder($0, folder) }
            },
            "started over")

        onChanged?()
    }

    private func commands(_ settings: EnvironmentSettings) -> Set<String> {
        Set(settings.environments.map { $0.command.lowercased() })
    }

    private func personaFolders(_ settings: EnvironmentSettings) -> Set<String> {
        Set(settings.environments.filter(\.persona).flatMap(\.configDirectories).map { $0.lowercased() })
    }

    private func hasBindings(_ settings: EnvironmentSettings) -> Bool {
        settings.environments.contains { !$0.projectFolders.isEmpty }
    }

    /// The reminder goes only where the person already let Aiko write its line: a folder they said
    /// "not now" to is not ours to change.
    private func addReminderHooks(_ settings: EnvironmentSettings) {
        guard let bridge = BridgePath.current() else { return }

        for folder in settings.environments.flatMap(\.configDirectories)
        where ClaudeSettingsFile.hasOurLine(folder) {
            _ = ClaudeSettingsFile.addSessionHook(folder, bridge)
        }
    }
}

/// Sends a folder to the Trash instead of deleting it, so the person can take it back. The twin of
/// the RecycleBin helper on Windows, which calls SHFileOperation for the same reason.
enum Trash {
    @discardableResult
    static func send(_ folder: String) -> Bool {
        var directory: ObjCBool = false
        guard FileManager.default.fileExists(atPath: folder, isDirectory: &directory), directory.boolValue
        else {
            return false
        }

        var sent = false
        do {
            try FileManager.default.trashItem(at: URL(fileURLWithPath: folder), resultingItemURL: nil)
            sent = true
        } catch {
            sent = false
        }

        Log.write("trash: \((folder as NSString).lastPathComponent) \(sent ? "sent" : "not sent")")
        return sent
    }
}

/// The field somebody types in now, and whether it is empty: the keys line of the first run has only
/// the keys that act there.
struct OpenField: Equatable {
    let empty: Bool
}

/// Everything the settings window is looking at. One object, so a change on any page redraws the
/// menu beside it. The twin of what SettingsPanel.xaml.cs keeps in fields.
@MainActor
final class SettingsState: ObservableObject {
    let editor = EnvironmentsEditor()

    /// The pairs of the open page and its question (D-558).
    let keys = PageKeys()

    /// The pairs of the keys line changed: a question, another step, a field.
    var onKeys: () -> Void = {}

    @Published var page: SettingsPage
    @Published var environments: EnvironmentSettings
    @Published var app = Store.settings()
    @Published var persona = Store.persona()
    @Published var saved = false
    /// Another page was opened since the panel was built. The head of the first one stands at once,
    /// the heads after it are set letter by letter.
    private(set) var pageTurned = false
    /// Grows with every change that was saved: the word lands anew for each of them.
    @Published private(set) var changes = 0

    /// The checklist keeps its answers while the person looks at other pages, until Finish or
    /// until the window closes.
    @Published var checklist: ChecklistModel?

    /// The words shown at the top of the environment page after the checklist or a removal.
    @Published var note = ""

    /// True while Aiko is removing itself, so the page can wait instead of taking a second press.
    @Published var deleting = false

    /// Set by the menu item that asks for an update check, so the general page asks as it opens.
    @Published var askForUpdate = false

    // ---- the two fields of the environment page ----
    //
    // They live here and not in the view because Esc has to apply what was typed on the way out,
    // and a view that is already going away cannot be asked for anything (D-179).

    @Published var typedName = ""
    @Published var typedCommand = ""
    @Published var nameProblem = NameProblem.none
    @Published var commandProblem = CommandProblem.none

    /// A command Aiko offers after a rename, when the old one no longer follows the name (D-180).
    @Published var suggestion: String?

    private var editingFolder: String?

    /// Read once per folder: .claude.json can be large and the plan does not change while a
    /// window is open.
    private var plans: [String: String] = [:]

    var onClose: () -> Void = {}
    var onQuit: () -> Void = {}

    /// What the window does before a step that stops every session: it asks while programs run
    /// and runs the step after a yes (D-351). With no sessions the step runs at once.
    var askBeforeStopping: (StopReason, @escaping () -> Void) -> Void = { _, step in step() }

    /// The same before an environment goes: only its own sessions are asked about.
    var askBeforeRemovingEnvironment: (String, @escaping () -> Void) -> Void = { _, step in step() }
    var onChanged: () -> Void = {}
    var onReopen: () -> Void = {}

    /// The Office was accepted in the checklist of the settings: the window opens it.
    var onOfficeAccepted: () -> Void = {}

    /// The first run in the window (D-394): the checklist alone, one step at a time, with no menu.
    /// Finish hands the window over to the terminal.
    var firstRun = false {
        didSet { checklist?.steps = firstRun }
    }
    /// Finish of the first run, with the note of the checklist: "" when all went well.
    var onFirstRunFinished: (String) -> Void = { _ in }

    private var savedUntil: Task<Void, Never>?
    private var checklistWatch: AnyCancellable?

    init(page: SettingsPage?) {
        let environments = Store.environments()
        self.environments = environments
        self.page = page ?? SettingsNav.firstPage(environments, .macOS, Store.home)

        editor.onChanged = { [weak self] in self?.onEnvironmentsChanged() }
        keys.changed = { [weak self] in self?.onKeys() }

        // Through newChecklist, never ChecklistModel directly: a model made without it has no
        // onFinished, so Finish did all the work and the window stayed on the checklist. That is
        // the path a fresh machine takes, where the window opens on the checklist right away.
        if self.page == .checklist {
            checklist = newChecklist(at: nil)
        }
    }

    var navRows: [SettingsNavEntry] {
        var byFolder: [String: String] = [:]
        for folder in environments.environments.flatMap(\.configDirectories) {
            byFolder[folder] = plan(of: folder)
        }

        return SettingsNav.rows(
            environments: environments,
            plans: byFolder,
            sendsStats: app.sendStats,
            voiceInput: app.voiceInput,
            checklistOpen: checklist != nil,
            platform: .macOS,
            userProfile: Store.home)
    }

    /// The plan label of one config folder, read once and kept.
    func plan(of folder: String) -> String {
        if let known = plans[folder] { return known }

        let label = Store.account(in: folder).planLabel
        plans[folder] = label
        return label
    }

    /// Leaving a page applies what was typed on it, the same as leaving a field. The twin of
    /// SettingsPanel.LeaveCurrentPage.
    func show(_ page: SettingsPage) {
        stopEditing()
        keys.cancel()
        note = ""
        pageTurned = true
        withAnimation(Motion.curve(Motion.standard, Motion.screen)) { self.page = page }
    }

    // ---- the keys ----

    /// The keys line of the window while the settings are open: the answers of the open step on the
    /// first run (D-616), which has no settings to close, or the line of the page.
    func line(_ field: OpenField?) -> [KeyAction] {
        if firstRun, let checklist { return checklist.line(field) }
        return keys.line { [weak self] in self?.onClose() }
    }

    /// A key went down in the window. On the first run ↑↓ step through the checklist, also from a
    /// field, which has one line; in a field the line has only the keys that act there.
    func keyDown(_ event: NSEvent, _ field: OpenField?) -> Bool {
        if firstRun, let checklist {
            let name = KeyNames.of(event)
            if name == "↑" || name == "↓" {
                checklist.stepBy(KeyNames.step(event))
                return true
            }
            return !event.isARepeat && KeyActions.press(event, in: checklist.line(field))
        }

        if keys.keyDown(event, typing: field != nil) { return true }
        guard KeyNames.of(event) == InputMap.key(.back) else { return false }
        onClose()
        return true
    }

    /// Opens the checklist page, at one item when asked. Answers already given stay.
    func openChecklist(at item: ChecklistItem? = nil) {
        if checklist == nil {
            checklist = newChecklist(at: item)
        } else if let item {
            checklist?.open(item)
        }

        show(.checklist)
    }

    /// Called when the window closes: what was typed is applied, and the checklist stops waiting
    /// for anything outside Aiko.
    func leave() {
        stopEditing()
        keys.cancel()
        checklist?.close()
        savedUntil?.cancel()
    }

    // ---- the name and the command, applied on Enter or when the field is left ----

    func startEditing(_ folder: String) {
        guard let environment = environments.environments.first(where: { $0.holds(folder) }) else {
            return
        }

        editingFolder = folder
        typedName = environment.name
        typedCommand = environment.command
        nameProblem = .none
        commandProblem = .none
        suggestion = nil
    }

    func stopEditing() {
        commitName()
        commitCommand()
        editingFolder = nil
    }

    func commitName() {
        guard let folder = editingFolder,
              let environment = environments.environments.first(where: { $0.holds(folder) })
        else {
            return
        }

        let wanted = typedName.trimmingCharacters(in: .whitespacesAndNewlines)
        let problem = wanted == environment.name
            ? NameProblem.none
            : EnvironmentEdits.checkName(environments, environment.name, wanted)
        nameProblem = problem

        guard problem == .none, wanted != environment.name else { return }

        let renamed = EnvironmentEdits.rename(
            environments, environment.name, wanted, commandsInstalled: editor.commandsInstalled)
        suggestion = renamed.suggestedCommand
        editor.commit(renamed.settings, "renamed an environment")
    }

    func commitCommand() {
        guard let folder = editingFolder,
              let environment = environments.environments.first(where: { $0.holds(folder) })
        else {
            return
        }

        let wanted = typedCommand.trimmingCharacters(in: .whitespacesAndNewlines)
        guard wanted != environment.command else {
            commandProblem = .none
            return
        }

        let problem = EnvironmentEdits.checkCommand(environments, environment.name, wanted)
        commandProblem = problem
        guard problem == .none else { return }

        suggestion = nil
        editor.commit(
            EnvironmentEdits.setCommand(environments, environment.name, wanted), "changed a command")
    }


    /// The change goes to what the file holds now, not to the copy read when the settings opened: the
    /// window may have changed its zoom since.
    func change(_ edit: (inout AppSettings) -> Void) {
        let before = Store.settings()
        var next = before
        edit(&next)
        app = next
        guard next != before else { return }
        Store.saveSettings(next)
        showSaved()
    }

    /// Another language for the window: every word on screen was picked when its view was made, so the
    /// settings are built again in it.
    func useLanguage(_ language: AikoLanguage) {
        change { $0.language = language }
        Strings.language = SessionReminder.isRussian(
            language, systemLanguageTag: Locale.preferredLanguages.first) ? .russian : .english
        pageTurned = false
        onReopen()
    }

    func savePersona(_ next: PersonaSettings) {
        guard next != persona else { return }
        persona = next
        Store.savePersona(next)
        showSaved()
    }

    func showSaved() {
        saved = true
        changes += 1
        savedUntil?.cancel()
        savedUntil = Task { [weak self] in
            try? await Task.sleep(nanoseconds: 1_600_000_000)
            guard !Task.isCancelled else { return }
            self?.saved = false
        }

        onChanged()
    }

    /// Everything Aiko set up goes, and the checklist opens from the start, in this same window.
    func startOver(trashSecond: Bool) {
        askBeforeStopping(.startOver) { [weak self] in
            guard let self else { return }
            self.checklist?.close()
            self.checklist = nil
            self.editor.startOver(trashSecond: trashSecond)
            self.openChecklist()
        }
    }

    /// Aiko takes everything back and goes. Claude Code may take seconds to answer, so the work
    /// happens off this thread and the page waits with a line; then Aiko quits, whether or not it
    /// managed to put itself in the Bin. keepMemory and keepOffice are the person's answers on the page.
    func deleteAiko(keepMemory: Bool, keepOffice: Bool) {
        guard !deleting else { return }
        askBeforeStopping(.remove) { [weak self] in
            self?.removeEverything(keepMemory: keepMemory, keepOffice: keepOffice)
        }
    }

    private func removeEverything(keepMemory: Bool, keepOffice: Bool) {
        guard !deleting else { return }
        deleting = true
        checklist?.close()
        checklist = nil
        // A download still going would write the model back into the folder being removed.
        ModelDownload.stop()

        Task.detached {
            let outcome = Uninstall.everything(keepMemory: keepMemory, keepOffice: keepOffice)
            await MainActor.run { [weak self] in
                if outcome == .appStays && !ApartHome.on {
                    NSWorkspace.shared.activateFileViewerSelecting([Bundle.main.bundleURL])
                }
                self?.onQuit()
            }
        }
    }

    func showNoteOnFirstEnvironment(_ text: String) {
        pageTurned = true
        page = SettingsNav.firstPage(environments, .macOS, Store.home)
        note = text
    }

    private func newChecklist(at item: ChecklistItem?) -> ChecklistModel {
        let model = ChecklistModel(openFirst: item)
        model.onFinished = { [weak self] note in
            guard let self else { return }
            if self.firstRun {
                self.onFirstRunFinished(note)
                return
            }
            self.checklist = nil
            self.editor.reload()
            self.showNoteOnFirstEnvironment(note)
        }
        model.onAnswerSaved = { [weak self] in self?.editor.reload() }
        model.onOfficeAccepted = { [weak self] in self?.onOfficeAccepted() }
        model.onLanguage = { [weak self] in self?.useLanguage($0) }
        model.steps = firstRun
        // The line of the first run follows every answer, step and word typed.
        checklistWatch = model.objectWillChange.receive(on: DispatchQueue.main).sink { [weak self] _ in
            if self?.firstRun == true { self?.onKeys() }
        }
        return model
    }

    private func onEnvironmentsChanged() {
        environments = editor.current
        plans = [:]
        showSaved()
    }
}
