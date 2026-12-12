import AikoKit
import SwiftUI
import UserNotifications

/// The page of the window itself: its zoom, the sound of the notices and voice input. The twin of
/// Settings/TerminalPage.xaml(.cs).
struct TerminalPageView: View {
    @ObservedObject var state: SettingsState

    /// The person refused the badges of Aiko (D-426): the count in the Dock cannot show, so the
    /// page says so and leads to the switch.
    @State private var badgesRefused = false

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Control.pageTitle(Strings.navTerminal)

            // The keys are in the hint: they are faster than the page (D-384).
            Control.sectionLabel(Strings.zoomLabel).padding(.top, 18).padding(.bottom, 4)
            Control.rowHint(Strings.zoomWhat).padding(.bottom, 8)
            BracketChoice(
                words: WindowZoom.steps.map { Strings.format(Strings.zoomStep, $0) },
                chosen: WindowZoom.steps.firstIndex(of: WindowZoom.read(state.app.windowZoom))) { at in
                    if let at { state.change { $0.windowZoom = WindowZoom.steps[at] } }
                }

            // The notices are counts and need no switch (D-409); only the sound of a question has
            // one (D-375).
            Control.sectionLabel(Strings.notifyLabel).padding(.top, 22).padding(.bottom, 4)
            Control.rowHint(Strings.notifyWhat).padding(.bottom, 8)
            if badgesRefused {
                PageLine {
                    Text(Strings.dockBadgesOffMac)
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(Theme.caution)
                        .fixedSize(horizontal: false, vertical: true)
                } pairs: {
                    // No key of its own: this line shows only after a refusal in macOS.
                    KeyPairButton(action: KeyAction(KeyPair("", ChecklistKeys.verb(Strings.dockBadgesSettingsMac))) {
                        if let page = URL(string: "x-apple.systempreferences:com.apple.Notifications-Settings.extension") {
                            NSWorkspace.shared.open(page)
                        }
                    })
                }
                .padding(.bottom, 8)
            }
            SwitchRow(title: Strings.notifySound, isOn: state.app.notifySound) { on in
                state.change { $0.notifySound = on }
            }

            VoiceSectionView(state: state)
        }
        .task {
            badgesRefused = await Self.badgesRefusedNow()
        }
    }

    /// Reads the settings and answers in the same nonisolated function, so only a Bool crosses back.
    /// UNNotificationSettings is not Sendable, and Swift 6.1 (the CI toolchain) refuses to send it
    /// out of a nonisolated call; newer Swift allows it, so the Mac build alone does not catch this.
    nonisolated private static func badgesRefusedNow() async -> Bool {
        let settings = await UNUserNotificationCenter.current().notificationSettings()
        // Before the first question macOS answers "not determined": nothing is refused yet.
        return settings.authorizationStatus == .denied
            || (settings.authorizationStatus != .notDetermined && settings.badgeSetting == .disabled)
    }
}
