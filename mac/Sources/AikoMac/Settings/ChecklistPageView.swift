import AikoKit
import AppKit
import SwiftUI

/// The environment checklist (D-165). In the settings it is a page (D-177, D-374): every item under
/// its header, the open one unfolded with its answers as pairs at its blocks. On the first run one item
/// is the page (D-616): its name is the head, the list of steps stands in the place of the menu and the
/// answers in the keys line, so the page itself has no button. Which item is ready, blocked or done is
/// decided in AikoKit.WizardChecklist, and where it sits in AikoKit.ChecklistLayout.
///
/// The twin of Settings/ChecklistPage.xaml(.cs).
struct ChecklistPageView: View {
    @ObservedObject var state: SettingsState
    @ObservedObject var model: ChecklistModel

    /// One item at a time, as the first run in the window shows it (D-391).
    var steps = false

    /// The height the window has for the page.
    @Environment(\.pageRoom) private var room
    @State private var underMass: CGFloat = 0

    @FocusState private var namingNew: Bool

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if steps { firstRun } else { page }
        }
        .onAppear {
            if let opened = model.opened { model.open(opened) }
            model.lookAtAgents()
            showOpened()
        }
        .onChange(of: model.opened) { showOpened() }
        .onDisappear {
            if !steps { model.stopWaiting() }
            model.stopLookingAtAgents()
        }
    }

    /// In the settings the items stand under each other: the open one comes into sight, as it may be
    /// the question the page was opened for.
    private func showOpened() {
        guard !steps, let opened = model.opened else { return }
        state.keys.toShow.send(opened)
    }

    // ---- the first run ----

    @ViewBuilder
    private var firstRun: some View {
        if let opened = model.opened {
            HStack(spacing: 12) {
                QuietHint(Strings.checklistWindowLanguage).fixedSize()
                BracketChoice(words: [Strings.languageRussian, Strings.languageEnglish], chosen: ChecklistModel.languageNow) { at in
                    if let at { model.pickLanguage(ChecklistModel.languages[at]) }
                }
            }
            .padding(.bottom, 20)

            // What Aiko is and what an environment is stands over the steps that start with nothing.
            if opened == .install || opened == .firstAccount { welcome }

            StepHead(model: model, title: ChecklistLayout.title(opened))
            QuietHint(model.note(of: opened)).padding(.top, 4)
            panel(for: opened).padding(.top, 10)
        } else {
            LastPageMass(model: model, height: massHeight)
            VStack(alignment: .leading, spacing: 0) {
                StartAction(pair: ChecklistKeys.start(office: model.officeWanted == true)) { model.finish() }
                    .padding(.vertical, 20)
                done
            }
            .onGeometryChange(for: CGFloat.self, of: \.size.height) { underMass = $0 }
        }
    }

    /// The mass has its full height when the whole last page fits with it. In a lower window it is only as
    /// high as its words, and the one action of the page stays in sight.
    private var massHeight: CGFloat? {
        underMass + Mass.fullHeight <= room ? Mass.fullHeight : nil
    }

    // ---- the page of the settings ----

    @ViewBuilder
    private var page: some View {
        welcome

        // The counter sits left of the "Saved" mark the window keeps in the top right corner.
        HStack(spacing: 12) {
            Control.pageTitle(Strings.checklistTitle)
            Control.rowNote(Strings.format(Strings.checklistCount, model.progress.done, model.progress.total))
        }
        .padding(.trailing, 96)
        .padding(.bottom, 14)

        ForEach(ChecklistLayout.order, id: \.self) { item in
            if let label = ChecklistLayout.labelAbove(item) {
                Control.sectionLabel(label).padding(.top, 8).padding(.bottom, 6)
            }
            ChecklistRowView(
                title: ChecklistLayout.title(item),
                status: ChecklistLayout.status(item, model.state(of: item), model.words),
                state: model.state(of: item),
                isOpen: model.opened == item,
                press: { model.toggle(item) }) {
                    panel(for: item)
                }
                .id(item)
        }

        // What happens next, shown once every item has an answer.
        Reveal(isOpen: model.canFinish) { done.padding(.top, 14) }
    }

    /// One line on what Aiko is and what an environment is, before the first word about either (D-421).
    private var welcome: some View {
        Control.rowName(Strings.wizardWelcome)
            .fixedSize(horizontal: false, vertical: true)
            .padding(.trailing, 96)
            .padding(.bottom, 14)
    }

    /// Where Aiko will be after Finish, and what Finish is about to change, so nothing happens behind
    /// the person's back (D-421).
    private var done: some View {
        VStack(alignment: .leading, spacing: 0) {
            PageLine {
                Control.rowName(model.island ? Strings.wizardDoneWindowIsland : Strings.wizardDoneTray)
                    .fixedSize(horizontal: false, vertical: true)
            } pairs: {
                if !steps {
                    let finish = ChecklistKeys.answer(Strings.finish)
                    PagePair(KeyPair(finish.key, finish.verb, tone: .ready)) { model.finish() }
                }
            }
            if !model.island {
                Control.rowHint(Strings.wizardDoneMenuBarRoom).padding(.top, 8)
            }
            let summary = model.summary
            if !summary.isEmpty {
                Control.sectionLabel(steps ? Strings.checklistFirst : Strings.wizardSummaryTitle).padding(.top, 14).padding(.bottom, 6)
                ForEach(summary, id: \.self) { line in
                    note(line).padding(.bottom, 2)
                }
            }
        }
    }

    // ---- the items ----

    @ViewBuilder
    private func panel(for item: ChecklistItem) -> some View {
        switch item {
        case .install: install
        case .firstAccount: firstAccount
        case .secondEnvironment: secondEnvironment
        case .projectFolders: folders
        case .access: access
        case .commands: commands
        case .meetAiko: meetAiko
        case .office: office
        case .privacy: privacy
        case .place: place
        }
    }

    /// The words of an item with its answers at the right, in the settings. On the first run the blocks
    /// have none: one place for the actions, the line at the bottom, as on every screen.
    private func lead<Words: View>(_ answers: [KeyAction], @ViewBuilder _ words: @escaping () -> Words) -> some View {
        PageLine(left: words) {
            if !steps {
                ForEach(Array(answers.enumerated()), id: \.offset) { _, answer in
                    PagePair(answer.pair, answer.run)
                }
            }
        }
    }

    private func lead(_ item: ChecklistItem, _ words: String) -> some View {
        lead(model.answers(of: item)) { Control.rowHint(words) }
    }

    /// A small line that wraps.
    private func note(_ text: String) -> some View {
        Control.rowNote(text)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
    }

    // ---- Claude Code itself ----

    @ViewBuilder
    private var install: some View {
        if model.claudeInstalled {
            Control.rowHint(Strings.installFound)
        } else {
            VStack(alignment: .leading, spacing: 0) {
                // Enter runs the official command in Terminal; the copy is for whoever wants to run it
                // in a terminal of their own (D-421).
                lead(.install, Strings.installLeadSessions)
                Control.rowHint(Strings.format(Strings.installHowButtonMac, ChecklistModel.installCommand)).padding(.top, 10)
                Control.rowName(Strings.waitInstall).padding(.top, 8)
            }
        }
    }

    // ---- environment 1 ----

    /// The accounts (AIKO-721): Claude Code, which Aiko needs, and once it is signed in, the agents beside
    /// it, which can wait, and the name of the environment. On the first run the pairs stand in the keys
    /// line.
    private var firstAccount: some View {
        VStack(alignment: .leading, spacing: 0) {
            Control.rowHint(Strings.env1Lead)

            AccountFrame(
                agent: AgentCatalog.claude, rows: model.claudeRows, said: model.claudeSaid,
                tone: model.claudeOpened == nil ? Theme.quietText : model.claudeOpened == true ? Theme.muted : Theme.caution,
                offers: !steps && !model.firstSignedIn
            ) {
                if !steps {
                    ForEach(Array(model.answers(of: .firstAccount).enumerated()), id: \.offset) { _, answer in
                        PagePair(answer.pair, answer.run)
                    }
                }
            }
            .padding(.top, Theme.space20)

            if model.firstSignedIn {
                ForEach(model.agents, id: \.agent.id) { account in
                    AgentAccountBlock(account: account, folder: account.folder, keys: steps ? nil : state.keys)
                }
                Control.sectionLabel(Strings.nameInAiko).padding(.top, 14).padding(.bottom, 4)
                NameField(text: $model.firstName, onCommit: model.fillCommandFields)
            }
        }
    }

    // ---- environment 2 ----

    private var secondEnvironment: some View {
        let answers = model.answers(of: .secondEnvironment)

        return VStack(alignment: .leading, spacing: 0) {
            Control.rowHint(model.candidates.isEmpty ? Strings.env2LeadNew : Strings.env2LeadFound)

            VStack(alignment: .leading, spacing: 0) {
                ForEach(model.candidates, id: \.fullPath) { folder in
                    ChoiceLine(
                        name: model.suggestedName(for: folder), facts: facts(of: folder),
                        chosen: !model.creating && (model.secondFolder.map { RealClaude.sameFolder($0, folder.fullPath) } ?? false)) {
                            model.choose(second: folder.fullPath, named: model.suggestedName(for: folder))
                            model.moveOn()
                        }
                }
                ChoiceLine(name: Strings.createNew, chosen: model.creating) { model.startCreating() }
            }
            .padding(.top, 10)

            Reveal(isOpen: model.creating) {
                VStack(alignment: .leading, spacing: 0) {
                    // «Create and sign in» stands at the name of the new environment.
                    lead(model.creating ? Array(answers.prefix(1)) : []) {
                        NameField(text: $model.newName, placeholder: Strings.nameExample).focused($namingNew)
                    }
                    Control.rowNote(model.newFolderNote).padding(.top, 4)
                }
                .padding(.top, 10)
            }
            .onChange(of: model.newNameAsked) { DispatchQueue.main.async { namingNew = true } }

            if let problem = model.secondProblem {
                Control.rowHint(problem).padding(.top, 10)
            } else if model.secondWaiting {
                Control.rowHint(Strings.loginHow).padding(.top, 10)
            }

            if model.secondFolder != nil {
                Control.sectionLabel(Strings.nameInAiko).padding(.top, 10).padding(.bottom, 4)
                NameField(text: $model.secondName, onCommit: model.fillCommandFields)
            }

            lead(Array(answers.dropFirst())) { note(Strings.env2Later) }.padding(.top, 12)
        }
    }

    private func facts(of folder: ClaudeFolder) -> String {
        var facts = [folder.folderName]
        let plan = Store.account(in: folder.fullPath).planLabel
        if !plan.isEmpty { facts.append(plan) }

        if let used = folder.lastUsed, Date().timeIntervalSince(used) > EnvironmentScan.recentlyUsed {
            let when = DateFormatter()
            when.dateFormat = "d MMMM"
            when.locale = Locale(identifier: Strings.language == .russian ? "ru" : "en")
            facts.append(Strings.format(Strings.lastSession, when.string(from: used)))
        }

        return facts.joined(separator: " · ")
    }

    // ---- project folders ----

    private var folders: some View {
        VStack(alignment: .leading, spacing: 0) {
            lead(.projectFolders, Strings.format(Strings.foldersLead, model.secondNameText))

            VStack(spacing: 6) {
                ForEach(model.projectFolders, id: \.self) { path in
                    HStack(spacing: 12) {
                        Control.rowNote(PageText.shortPath(path)).lineLimit(1).truncationMode(.tail)
                        Spacer(minLength: 0)
                        // The Office folder is bound for good, as on the page of the environment (D-496).
                        if OfficeFolders.isOffice(model.existing, path) {
                            Chip(text: Strings.office)
                        } else {
                            BracketWord(word: ChecklistKeys.verb(Strings.remove), chosen: false) {
                                model.projectFolders.removeAll { $0 == path }
                            }
                        }
                    }
                }
            }
            .padding(.top, 10)

            if model.projectFolders.isEmpty { note(Strings.noBinds) }

            // The same switch as on the page of the environment (D-421): on, every other folder opens in
            // environment 2.
            SwitchRow(title: Strings.defaultForRest, isOn: model.defaultIndex == 1) { model.defaultIndex = $0 ? 1 : 0 }
                .padding(.top, 14)

            if !model.explicitWins.isEmpty {
                Control.rowHint(model.explicitWins).padding(.top, 10)
            }
        }
    }

    // ---- access ----

    private var access: some View {
        VStack(alignment: .leading, spacing: 0) {
            lead(.access, Strings.wizardAccessExplain)
            // The name of the line stands in the gap of its frame.
            TitledFrame {
                Control.sectionLabel(Strings.wizardTheLine)
            } content: {
                Text(model.accessLine)
                    .font(Theme.mono(Theme.textTiny))
                    .foregroundStyle(Theme.ink)
                    .textSelection(.enabled)
                    .fixedSize(horizontal: false, vertical: true)
            }
            .fixedSize(horizontal: false, vertical: true)
            .padding(.top, 12)
            Control.sectionLabel(Strings.wizardTheFiles).padding(.top, 16).padding(.bottom, 6)
            ForEach(model.filesToChange, id: \.self) { path in
                Control.rowNote(path).padding(.bottom, 4)
            }
            Control.rowHint(Strings.wizardBackupNote).padding(.top, 8)

            if let result = model.accessResult {
                Control.rowHint(result).padding(.top, 8)
            }
        }
    }

    // ---- commands ----

    private var commands: some View {
        VStack(alignment: .leading, spacing: 0) {
            lead(.commands, Strings.cmdLeadMac)

            ForEach(0..<model.commandCount, id: \.self) { index in
                commandField(index)
            }

            // The consent before Aiko touches the shell profile, the same shape as the settings.json
            // consent above: the exact line, the exact file, and what putting Aiko away would undo.
            Control.sectionLabel(Strings.pathLineMac).padding(.top, 14).padding(.bottom, 6)
            CodeBlock(text: CommandFolder.exportLine)
            Control.sectionLabel(Strings.wizardTheFiles).padding(.top, 16).padding(.bottom, 6)
            Control.rowNote(PageText.shortPath(CommandFolder.profilePath))
            Control.rowHint(Strings.pathNoteMac).padding(.top, 12)
        }
    }

    private func commandField(_ index: Int) -> some View {
        let names = [model.firstNameText, model.secondNameText]
        let problem = model.problem(index)

        return VStack(alignment: .leading, spacing: 4) {
            Control.sectionLabel(Strings.format(Strings.cmdFor, names[index])).padding(.top, 12)

            NameField(text: Binding(get: { model.commandText[index] }, set: {
                model.commandText[index] = $0
                model.commandTyped(index)
            }))

            HStack(alignment: .top, spacing: 16) {
                Text(words(problem, followsTheName: model.followsTheName(index)))
                    .font(Theme.mono(Theme.textTiny))
                    .foregroundStyle(problem == .none ? Theme.muted : Theme.caution)
                    .fixedSize(horizontal: false, vertical: true)
                Spacer(minLength: 0)
                if !model.followsTheName(index) {
                    BracketWord(word: ChecklistKeys.verb(Strings.cmdByName), chosen: false) { model.useTheName(index) }
                }
            }
        }
    }

    private func words(_ problem: CommandProblem, followsTheName: Bool) -> String {
        switch problem {
        case .none: return followsTheName ? Strings.cmdFollows : Strings.cmdOwn
        case .empty: return Strings.cmdEmpty
        case .tooLong: return Strings.cmdTooLong
        case .badCharacters: return Strings.cmdBadCharacters
        case .reserved: return Strings.cmdReserved
        case .taken: return Strings.cmdTaken
        }
    }

    // ---- meet Aiko ----

    /// Optional: the persona can wait, and the personality page has everything else about it. Where she
    /// speaks is a choice once the second environment is signed in.
    private var meetAiko: some View {
        HStack(alignment: .top, spacing: 12) {
            ChibiFace(size: 44, face: model.face)
                .task(id: model.turn) { model.greet() }
            VStack(alignment: .leading, spacing: 8) {
                lead(.meetAiko, Strings.meetAikoLead)
                if model.secondSignedIn {
                    BracketChoice(words: [model.firstNameText, model.secondNameText], chosen: model.meetSecond ? 1 : 0) { at in
                        if let at { model.pickMeet(second: at == 1) }
                    }
                }
                note(Strings.meetAikoSettings)
            }
        }
    }

    // ---- the Office ----

    private var office: some View {
        VStack(alignment: .leading, spacing: 0) {
            lead(.office, Strings.officeStepLead)
            note(Strings.format(Strings.officeStepFolders, model.officeFolders)).padding(.top, 8)
        }
    }

    // ---- statistics ----

    /// Consent, so it needs a real answer rather than a default. The list of fields is shown with the
    /// answers: agreeing to "statistics" without seeing them is not agreeing.
    private var privacy: some View {
        VStack(alignment: .leading, spacing: 0) {
            lead(.privacy, Strings.wizardStatsWhat)
            PrivacyLedger(muted: false, small: true).padding(.top, 10)
            Control.sectionLabel(Strings.sectionNeverSent).padding(.top, 14).padding(.bottom, 6)
            Control.rowHint(Strings.neverSentWhat)
            Control.rowHint(Strings.wizardStatsLater).padding(.top, 6)
        }
    }

    // ---- where Aiko shows ----

    /// The menu bar item is the default here and the island is the equal second choice (D-250).
    private var place: some View {
        VStack(alignment: .leading, spacing: 0) {
            BracketChoice(words: [Strings.placeMenuBar, Strings.placeIsland], chosen: model.island ? 1 : 0) { at in
                if let at { model.island = at == 1 }
            }

            SwitchRow(title: Strings.startAtLogin, isOn: model.runAtStartup) { model.runAtStartup = $0 }
                .padding(.top, 14)

            SwitchRow(title: Strings.checkUpdatesToggle, isOn: model.checkUpdates, under: model.updatesWhat) {
                model.checkUpdates = $0
            }
            .padding(.top, 10)
        }
    }
}

