import AikoKit
import AppKit
import SwiftUI

/// One environment (D-177). The account on the left, as Claude Code knows it. What Aiko calls the
/// environment on the right: its name, its command and the folders bound to it, which are bound and
/// unbound here (D-374, D-398).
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
    /// The bound folder Del unbinds: the first one until another is chosen.
    @State private var picked: String?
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
                columns(environment)
                foldersAndOffice(environment)
                removal(environment)
            }
        }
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

        return HStack(spacing: 10) {
            Control.pageTitle(environment.name)
            if !plan.isEmpty { Chip(text: plan) }
            if isDefault && two { Control.rowNote(Strings.byDefault) }
        }
        .padding(.trailing, 96)
    }

    private var note: some View {
        Reveal(isOpen: !state.note.isEmpty) {
            HStack(alignment: .top, spacing: 8) {
                PathMark(data: PathMark.saved, box: CGSize(width: 10, height: 8), lineWidth: Theme.iconLine, tone: Theme.positive)
                    .padding(.top, 4)
                Text(state.note)
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(Theme.ink)
                    .fixedSize(horizontal: false, vertical: true)
            }
            .padding(.top, 10)
        }
    }

    private func columns(_ environment: AikoEnvironment) -> some View {
        HStack(alignment: .top, spacing: 20) {
            account(environment).frame(maxWidth: .infinity, alignment: .leading)
            names(environment).frame(maxWidth: .infinity, alignment: .leading)
        }
        .padding(.top, 18)
    }

    // ---- the account ----

    private func account(_ environment: AikoEnvironment) -> some View {
        let account = Store.account(in: folder)

        return VStack(alignment: .leading, spacing: 0) {
            Control.sectionLabel(Strings.format(Strings.sectionAccountOf, AgentCatalog.claude.name)).padding(.bottom, 6)

            VStack(alignment: .leading, spacing: 8) {
                HStack(alignment: .firstTextBaseline, spacing: 12) {
                    Control.rowNote(Strings.emailLabel)
                    Text(account.email ?? "—")
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(Theme.ink)
                        .lineLimit(1)
                        .truncationMode(.tail)
                }

                // The state is a sign, as in every row (D-552): [x] signed in, [ ] not yet.
                HStack(spacing: 8) {
                    Control.rowNote(Strings.planLabel)
                    Chip(text: account.planLabel.isEmpty ? "—" : account.planLabel)
                    SignMark(sign: signedIn ? .done : .open, inColumn: false)
                    Control.rowHint(signedIn ? Strings.stateConnected : Strings.stateSignInNeeded)
                }
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 10)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(Theme.blockFill)
            .overlay(
                Rectangle()
                    .strokeBorder(Theme.hairline, lineWidth: Theme.iconLine))

            PageLine {
                Control.rowNote(PageText.shortPath(folder)).padding(.leading, 2)
            } pairs: {
                PagePair(SettingsKeys.signIn(signedIn: signedIn), signIn)
            }
            .padding(.top, 6)

            Reveal(isOpen: opened || notOpened) {
                Control.rowHint(notOpened ? Strings.claudeDidNotOpen : Strings.claudeOpened).padding(.top, 6)
            }

            // Direct mode reads the access token, and on macOS that token lives in the Keychain,
            // which Aiko will not read (AikoKit.SignedIn). A switch that cannot keep its promise is
            // worse than no switch, so here the page says what it means instead of offering it.
            Text(Strings.directMode)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.ink)
                .padding(.top, 14)

            Control.rowHint(Strings.directModeMac).padding(.top, 6)

            // The accounts of the other agents, then the agent of new conversations (D-648, D-649).
            ForEach(AgentCatalog.all.filter { $0.account != nil }, id: \.id) { agent in
                AgentAccountBlock(state: state, agent: agent, environment: environment)
            }
            defaultAgent(environment)
        }
    }

    /// The agent of the conversations that start from a card, a release or a deck. With Claude alone
    /// there is nothing to choose.
    @ViewBuilder
    private func defaultAgent(_ environment: AikoEnvironment) -> some View {
        let agents = environment.agents.compactMap { AgentCatalog.find($0) }
        if agents.count > 1 {
            VStack(alignment: .leading, spacing: 0) {
                Control.sectionLabel(Strings.sectionNewConversations).padding(.bottom, 6)
                PageLine {
                    Control.rowName(Strings.defaultAgentTitle)
                } pairs: {
                    BracketChoice(words: agents.map(\.name), chosen: agents.firstIndex { $0.id == environment.defaultAgent }) { at in
                        guard let at else { return }
                        state.editor.commit(
                            EnvironmentEdits.setDefaultAgent(state.environments, environment.name, agents[at].id),
                            "changed the agent of new conversations")
                    }
                }
                Control.rowHint(Strings.defaultAgentWhat).padding(.top, 2)
            }
            .padding(.top, 20)
        }
    }

    // ---- the name, the command and the bound folders ----

    private func names(_ environment: AikoEnvironment) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            Control.sectionLabel(Strings.nameInAiko).padding(.bottom, 6)
            NameField(text: $state.typedName, size: Theme.textBody, onCommit: state.commitName)
            Reveal(isOpen: state.nameProblem != .none) {
                Text(words(state.nameProblem))
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(Theme.caution)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.top, 5)
            }

            Control.sectionLabel(Strings.sectionCommand).padding(.top, 16).padding(.bottom, 6)
            NameField(text: $state.typedCommand, size: Theme.textBody,
                      onCommit: state.commitCommand)

            if state.suggestion == nil {
                Text(words(state.commandProblem))
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(state.commandProblem == .none ? Theme.muted : Theme.caution)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.top, 5)
            }

            Reveal(isOpen: state.suggestion != nil) {
                VStack(alignment: .trailing, spacing: 6) {
                    Control.rowHint(Strings.cmdKept)
                    if let suggestion = state.suggestion {
                        PagePair(SettingsKeys.rename(suggestion)) {
                            state.typedCommand = suggestion
                            state.commitCommand()
                        }
                    }
                }
                .padding(.top, 5)
            }
        }
    }

    // ---- the bound folders and the Office, side by side (D-491, D-496) ----

    private func foldersAndOffice(_ environment: AikoEnvironment) -> some View {
        let two = state.environments.environments.count > 1
        let isDefault = state.environments.defaultEnvironmentIn(.macOS, Store.home)?.name == environment.name

        return HStack(alignment: .top, spacing: 20) {
            VStack(alignment: .leading, spacing: 0) {
                Control.sectionLabel(Strings.sectionBoundFolders).padding(.bottom, 6)
                folders(environment, two: two, isDefault: isDefault)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            OfficeOfEnvironment(state: state, environment: environment, folder: officeFolder(environment))
                .frame(maxWidth: .infinity, alignment: .leading)
        }
        .padding(.top, 28)
    }

    /// The folders of this environment (D-394, D-398): the Office folder first and pinned (D-496); a
    /// folder of another environment added here moves here and says so, and one switch says which
    /// environment takes every other folder.
    @ViewBuilder
    private func folders(_ environment: AikoEnvironment, two: Bool, isDefault: Bool) -> some View {
        if two {
            Reveal(isOpen: !CommandFolder.isSetUp) {
                needCommands.padding(.bottom, 8)
            }
        }
        if let office = officeFolder(environment) {
            OfficeFolderRow(path: PageText.shortPath(office)).padding(.bottom, 4)
        }
        if two {
            let bound = others(environment)
            let chosen = chosen(of: bound)
            VStack(alignment: .leading, spacing: 4) {
                ForEach(bound, id: \.self) { path in
                    BoundFolderRow(
                        path: path, chosen: path == chosen,
                        from: moved.flatMap { RealClaude.sameFolder($0.folder, path) ? $0.from : nil }) { picked = path }
                }
                if bound.isEmpty && officeFolder(environment) == nil {
                    Control.rowHint(Strings.noneBound).padding(.bottom, 2)
                }
            }

            PagePairs {
                PagePair(SettingsKeys.addFolder) { addFolder(to: environment) }
                if chosen != nil {
                    PagePair(SettingsKeys.unbind) { state.keys.ask(unbind) }
                }
            }
            .frame(maxWidth: .infinity, alignment: .trailing)
            .padding(.top, 8)

            QuestionStrip(question: unbind, words: Strings.settingsUnbindAsk, names: [PageText.pathInText(chosen ?? ""), environment.name]) {
                guard let chosen else { return }
                picked = nil
                state.editor.commit(EnvironmentEdits.unbind(state.environments, chosen), "unbound a folder")
            }

            SwitchRow(title: Strings.defaultForRest, isOn: isDefault) { on in setDefault(environment, on: on) }
                .padding(.top, 14)
        } else {
            Control.rowHint(Strings.format(Strings.foldersOneEnvironment, environment.name))
        }
    }

    /// The first folder is chosen until another one is: Del always has a folder to name.
    private func chosen(of bound: [String]) -> String? {
        bound.first { path in picked.map { RealClaude.sameFolder($0, path) } ?? false } ?? bound.first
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
        VStack(alignment: .trailing, spacing: 6) {
            Text(Strings.foldersNeedCommands)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.ink)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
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
                    let waits = chosen(of: others(environment)) != nil && state.environments.environments.count > 1
                    let pair = SettingsKeys.removeEnvironment
                    PageLine {
                        EmptyView()
                    } pairs: {
                        PagePair(waits ? KeyPair(pair.key, pair.verb, tone: .closed) : pair, askToRemove)
                    }
                    QuestionStrip(question: remove, words: Strings.removeEnvironmentLine, names: [environment.command, environment.name]) {
                        removeNow(environment.name)
                    } extra: {
                        Tick(isOn: toTrash, title: Strings.moveToTrash, under: toTrash ? Strings.trashWhy : nil) { toTrash.toggle() }
                    }
                }
            } else {
                Control.rowHint(Strings.keepClaude)
            }
        }
        .padding(.top, 40)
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

/// One bound folder: its path, raised when chosen; a click chooses it. Under a folder that just came
/// from another environment, a line that says from which.
private struct BoundFolderRow: View {
    let path: String
    let chosen: Bool
    let from: String?
    let pick: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(PageText.shortPath(path))
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Theme.ink)
                .lineLimit(1)
                .truncationMode(.tail)
                .tip(path)
            if let from {
                Control.rowHint(Strings.format(Strings.folderMovedFrom, from))
            }
        }
        .padding(.horizontal, 10)
        .padding(.vertical, 6)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(chosen ? Theme.raised : Theme.softFill)
        .contentShape(Rectangle())
        .onTapGesture(perform: pick)
    }
}
