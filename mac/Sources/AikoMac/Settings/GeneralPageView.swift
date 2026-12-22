import AikoKit
import AppKit
import SwiftUI

/// Everything that is not about one environment: where Aiko lives, startup, language, access.
/// The twin of Settings/GeneralPage.xaml(.cs).
struct GeneralPageView: View {
    @ObservedObject var state: SettingsState

    @State private var startsAtLogin = LoginItem.isEnabled()
    @State private var downloadUrl = UpdateRun.releasesPage
    /// The version the site named, kept for the line shown while it downloads.
    @State private var newerVersion: String?

    /// Where the update line stands, and what went wrong with the last download, in words.
    @State private var stage = UpdateStage.notAsked
    /// The titles of the notes of the newer version (D-397), under its line.
    @State private var news: [String] = []
    @State private var problem: String?
    @State private var percent = 0
    @State private var diagnostics = Strings.diagnosticsWhat
    @State private var diagnosticsTone = Theme.quietText
    @State private var accessLine = ""
    @State private var accessWrong = false
    @State private var offeringToAdd = false

    @StateObject private var restart = SettingsQuestion(Strings.settingsKeyStartOver)
    @State private var trashSecond = false
    @StateObject private var delete = SettingsQuestion(Strings.settingsKeyRemoveAiko, staysAfter: true)
    /// Whether the memory holds something and which Office folders Aiko made, read when the question
    /// opens, and the person's answers about both.
    @State private var memoryToKeep = false
    @State private var keepMemory = true
    @State private var offices: [String] = []
    @State private var keepOffice = true

    private static let languages: [AikoLanguage] = [.system, .russian, .english]

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            PageHead(title: Strings.navGeneral)

            Control.blockLabel(Strings.sectionWhenClosed)
            place

            Reveal(isOpen: state.app.place == .island) {
                SwitchRow(title: Strings.hideIslandInFullScreen, isOn: state.app.hideIslandInFullScreen, size: Theme.textBody) { on in
                    state.change { $0.hideIslandInFullScreen = on }
                }
                .padding(.top, Theme.space14)
                .padding(.bottom, Theme.space4)
            }

            Control.blockLabel(Strings.sectionStartupAndUpdates)
            SwitchRow(title: Strings.startAtLogin, isOn: startsAtLogin, size: Theme.textBody, set: setStartup)
                .padding(.vertical, Theme.space4)

            // Only worth showing when Aiko starts at login: off, it opens only the menu bar (D-350).
            Reveal(isOpen: startsAtLogin) {
                SwitchRow(title: Strings.openTerminalAtStartup, isOn: state.app.openTerminalAtStartup, size: Theme.textBody) { on in
                    state.change { $0.openTerminalAtStartup = on }
                }
                .padding(.vertical, Theme.space4)
            }

            // The update switch itself lives on the privacy page: it is a consent, not a
            // preference. The pair stays here, because pressing it is the person's own action
            // (D-113).
            updates.padding(.top, 10)
            if !news.isEmpty {
                VStack(alignment: .leading, spacing: 4) {
                    ForEach(news, id: \.self) { title in
                        // A long title goes on under its own words, not under the dot.
                        HStack(alignment: .firstTextBaseline, spacing: 0) {
                            Text("· ").font(Theme.mono(Theme.textSmall)).foregroundStyle(Theme.muted)
                            Control.rowHint(title)
                        }
                    }
                }
                .padding(.top, Theme.space4)
            }

            Control.blockLabel(Strings.sectionLanguage)
            DropDown(
                items: [Strings.languageSystem, Strings.languageRussian, Strings.languageEnglish],
                index: Self.languages.firstIndex(of: state.app.language) ?? 0,
                pick: pickLanguage)
                .frame(width: 220)

            Control.blockLabel(Strings.sectionAccess)
            PageLine {
                QuietHint(accessLine, tone: accessWrong ? Theme.caution : Theme.quietText)
            } pairs: {
                PagePair(SettingsKeys.access(offeringToAdd: offeringToAdd), checkAccess)
            }

            Control.blockLabel(Strings.sectionDiagnostics)
            PageLine {
                QuietHint(diagnostics, tone: diagnosticsTone)
            } pairs: {
                PagePair(SettingsKeys.copyDiagnostics, copyDiagnostics)
            }