/// The name of the open step as the head of the page. It is set letter by letter when another step opens.
private struct StepHead: View {
    @ObservedObject var model: ChecklistModel
    let title: String

    @State private var share = 1.0
    @State private var tween = Tween()

    var body: some View {
        Head(text: SpiceFrames.typed(title, model.startsArrival ? 0 : share), small: true)
            .accessibilityLabel(title)
            .task(id: model.turn) {
                if model.takeArrival() { tween.run(Motion.screen, nil) { share = $0 } }
            }
    }
}

/// The crimson mass of the last page, the only one of the first run. It opens from its left edge when
/// the person comes to the page.
private struct LastPageMass: View {
    @ObservedObject var model: ChecklistModel
    let height: CGFloat?

    @State private var open = 1.0
    @State private var tween = Tween()

    var body: some View {
        Mass(head: Head(text: Strings.checklistAllSet, small: true), height: height, open: model.startsArrival ? 0 : open)
            .task(id: model.turn) {
                guard model.takeArrival() else { return }
                tween.run(Motion.screen, nil) { share in
                    open = SpiceFrames.frame(share, of: SpiceFrames.cut.count).map { SpiceFrames.cut[$0] } ?? 1
                }
            }
    }
}

/// The sign of an item. A tick that is earned lands with a snap: shifted, on a plate of Ink.
struct ItemSign: View {
    let state: ItemState

