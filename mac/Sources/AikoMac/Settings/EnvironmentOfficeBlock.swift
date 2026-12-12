import AikoKit
import SwiftUI

/// The Office folder in the list of bound folders: first, with the chip «Office» and no cross: Aiko
/// made it, and it cannot be unbound (D-496).
struct OfficeFolderRow: View {
    let path: String

    var body: some View {
        HStack(spacing: 8) {
            Text(path)
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Theme.ink)
                .lineLimit(1)
                .truncationMode(.tail)
            Chip(text: Strings.office)
        }
        .frame(height: 28)
        .padding(EdgeInsets(top: 4, leading: 10, bottom: 4, trailing: 4))
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Theme.softFill)
        .tip(Strings.officeSettingsPinnedTip)
    }
}

/// The Office column of an environment: the switch «Office in this environment» with what turning it
/// off does (D-601), and under it, while it is on, the norm and the copies. The folder stays and comes
/// back with the switch.
struct OfficeOfEnvironment: View {
    @ObservedObject var state: SettingsState
    let environment: AikoEnvironment
    /// The Office folder, or nil while it is off.
    let folder: String?

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            // One quiet section label, as «bound folders» beside it (D-519); the switch, the norm and
            // the copies are rows under it, in the rhythm of that column.
            Control.sectionLabel(Strings.officeSettingsSection).padding(.bottom, 6)
            SwitchRow(title: Strings.officeSettingsSwitch, isOn: folder != nil) { on in
                state.editor.commit(
                    OfficeConsent.turn(state.environments, environment.name, on, .macOS, Store.home), "office \(on ? "on" : "off")")
            }
            .frame(minHeight: 28)
            QuietHint(Strings.format(Strings.officeSettingsSwitchHint, PageText.pathInText(shownFolder)))
                .padding(.top, 5)
                .padding(.bottom, 14)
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
    @State private var picked: OfficeBackup?
    @State private var allCopies = false
    @State private var backups: [OfficeBackup] = []
    /// When each copy was made, read with the list, not on every draw.
    @State private var madeTimes: [String: Date] = [:]
    /// The Offices of the other environments, read when their list changes, not on every draw.
    @State private var otherOffices: [OfficeData] = []
    @FocusState private var typing: Bool

    init(state: SettingsState, environment: AikoEnvironment, folder: String) {
        self.state = state
        _store = StateObject(wrappedValue: OfficeStore(environment: environment.name, folder: folder))
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let trouble = store.trouble {
                // A spoiled or busy Office is said here too: the way back is the copies below.
                Text(trouble)
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(Theme.caution)
                    .fixedSize(horizontal: false, vertical: true)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(.bottom, 8)
            }
            HStack(spacing: 12) {
                Control.rowName(Strings.officeSettingsNorm)
                    .fixedSize(horizontal: false, vertical: true)
                Spacer(minLength: 12)
                TextField("", text: $norm)
                    .textFieldStyle(.plain)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.ink)
                    .multilineTextAlignment(.center)
                    .focused($typing)
                    .onSubmit(commitNorm)
                    .onChange(of: typing) { _, now in if !now { commitNorm() } }
                    .frame(width: 44, height: 28)
                    .hairlineFrame(typing ? Theme.muted : Theme.hairline)
            }
            .frame(height: 28)
            QuietHint(normHint).padding(.top, 5)

            Control.rowName(Strings.officeSettingsCopies)
                .fixedSize(horizontal: false, vertical: true)
                .padding(.top, 14)
            QuietHint(Strings.officeSettingsCopiesHint).padding(.top, 5)
            if backups.isEmpty {
                QuietHint(Strings.officeSettingsNoCopies).padding(.top, 8)
            } else {
                copies.padding(.top, 8)
            }

            PagePair(SettingsKeys.restore(picked: picked != nil), restorePicked)
                .tip(Strings.officeSettingsRestoreTip)
                .frame(maxWidth: .infinity, alignment: .trailing)
                .padding(.top, 8)

            QuietHint(Strings.format(Strings.officeSettingsArchive, OfficeLook.cards(store.book.archive.cards.count)))
                .padding(.top, 8)
        }
        .onAppear {
            norm = "\(store.office.dailyNorm)"
            readBackups()
            otherOffices = Self.read(others)
        }
        .onDisappear(perform: commitNorm)
        .onChange(of: others) { _, now in otherOffices = Self.read(now) }
        .onChange(of: store.office.dailyNorm) { _, now in if !typing { norm = "\(now)" } }
    }

    private var copies: some View {
        let shown = allCopies ? backups : Array(backups.prefix(Self.copiesShown))
        return VStack(spacing: 0) {
            ForEach(shown, id: \.officeName) { backup in
                CopyRow(text: label(backup), cards: Self.cardsIn(store.folder, backup), chosen: backup == picked) {
                    picked = backup
                }
            }
            if !allCopies && backups.count > Self.copiesShown {
                CopyRow(text: Strings.format(Strings.officeSettingsMore, backups.count - Self.copiesShown), cards: nil, chosen: false, quiet: true) {
                    allCopies = true
                }
            }
        }
        .hairlineFrame()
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
        // Read before it is there: the page may be left before the block appears.
        guard !norm.isEmpty else { return }
        if let typed = Int(norm.trimmingCharacters(in: .whitespaces)), typed != store.office.dailyNorm {
            let result = store.change { OfficeDay.setDailyNorm($0, typed) }
            if !result.done {
                // The settings stand outside the scene of the Office, so the trouble is said here.
                state.note = OfficeLook.refusal(result) ?? store.trouble ?? Strings.officeBusy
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
        }
        readBackups()
        state.note = restored ? Strings.format(Strings.officeSettingsRestored, words) : Strings.officeBusy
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

/// One line of the list of copies: a light layer under the mouse, a raised one when chosen.
private struct CopyRow: View {
    let text: String
    let cards: Int?
    let chosen: Bool
    var quiet = false
    let pick: () -> Void

    @State private var hovering = false

    var body: some View {
        HStack(spacing: 8) {
            Text(text)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(quiet ? Theme.quietText : chosen ? Theme.ink : Theme.muted)
                .lineLimit(1)
            Spacer(minLength: 0)
            if let cards {
                Text(OfficeLook.cards(cards))
                    .font(Theme.mono(Theme.textTiny))
                    .foregroundStyle(Lit(Theme.quietText))
            }
        }
        .padding(EdgeInsets(top: 4, leading: 10, bottom: 4, trailing: 10))
        .background(chosen ? Theme.raised : .clear)
        .lit(hovering)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture(perform: pick)
    }
}
