import AikoKit
import SwiftUI

/// The Office of an environment: the tick «Office in this environment» with what turning it
/// off does (D-601), and under it, while it is on, the norm and the copies. The folder stays and comes
/// back with the tick.
struct OfficeOfEnvironment: View {
    @ObservedObject var state: SettingsState
    let environment: AikoEnvironment
    /// The Office folder, or nil while it is off.
    let folder: String?

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Control.blockLabel(Strings.officeSettingsSection)
            SwitchRow(
                title: Strings.officeSettingsSwitch, isOn: folder != nil,
                under: Strings.format(Strings.officeSettingsSwitchHint, PageText.pathInText(shownFolder)),
                size: Theme.textBody
            ) { on in
                state.editor.commit(
                    OfficeConsent.turn(state.environments, environment.name, on, .macOS, Store.home), "office \(on ? "on" : "off")")
            }
            .padding(.vertical, Theme.space4)
            if let folder {
                EnvironmentOfficeBlock(state: state, environment: environment, folder: folder).id(folder)
            }
        }
    }

    private var shownFolder: String {
        folder ?? environment.officeParked ?? OfficeFolders.defaultFolder(.macOS, Store.home, environment)
    }
}

/// The Office of the environment on its settings page (D-491, D-496, D-499): the daily norm, and
/// the daily copies with a way back to one. The twin of EnvironmentPage.Office.cs.
struct EnvironmentOfficeBlock: View {
    /// The copy of an Office folder a self test shows instead of the one of the environment.
    @MainActor static var folderForCheck: String?

    @ObservedObject var state: SettingsState
    @StateObject private var store: OfficeStore

    /// How many copies the list shows before "N more".
    private static let copiesShown = 4

    @State private var norm = ""
    /// The field has the norm of the file. The page may be left before the block appears.
    @State private var filled = false
    @State private var picked: OfficeBackup?
    @State private var typing = false
    @State private var allCopies = false
    /// Why the norm was not kept, under its field.
    @State private var normProblem: String?
    /// What came of the last way back to a copy.
    @State private var said: (words: String, done: Bool)?
    @State private var backups: [OfficeBackup] = []
    /// When each copy was made, read with the list, not on every draw.
    @State private var madeTimes: [String: Date] = [:]
    /// The Offices of the other environments, read when their list changes, not on every draw.
    @State private var otherOffices: [OfficeData] = []