    @State private var frame: Int?
    @State private var tween = Tween()

    var body: some View {
        // The stack is there without a sign too, so an item that goes from locked to done lands as well.
        ZStack {
            if let sign = ChecklistKeys.signOf(state) {
                let shifted = SpiceFrames.isShifted(frame, of: Int(Theme.snapFrames))
                SignMark(sign: sign, tone: shifted ? Theme.background : nil)
                    .background(shifted ? Theme.ink : .clear)
                    .offset(x: shifted ? -Theme.shift : 0)
            }
        }
        .onChange(of: state) { _, now in
            guard now == .done else { return }
            tween.run(Motion.screen, nil) { frame = SpiceFrames.frame($0, of: Int(Theme.snapFrames)) }
        }
    }
}

private struct PageRoomKey: EnvironmentKey {
    static let defaultValue = CGFloat.infinity
}

extension EnvironmentValues {
    /// The height the settings window has for a page without scrolling.
    var pageRoom: CGFloat {
        get { self[PageRoomKey.self] }
        set { self[PageRoomKey.self] = newValue }
    }
}

/// The last page of the first run: the one thing left to do, in a frame of Ink in the middle of the page
/// and not only in the line at the bottom (D-616).
private struct StartAction: View {
    let pair: KeyPair
    let run: () -> Void