            // What cannot be undone stands last, red, and asks under its own line (D-558).
            end.padding(.top, 28)
        }
        .onAppear {
            showAccess()
            if UpdateInstall.readyVersion != nil {
                stage = .ready
            } else if knownNewer() {
                stage = .available
            }
            tryUpdateStage()
            if state.askForUpdate {
                state.askForUpdate = false
                check()
            }
        }
        .task(id: newsVersion) {
            guard let version = newsVersion else {
                news = []
                return
            }
            let titles = await ReleaseNotesRun.titles(for: version)
            if version == newsVersion { news = titles }
        }
    }

    // ---- where Aiko shows ----

    private var place: some View {
        Flow(gap: Theme.space20, lineGap: Theme.space10) {
            PlaceCard(name: Strings.placeMenuBar, show: .menuBar, chosen: state.app.place == .tray) { setPlace(.tray) }
            PlaceCard(name: Strings.placeIsland, show: .island, chosen: state.app.place == .island) { setPlace(.island) }
        }
    }

    private func setPlace(_ place: AikoPlace) { state.change { $0.place = place } }

    // ---- startup and updates ----

    private func setStartup(_ wanted: Bool) {
        LoginItem.set(wanted)
        startsAtLogin = LoginItem.isEnabled()
        state.change { $0.runAtStartup = wanted }
    }

    /// One state on the left, one action on the right (D-278). Downloading and replacing Aiko
    /// starts here and nowhere else: the daily check only ever says that a newer version is out.
    private var updates: some View {
        let words = updateWords

        return PageLine {
            VStack(alignment: .leading, spacing: 2) {
                Text(words.title)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle([.checkFailed, .downloadFailed, .cannotInstall].contains(stage) ? Theme.caution : Theme.muted)
                    .fixedSize(horizontal: false, vertical: true)
                if !words.detail.isEmpty {
                    QuietHint(words.detail)
                }
            }
        } pairs: {
            if stage == .downloading {
                // In place of the pair while a download runs: there is nothing to press then.
                Text("\(UpdateBlock.percent(percent))%").font(Theme.mono(Theme.textSmall)).foregroundStyle(Theme.muted)
            } else if let pair = SettingsKeys.update(UpdateBlock.actionFor(stage), newer: newerShown) {
                PagePair(pair, pressUpdate)
            }
        }
    }

    /// What the line says at its stage, and the small print under it.
    private var updateWords: (title: String, detail: String) {
        let version = AppVersion.current()
        let newer = newerShown
        let current = Strings.format(Strings.updateThisVersion, version)
        let comparing = Strings.format(Strings.updateNow, version)

        switch stage {
        case .notAsked:
            return (current, "")
        case .asking:
            return (Strings.updateAsking, current)
        case .upToDate:
            guard let at = UpdateRun.lastAnswered else { return (Strings.updateLatest, current) }
            return (Strings.updateLatest, Strings.format(Strings.updateCheckedAt, version, Self.clock(at)))
        case .available:
            return (Strings.format(Strings.updateAvailable, newer), comparing)
        case .checkFailed:
            return (Strings.updateFailed, current)
        case .downloading:
            return (Strings.format(Strings.updateDownloading, newer), comparing)
        case .ready:
            return (Strings.format(Strings.updateReady, newer), Strings.updateReadyDetail)
        case .downloadFailed, .cannotInstall:
            return (problem ?? Strings.updateDownloadFailed, comparing)
        }
    }

    /// The version whose notes stand under the line: only while a newer one is out, coming or
    /// ready, as on Windows.
    private var newsVersion: String? {
        switch stage {
        case .available, .downloading, .ready:
            let newer = newerShown
            return newer.isEmpty ? nil : newer
        default:
            return nil
        }
    }

    private var newerShown: String {
        UpdateInstall.readyVersion ?? newerVersion ?? ""
    }

    /// 12:40 in every language, as on Windows.
    private static func clock(_ moment: Date) -> String {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.dateFormat = "HH:mm"
        return formatter.string(from: moment)
    }

    /// A door for snapshots: AIKO_TRY_UPDATE=UpToDate, Available, Downloading, Ready, CheckFailed,
    /// DownloadFailed or CannotInstall draws the update line at that stage, with a made-up version.
    /// It asks nobody and writes nothing.
    private func tryUpdateStage() {
        guard let asked = ProcessInfo.processInfo.environment["AIKO_TRY_UPDATE"],
              let wanted = UpdateStage.allCases.first(where: { "\($0)".lowercased() == asked.lowercased() })
        else {
            return
        }

        newerVersion = "9.9.9"
        problem = wanted == .cannotInstall ? Strings.updateBadSignature : Strings.updateDownloadFailed
        stage = wanted
        percent = wanted == .downloading ? 64 : 0
    }

    /// The one pair of the line does whatever is the next step from where the line stands.
    private func pressUpdate() {
        switch UpdateBlock.actionFor(stage) {
        // Asked for by hand, so it runs whatever the switch says: the switch decides whether Aiko
        // checks on its own, not whether the person may ask.
        case .check: check()
        case .install: install()
        case .restart: state.askBeforeStopping(.restart) { UpdateInstall.relaunch() }
        case .openDownloadPage: open(downloadUrl)
        case .none: break
        }
    }

    /// A newer version the daily check found in this run: the page says so at once (D-397). Only
    /// with update checks on, as the switch promises that Aiko does not go looking otherwise.
    private func knownNewer() -> Bool {
        guard state.app.checkUpdates, let info = UpdateRun.lastInfo,
              info.compareWith(AppVersion.current()) == .available else { return false }
        newerVersion = info.latest
        downloadUrl = info.downloadUrl ?? UpdateRun.releasesPage
        return true
    }

    private func check() {
        // Already asking or downloading. Two answers racing into one line is worse than one.
        guard UpdateBlock.actionFor(stage) != .none else { return }
        stage = .asking

        Task {
            let info = await UpdateRun.ask()
            let state = info.compareWith(AppVersion.current())

            newerVersion = state == .available ? info.latest : nil
            downloadUrl = info.downloadUrl ?? UpdateRun.releasesPage

            // A version already downloaded and checked in this session stays offered, whatever the
            // site says now.
            stage = UpdateInstall.readyVersion == nil ? UpdateBlock.after(state) : .ready
        }
    }

    /// Downloads the new version and puts it in place only if the release list is signed with our
    /// key and the zip matches its line (D-246). Pressing this is the consent to download; the
    /// restart asks once more.
    private func install() {
        guard let version = newerVersion, UpdateBlock.actionFor(stage) == .install else { return }
        percent = 0
        stage = .downloading

        Task {
            // URLSession reports from its own thread; the number is shown on ours. It only grows:
            // two reports can arrive out of order.
            let outcome = await UpdateInstall.download(version: version) { reported in
                Task { @MainActor in percent = max(percent, reported) }
            }

            problem = Self.words(outcome)
            switch outcome.step {
            case .ready: stage = .ready
            case .nothingNewer: stage = .upToDate
            case .failed: stage = .downloadFailed

            // A refusal never offers to try the same file again: the answer is the download page,
            // where a person can look for themselves.
            case .notInstalled, .refused: stage = .cannotInstall
            }
        }
    }

    /// The words for a download that did not end with a version ready to install.
    private static func words(_ outcome: InstallOutcome) -> String? {
        switch outcome.step {
        case .ready, .nothingNewer:
            return nil
        case .notInstalled:
            return Strings.updateNotInstalled
        case .failed:
            return Strings.updateDownloadFailed
        case .refused:
            switch outcome.verdict {
            case .noKeyYet: return Strings.updateNoKeyYet
            case .notListed, .hashMismatch: return Strings.updateBadFile
            default: return Strings.updateBadSignature
            }
        }
    }

    private func pickLanguage(_ index: Int) {
        guard Self.languages.indices.contains(index) else { return }
        let language = Self.languages[index]
        guard language != state.app.language else { return }
        state.useLanguage(language)
    }

    // ---- access to the limits ----

    private func foldersWithoutOurLine() -> [String] {
        state.environments.environments
            .flatMap(\.configDirectories)
            .filter { !ClaudeSettingsFile.hasOurLine($0) }
    }

    private func showAccess() {
        let missing = foldersWithoutOurLine()
        accessWrong = !missing.isEmpty
        if missing.isEmpty {
            accessLine = state.environments.hasEnvironments ? Strings.accessOk : ""
            offeringToAdd = false
            return
        }

        accessLine = missing.count == 1
            ? Strings.accessMissingOne
            : Strings.format(Strings.accessMissingMany, missing.count)
        offeringToAdd = true
    }

    /// The first press only looks. The second one writes, and the pair says so before it does:
    /// this is somebody else's settings file, and pressing "check" should never change it.
    private func checkAccess() {
        guard offeringToAdd else {
            showAccess()
            return
        }

        guard let bridge = BridgePath.current() else {
            accessLine = Strings.accessNoBridge
            accessWrong = true
            return
        }

        var problem = PatchProblem.none
        for folder in foldersWithoutOurLine() {
            let outcome = ClaudeSettingsFile.addBridge(folder, bridge)
            if problem == .none { problem = outcome.problem }
        }

        showAccess()
        state.showSaved()
        if problem != .none {
            accessLine = ClaudeSettingsFile.words(problem)
            accessWrong = true
        }
    }

    // ---- diagnostics ----

    /// Everything a bug report needs and nothing it does not: no tokens, no email addresses, no
    /// numbers from the limits, no paths from Claude Code.
    private func copyDiagnostics() {
        var facts = DiagnosticsFacts()
        facts.version = AppVersion.withCommit()
        facts.system = AppVersion.system()
        facts.place = state.app.place
        facts.language = state.app.language
        facts.startsAtLogin = LoginItem.isEnabled()
        facts.checksUpdates = state.app.checkUpdates
        facts.sendsStats = state.app.sendStats
        facts.environments = state.environments.environments.count
        facts.directMode = state.environments.environments.filter(\.directMode).count
        facts.boundFolders = EnvironmentEdits.bindings(state.environments).count
        facts.commandsSetUp = CommandFolder.isSetUp
        facts.shell = "\(ClaudeSettingsFile.shell)"
        facts.logPath = Log.filePath

        NSPasteboard.general.clearContents()
        let copied = NSPasteboard.general.setString(DiagnosticsText.build(facts), forType: .string)
        diagnostics = copied ? Strings.diagnosticsCopied : Strings.copyFailed
        diagnosticsTone = copied ? Theme.positive : Theme.caution
    }

    // ---- what cannot be undone ----

    private var commandsInUse: String { state.environments.environments.map(\.command).joined(separator: ", ") }

    /// Starting over and removing Aiko, each with its question under its line, and quitting.
    private var end: some View {
        VStack(alignment: .leading, spacing: 8) {
            VStack(alignment: .leading, spacing: 0) {
                PageLine {
                    QuietHint(Strings.restartWhat)
                } pairs: {
                    PagePair(SettingsKeys.startOver) {
                        trashSecond = false
                        state.keys.ask(restart)
                    }
                }
                restartQuestion
            }
            VStack(alignment: .leading, spacing: 0) {
                PageLine {
                    QuietHint(Strings.deleteWhat + " " + Strings.deleteKeepMac)
                } pairs: {
                    PagePair(SettingsKeys.removeAiko, askToDelete)
                }
                deleteQuestion
            }
            PageLine {
                EmptyView()
            } pairs: {
                PagePair(SettingsKeys.quit) { state.onQuit() }
            }
        }
        .padding(.vertical, 4)
    }

    private var restartQuestion: some View {
        QuestionStrip(question: restart, words: Strings.restartLineMac, names: [commandsInUse]) {
            state.startOver(trashSecond: trashSecond)
        } extra: {
            // Only the second environment's folder can go: .claude belongs to the IDE panel and
            // Claude Desktop too.
            if let folder = state.environments.second(.macOS, Store.home)?.configDirectories.first {
                Tick(isOn: trashSecond, title: Strings.format(Strings.restartTrash, (folder as NSString).lastPathComponent),
                     under: Strings.restartKeep) { trashSecond.toggle() }
            } else {
                QuietHint(Strings.restartKeep)
            }
        }
    }

    /// The memory and the Office are the two things here the person cannot make again, so they stay
    /// unless the person says no. With nothing in them there is nothing to ask.
    private func askToDelete() {
        guard !state.deleting else { return }
        memoryToKeep = Uninstall.memoryIsWorthKeeping
        keepMemory = true
        offices = Uninstall.officeFolders()
        keepOffice = true
        state.keys.ask(delete)
    }

    /// The question says what goes and, when the app cannot put itself in the Bin, says that before
    /// the person agrees. The line under a tick says what the tick does now.
    private var deleteQuestion: some View {
        QuestionStrip(question: delete, words: Strings.deleteLineMac, names: [commandsInUse]) {
            state.deleteAiko(keepMemory: keepMemory, keepOffice: keepOffice)
        } extra: {
            Group {
                if memoryToKeep {
                    Tick(isOn: keepMemory, title: Strings.deleteKeepMemory, under: keepMemory
                        ? Strings.format(Strings.deleteMemoryStays, PageText.pathInText(MemoryStore.path))
                        : Strings.deleteMemoryGoes) { keepMemory.toggle() }
                }
                if !offices.isEmpty {
                    let folders = offices.map(PageText.pathInText).joined(separator: Strings.officeStepAnd)
                    Tick(isOn: keepOffice, title: Strings.deleteKeepOffice,
                         under: Strings.format(keepOffice ? Strings.deleteOfficeStays : Strings.deleteOfficeGoes, folders)) {
                        keepOffice.toggle()
                    }
                }
            }
            .allowsHitTesting(!state.deleting)
            if !Uninstall.canBinTheApp { QuietHint(Strings.deleteAppStays) }
            if state.deleting { QuietHint(Strings.deleteWorking) }
        }
    }

    private func open(_ address: String) {
        guard let url = URL(string: address) else { return }
        NSWorkspace.shared.open(url)
    }
}