    init(state: SettingsState, environment: AikoEnvironment, folder: String) {
        self.state = state
        _store = StateObject(wrappedValue: OfficeStore(environment: environment.name, folder: folder))
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let trouble = store.trouble {
                // A spoiled or busy Office is said here too: the way back is the copies below.
                QuietHint(trouble, tone: Theme.caution).padding(.top, Theme.space8)
            }
            caption(Strings.officeSettingsNorm)
            FieldPair {
                NameField(text: $norm, onFocus: { typing = $0 }, onCommit: commitNorm).accessibilityLabel(Strings.officeSettingsNorm)
            }
            if let normProblem { QuietHint(normProblem, tone: Theme.caution).padding(.top, Theme.space4) }
            QuietHint(normHint).padding(.top, Theme.space4)

            caption(Strings.officeSettingsCopies)
            if backups.isEmpty {
                QuietHint(Strings.officeSettingsNoCopies)
            } else {
                copies
            }
            if let said {
                QuietHint(said.words, tone: said.done ? Theme.positive : Theme.caution).padding(.top, Theme.space4)
            }
            QuietHint(Strings.officeSettingsCopiesHint).padding(.top, Theme.space4)
            QuietHint(Strings.format(Strings.officeSettingsArchive, OfficeLook.cards(store.book.archive.cards.count)))
                .padding(.top, Theme.space4)
        }
        .onAppear {
            norm = "\(store.office.dailyNorm)"
            filled = true
            readBackups()
            otherOffices = Self.read(others)
        }
        .onDisappear(perform: commitNorm)
        .onChange(of: others) { _, now in otherOffices = Self.read(now) }
        .onChange(of: store.office.dailyNorm) { _, now in if !typing { norm = "\(now)" } }
    }

    private func caption(_ text: String) -> some View {
        QuietHint(text).padding(.top, Theme.space14).padding(.bottom, Theme.space4)
    }

    /// The copies, and on the line under them «N more» and the pair that brings the picked one back.
    private var copies: some View {
        VStack(alignment: .leading, spacing: 0) {
            ForEach(allCopies ? backups : Array(backups.prefix(Self.copiesShown)), id: \.officeName) { backup in
                EdgeRow(words: label(backup), aside: Self.cardsIn(store.folder, backup).map(OfficeLook.cards), chosen: backup == picked) {
                    picked = backup == picked ? nil : backup
                    said = nil
                }
            }
            PageLine {
                if !allCopies && backups.count > Self.copiesShown {
                    TextStop(words: Strings.format(Strings.officeSettingsMore, backups.count - Self.copiesShown)) { allCopies = true }
                }
            } pairs: {
                PagePair(SettingsKeys.restore(picked: picked != nil), restorePicked).tip(Strings.officeSettingsRestoreTip)
            }
        }
    }

    /// "How many cards you take a day here", and with other environments the sum of the norms, by
    /// the same rule the agent tools count it with (OfficeFolders.others, OfficeDisk.readOthers).
    private var normHint: String {
        let load = OfficeDay.load(store.office, otherOffices)
        return load.hasOthers
            ? Strings.officeSettingsNormHint + " " + Strings.format(Strings.officeSettingsNormBoth, load.bothNorm)
            : Strings.officeSettingsNormHint
    }

    /// A number goes to the Office file, kept between 1 and the most; anything else puts the norm
    /// back as it was.
    private func commitNorm() {
        guard filled else { return }
        normProblem = nil
        if let typed = Int(norm.trimmingCharacters(in: .whitespaces)), typed != store.office.dailyNorm {
            let result = store.change { OfficeDay.setDailyNorm($0, typed) }
            if result.done {
                // The first change of a day makes its copy.
                readBackups()
            } else {
                // The settings stand outside the scene of the Office, so the trouble is said here.
                normProblem = OfficeLook.refusal(result) ?? store.trouble ?? Strings.officeBusy
            }
        }
        norm = "\(store.office.dailyNorm)"
    }

    /// Brings the picked copy back. The Office as it is now is copied first, so this can be undone
    /// by the next copy in the list.
    private func restorePicked() {
        guard let backup = picked else { return }
        let words = label(backup)
        let restored = store.restore(backup)
        Self.cardCounts.removeAll()
        if restored {
            picked = nil
            normProblem = nil
        }
        readBackups()
        said = restored ? (Strings.format(Strings.officeSettingsRestored, words), true) : (Strings.officeBusy, false)
    }

    /// The list of copies and the times they were made: the disk is read here, once per change.
    private func readBackups() {
        backups = store.backups()
        madeTimes = Dictionary(uniqueKeysWithValues: backups.compactMap { backup in
            OfficeDisk.madeAt(store.folder, backup).map { (backup.officeName, $0) }
        })
    }

    /// "today, 09:00", "yesterday, 9:00 am", "21 ноября, 09:00": the day of the copy and the time it
    /// was made.
    private func label(_ backup: OfficeBackup) -> String {
        let russian = OfficeLook.russian
        let time = madeTimes[backup.officeName].map { made in
            let at = OfficeMoment(
                ticks: Int64(made.timeIntervalSince1970 * Double(OfficeMoment.ticksPerSecond)),
                offsetMinutes: TimeZone.current.secondsFromGMT(for: made) / 60)
            return OfficeCalendar.time(at, on: at, russian: russian).lowercased()
        }

        let today = OfficeStore.today
        let day = backup.day == today ? Strings.officeTodayAt : backup.day == today.addingDays(-1) ? Strings.officeYesterday : nil
        if let day {
            return time.map { Strings.format(day, $0) }
                ?? Strings.format(day, "").trimmingCharacters(in: CharacterSet(charactersIn: ", "))
        }

        let date = OfficeCalendar.dayMonth(backup.day, russian: russian)
        return time.map { date + ", " + $0 } ?? date
    }

    /// The number of cards in a copy, by its file: a copy never changes, so it is read once.
    @MainActor private static var cardCounts: [String: Int] = [:]

    private static func cardsIn(_ folder: String, _ backup: OfficeBackup) -> Int? {
        let key = folder + "/" + backup.officeName
        if let known = cardCounts[key] {
            return known
        }
        let count = OfficeDisk.cardsIn(folder, backup)
        cardCounts[key] = count
        return count
    }

    /// The other environments with an Office, by the rule of the agent tools. Only settings in
    /// memory, no disk.
    private var others: [AikoEnvironment] {
        let settings = state.environments
        guard let here = settings.environments.first(where: { $0.name == store.environment }) else {
            return []
        }

        return OfficeFolders.others(settings, here)
    }

    private static func read(_ others: [AikoEnvironment]) -> [OfficeData] {
        OfficeDisk.readOthers(others, OfficeStore.today).map(\.office)
    }
}