    @State private var hovering = false

    var body: some View {
        HStack(spacing: Theme.keysKeyGap * 2) {
            Text(pair.key).foregroundStyle(Theme.muted)
            Text(pair.verb).foregroundStyle(Theme.ink)
        }
        .font(Theme.mono(Theme.textTitle, weight: .medium))
        .fixedSize()
        .padding(.horizontal, 20)
        .padding(.vertical, 12)
        .lit(hovering)
        .background(Theme.background)
        .hairlineFrame(Theme.ink)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture(perform: run)
    }
}

/// A line of a list to choose from, as the second environment: the chosen one in brackets, a quiet line
/// of facts under it.
private struct ChoiceLine: View {
    let name: String
    var facts: String?
    let chosen: Bool
    let pick: () -> Void

    @State private var hovering = false

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(BracketChoice.bracketed(name, chosen))
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(chosen || hovering ? Theme.ink : Theme.muted)
            if let facts {
                Text(facts)
                    .font(Theme.mono(Theme.textTiny))
                    .foregroundStyle(Theme.quietText)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.leading, chosen ? 8 : 0)
            }
        }
        .padding(.vertical, 4)
        .frame(maxWidth: .infinity, alignment: .leading)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 && !chosen }
        .onTapGesture { if !chosen { pick() } }
    }
}

