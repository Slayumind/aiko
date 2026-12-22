import AikoKit
import AppKit
import SwiftUI

/// One environment (D-177), in one column. First its accounts: Claude Code and the agents beside it.
/// Then what Aiko calls it, the folders bound to it, its Office, and its removal at the end.
///
/// The twin of Settings/EnvironmentPage.xaml(.cs).
struct EnvironmentPageView: View {
    @ObservedObject var state: SettingsState
    let folder: String

    @State private var opened = false
    /// Claude Code did not open: the line under the button says so instead.
    @State private var notOpened = false
    @StateObject private var unbind = SettingsQuestion(Strings.settingsKeyRemoveBinding)
    @StateObject private var remove = SettingsQuestion(Strings.settingsKeyRemoveEnvironment)
    @State private var toTrash = false
    /// The bound folder Del unbinds. None until one is chosen, and then Del asks about the environment.
    @State private var picked: String?
    /// The last bound folder has just left the list. A Del pressed once more was meant for a folder, so
    /// it asks nothing until the person goes to something else.
    @State private var emptied = false
    @State private var waiter: Waiter?
    @State private var signedIn = false

    /// A folder that just came from another environment, and the name of that environment.
    @State private var moved: (folder: String, from: String)?

    private var environment: AikoEnvironment? {
        state.environments.environments.first { $0.holds(folder) }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let environment {
                title(environment)
                note
                account(environment)
                defaultAgent(environment)
                names(environment)
                Control.blockLabel(Strings.sectionBoundFolders)
                folders(environment)
                OfficeOfEnvironment(state: state, environment: environment, folder: officeFolder(environment))
                removal(environment)
            }
        }
        .onReceive(state.keys.wentOn) { if emptied { emptied = false } }
        // The press of the mouse and not its release: the hold on the question ends with a release.
        .simultaneousGesture(DragGesture(minimumDistance: 0).onChanged { press in
            if emptied, press.translation == .zero { emptied = false }
        })
        .onAppear(perform: fill)
        .onDisappear {
            // The typed name and command are applied by the state, which outlives this view: Esc
            // has to keep them, and by then the view is already gone.
            waiter?.stop()
        }
    }

    // ---- the top ----

    private func title(_ environment: AikoEnvironment) -> some View {
        let plan = state.plan(of: folder)
        let isDefault = state.environments.defaultEnvironmentIn(.macOS, Store.home)?.name == environment.name
        let two = state.environments.environments.count > 1

        return StageTop {
            PageHead(title: environment.name)
            QuietHint([plan, isDefault && two ? Strings.byDefault : ""].filter { !$0.isEmpty }.joined(separator: " · "))
                .stageTop(.grow)
        }
    }

    private var note: some View {
        Reveal(isOpen: !state.note.isEmpty) {
            QuietHint(state.note, tone: Theme.positive).padding(.top, Theme.space10)
        }
    }

    // ---- the account ----

    private func account(_ environment: AikoEnvironment) -> some View {
        let account = Store.account(in: folder)

        return VStack(alignment: .leading, spacing: 0) {
            AccountFrame(
                caption: Strings.format(Strings.sectionAccountOf, AgentCatalog.claude.name),
                rows: [
                    AccountRow(name: Strings.emailLabel, value: account.email ?? "—"),
                    AccountRow(name: Strings.planLabel, value: account.planLabel.isEmpty ? "—" : account.planLabel),
                    AccountRow(name: Strings.accountStateLabel, value: signedIn ? Strings.stateConnected : Strings.stateSignInNeeded, signedIn: signedIn),
                    AccountRow(name: Strings.accountFolderLabel, value: PageText.shortPath(folder)),
                ],
                said: notOpened ? Strings.claudeDidNotOpen : opened ? Strings.claudeOpened : "",
                tone: notOpened ? Theme.caution : Theme.muted
            ) {
                PagePair(SettingsKeys.signIn(signedIn: signedIn), signIn)
            }
            .padding(.top, 28)

            // The accounts of the other agents (D-648, D-649).
            ForEach(AgentCatalog.all.filter { $0.account != nil }, id: \.id) { agent in
                AgentAccountBlock(state: state, agent: agent, environment: environment)
            }

            // Direct mode reads the access token, and on macOS that token lives in the Keychain,
            // which Aiko will not read (AikoKit.SignedIn). A switch that cannot keep its promise is
            // worse than no switch, so here the page says what it means instead of offering it.
            Text(Strings.directMode)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.muted)
                .padding(.top, Theme.space20)
            QuietHint(Strings.directModeMac).padding(.top, Theme.space2)
        }
    }

    /// The agent of the conversations that start from a card, a release or a deck. With Claude alone
    /// there is nothing to choose.
    @ViewBuilder
    private func defaultAgent(_ environment: AikoEnvironment) -> some View {
        let agents = environment.agents.compactMap { AgentCatalog.find($0) }
        if agents.count > 1 {
            VStack(alignment: .leading, spacing: 0) {
                Control.blockLabel(Strings.sectionNewConversations)
                Control.rowName(Strings.defaultAgentTitle)
                BracketChoice(words: agents.map(\.name), chosen: agents.firstIndex { $0.id == environment.defaultAgent }) { at in
                    guard let at else { return }
                    state.editor.commit(
                        EnvironmentEdits.setDefaultAgent(state.environments, environment.name, agents[at].id),
                        "changed the agent of new conversations")
                }
                .padding(.top, Theme.space4)
                QuietHint(Strings.defaultAgentWhat).padding(.top, Theme.space4)
            }
        }
    }

    // ---- the name, the command and the bound folders ----

    private func names(_ environment: AikoEnvironment) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            FieldPair {
                VStack(alignment: .leading, spacing: 0) {
                    Control.blockLabel(Strings.nameInAiko)
                    NameField(text: $state.typedName, onCommit: state.commitName)
                        .accessibilityLabel(Strings.nameInAiko)
                    Reveal(isOpen: state.nameProblem != .none) {
                        QuietHint(words(state.nameProblem), tone: Theme.caution).padding(.top, Theme.space4)
                    }
                }
                VStack(alignment: .leading, spacing: 0) {
                    Control.blockLabel(Strings.sectionCommand)
                    NameField(text: $state.typedCommand, onCommit: state.commitCommand)
                        .accessibilityLabel(Strings.sectionCommand)
                    if state.suggestion == nil {
                        QuietHint(words(state.commandProblem), tone: state.commandProblem == .none ? Theme.quietText : Theme.caution)
                            .padding(.top, Theme.space4)
                    }
                }
            }

            Reveal(isOpen: state.suggestion != nil) {
                PageLine {
                    QuietHint(Strings.cmdKept)
                } pairs: {
                    if let suggestion = state.suggestion {
                        PagePair(SettingsKeys.rename(suggestion)) {
                            state.typedCommand = suggestion
                            state.commitCommand()
                        }
                    }
                }
                .padding(.top, Theme.space8)
            }
        }
    }

    // ---- the bound folders ----

    /// The folders of this environment (D-394, D-398): the Office folder first and pinned (D-496); a
    /// folder of another environment added here moves here and says so, and one switch says which
    /// environment takes every other folder.
    @ViewBuilder
    private func folders(_ environment: AikoEnvironment) -> some View {
        let two = state.environments.environments.count > 1
        let isDefault = state.environments.defaultEnvironmentIn(.macOS, Store.home)?.name == environment.name
        if two {
            Reveal(isOpen: !CommandFolder.isSetUp) {
                needCommands.padding(.bottom, Theme.space10)
            }
        }
        if let office = officeFolder(environment) {
            EdgeRow(words: PageText.shortPath(office), aside: Strings.office).tip(Strings.officeSettingsPinnedTip)
        }
        if two {
            let bound = others(environment)
            let chosen = chosen(of: bound)
            ForEach(bound, id: \.self) { path in
                EdgeRow(
                    words: PageText.shortPath(path),
                    under: moved.flatMap { RealClaude.sameFolder($0.folder, path) ? Strings.format(Strings.folderMovedFrom, $0.from) : nil },
                    chosen: path == chosen
                ) {
                    state.keys.cancel()
                    picked = path == chosen ? nil : path
                }
                .tip(path)
            }
            if bound.isEmpty { QuietHint(Strings.noneBound) }

            PagePairs {
                PagePair(SettingsKeys.addFolder) { addFolder(to: environment) }
                if chosen != nil {
                    PagePair(SettingsKeys.unbind) { state.keys.ask(unbind) }
                }
            }
            .padding(.top, Theme.space4)

            QuestionStrip(question: unbind, words: Strings.settingsUnbindAsk, names: [PageText.pathInText(chosen ?? ""), environment.name]) {
                guard let chosen, let at = bound.firstIndex(of: chosen) else { return }
                // The next folder is chosen, or the one before the last: a Del pressed once more asks
                // about a folder again and never about the whole environment.
                let left = bound.filter { $0 != chosen }
                picked = left.isEmpty ? nil : left[min(at, left.count - 1)]
                emptied = left.isEmpty
                state.editor.commit(EnvironmentEdits.unbind(state.environments, chosen), "unbound a folder")
            }

            SwitchRow(title: Strings.defaultForRest, isOn: isDefault, size: Theme.textBody) { on in setDefault(environment, on: on) }
                .padding(.vertical, Theme.space4)
        } else {
            QuietHint(Strings.format(Strings.foldersOneEnvironment, environment.name))
        }
    }

    private func chosen(of bound: [String]) -> String? {
        picked.flatMap { picked in bound.first { RealClaude.sameFolder($0, picked) } }
    }

    /// The Office folder of the environment, or the copy a self test shows instead.
    private func officeFolder(_ environment: AikoEnvironment) -> String? {
        EnvironmentOfficeBlock.folderForCheck ?? environment.officeFolder
    }

    /// The bound folders other than the Office folder, by name.
    private func others(_ environment: AikoEnvironment) -> [String] {
        environment.projectFolders
            .filter { folder in officeFolder(environment).map { !RealClaude.sameFolder(folder, $0) } ?? true }
            .sorted { $0.caseInsensitiveCompare($1) == .orderedAscending }
    }

    private var needCommands: some View {
        PageLine {
            Control.rowHint(Strings.foldersNeedCommands)
        } pairs: {
            PagePair(SettingsKeys.setUpCommands) { state.openChecklist(at: .commands) }
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 10)
        .cautionBox()
    }

    /// Binds the folder here. A folder of another environment moves here, and its row says from where.
    private func addFolder(to environment: AikoEnvironment) {
        guard let picked = FolderPicker.pick(title: Strings.pickProject),
              !environment.projectFolders.contains(where: { RealClaude.sameFolder($0, picked) }) else { return }

        let from = EnvironmentEdits.bindings(state.environments)
            .first { RealClaude.sameFolder($0.folder, picked) }?.environment
        moved = from.map { (folder: picked, from: $0) }
        state.editor.commit(
            EnvironmentEdits.bind(state.environments, picked, environment.name),
            from == nil ? "bound a folder" : "moved a folder to another environment")
    }

    /// On: every folder that is not bound runs here. Off: it runs in the other environment.
    private func setDefault(_ environment: AikoEnvironment, on: Bool) {
        let target = on ? environment.name : state.environments.environments.first { $0.name != environment.name }?.name
        if let target {
            state.editor.commit(EnvironmentEdits.setDefault(state.environments, target), "changed the default environment")
        }
    }

    // ---- what cannot be undone stands last, red, and asks under its own line (D-558) ----

    @ViewBuilder
    private func removal(_ environment: AikoEnvironment) -> some View {
        Group {
            if EnvironmentEdits.canRemove(.macOS, state.environments, environment.name, Store.home) {
                VStack(alignment: .leading, spacing: 0) {
                    // While a folder is chosen Del unbinds it, and the removal waits (D-567).
                    let waits = emptied || (chosen(of: others(environment)) != nil && state.environments.environments.count > 1)
                    let pair = SettingsKeys.removeEnvironment
                    PageLine {
                        QuietHint(Strings.removeEnvironmentWhatMac)
                    } pairs: {
                        PagePair(waits ? KeyPair(pair.key, pair.verb, tone: .closed) : pair, askToRemove)
                    }
                    QuestionStrip(question: remove, words: Strings.removeEnvironmentLine, names: [environment.command, environment.name]) {
                        removeNow(environment.name)
                    } extra: {
                        Tick(isOn: toTrash, title: Strings.moveToTrash, under: Strings.trashWhy) { toTrash.toggle() }
                    }
                }
            } else {
                QuietHint(Strings.keepClaude)
            }
        }
        .padding(.top, 28)
    }

    private func askToRemove() {
        toTrash = false
        state.keys.ask(remove)
    }

    // ---- what the page does ----

    private func fill() {
        state.startEditing(folder)
        signedIn = Store.isSignedIn(folder)
    }

    private func signIn() {
        guard ClaudeLauncher.open(configFolder: folder, workingDirectory: Store.home) else {
            notOpened = true
            return
        }
        notOpened = false
        opened = true

        // The sign turns to [x] by itself once the sign-in is done in the browser.
        if !signedIn {
            waiter?.stop()
            waiter = Waiter.forSignIn(folder) { fill() }
        }
    }

    private func removeNow(_ name: String) {
        waiter?.stop()
        state.stopEditing()
        let toTrash = toTrash
        let state = state
        state.askBeforeRemovingEnvironment(name) {
            let trashed = state.editor.remove(name, toTrash: toTrash)
            state.showNoteOnFirstEnvironment(
                Strings.format(trashed ? Strings.environmentRemovedToTrash : Strings.environmentRemoved, name))
        }
    }

    private func words(_ problem: NameProblem) -> String {
        switch problem {
        case .empty: return Strings.nameEmpty
        case .tooLong: return Strings.nameTooLong
        case .taken: return Strings.nameTaken
        case .none: return ""
        }
    }

    private func words(_ problem: CommandProblem) -> String {
        switch problem {
        case .none: return Strings.cmdShellsMac
        case .empty: return Strings.cmdEmpty
        case .tooLong: return Strings.cmdTooLong
        case .badCharacters: return Strings.cmdBadCharacters
        case .reserved: return Strings.cmdReserved
        case .taken: return Strings.cmdTaken
        }
    }
}