/// One item of the checklist in the settings: a header that says what it is and how far along, and a
/// body that unfolds under it. The twin of ChecklistRow.cs.
struct ChecklistRowView<Content: View>: View {
    let title: String
    let status: String
    let state: ItemState
    let isOpen: Bool
    let press: () -> Void
    @ViewBuilder let content: () -> Content

    @State private var hovering = false

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            header
            Reveal(isOpen: isOpen) {
                content().padding(.leading, 26).padding(.top, 10).padding(.bottom, 2)
            }
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 10)
        .hairlineFrame()
        .opacity(state == .locked ? Theme.offOpacity : 1)
        .padding(.bottom, 6)
    }

    private var header: some View {
        HStack(spacing: 0) {
            ItemSign(state: state)

            Text(title)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.ink)
                .lineLimit(1)
                .truncationMode(.tail)
                .padding(.leading, 10)
                .padding(.trailing, 8)

            Spacer(minLength: 8)

            Text(status)
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Lit(Theme.muted))
                .lineLimit(1)

            PathMark(data: PathMark.chevron, box: CGSize(width: 8, height: 5))
                .rotationEffect(.degrees(isOpen ? 180 : 0))
                .animation(Motion.curve(Motion.standard, Motion.screen), value: isOpen)
                .padding(.leading, 10)
        }
        .frame(minHeight: 22)
        .lit(hovering && state != .locked)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture { if state != .locked { press() } }
    }
}
