import AikoKit
import AppKit
import SwiftUI

/// What leaves the computer, and the two switches that decide it. The list of fields is shown
/// whether or not the count is on: somebody has to see what they are agreeing to before they
/// agree, not after.
///
/// The twin of Settings/PrivacyPage.xaml(.cs).
struct PrivacyPageView: View {
    @ObservedObject var state: SettingsState

    @State private var idWasReset = false

    private static let privacyDoc = "https://github.com/Slayumind/aiko/blob/main/PRIVACY.md"

    /// Every field of the request, in the order it is sent. Shared with the checklist, so the
    /// consent and the page after it list exactly the same things.
    static var ledger: [(key: String, what: String)] {
        [
        ("v", Strings.sentVersion),
        ("os", Strings.sentMacOS),
        ("day", Strings.sentDayId),
        ("w", Strings.sentWeekFlag),
        ("m", Strings.sentMonthFlag),
        ("p", Strings.sentPersona),
        ]
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            PageHead(title: Strings.navPrivacy)

            Control.blockLabel(Strings.sectionConnection)
            SwitchRow(title: Strings.checkUpdatesToggle, isOn: state.app.checkUpdates, under: Strings.checkUpdatesWhat, size: Theme.textBody) { on in
                state.change { $0.checkUpdates = on }
            }
            .padding(.vertical, Theme.space4)
            SwitchRow(title: Strings.sendStatsToggle, isOn: state.app.sendStats, under: Strings.sendStatsWhat, size: Theme.textBody, set: onStats)
                .padding(.vertical, Theme.space4)

            Control.blockLabel(Strings.sectionWhatIsSent)
            PrivacyLedger(muted: !state.app.sendStats)
            if let now = CountQuery.sentNow(updates: state.app.checkUpdates, stats: state.app.sendStats) {
                Control.rowHint(now).padding(.top, Theme.space4)
            }

            Control.blockLabel(Strings.sectionNeverSent)
            QuietHint(Strings.neverSentWhat)
            QuietHint(Strings.statsKeptFor).padding(.top, Theme.space4)

            // The words give their place to what came of the reset.
            PageLine {
                QuietHint(idWasReset ? Strings.resetInstallIdDone : Strings.resetInstallIdWhat, tone: idWasReset ? Theme.positive : Theme.quietText)
            } pairs: {
                PagePair(SettingsKeys.resetId(sending: state.app.sendStats)) {
                    InstallId.forget()
                    idWasReset = true
                }
            }
            .padding(.top, 24)

            PagePairs {
                PagePair(SettingsKeys.openPrivacy) { open(Self.privacyDoc) }
            }
            .padding(.top, Theme.space14)
        }
    }

    /// Answering here counts as answering the checklist's question: somebody who found the switch
    /// themselves should not be asked about it again.
    private func onStats(_ on: Bool) {
        idWasReset = false
        state.change {
            $0.sendStats = on
            $0.privacyAsked = true
        }
    }

    private func open(_ address: String) {
        guard let url = URL(string: address) else { return }
        NSWorkspace.shared.open(url)
    }
}

/// The list of fields, always there. Off, it is dimmed: a person deciding needs to see the list
/// before they decide, and a list that only appears after the answer is a list nobody read.
struct PrivacyLedger: View {
    let muted: Bool
    /// In the checklist the list is smaller and stands in a frame.
    var small = false

    var body: some View {
        if small {
            fields(gap: 6, column: 42, size: Theme.textTiny, key: Theme.ink)
                .padding(12)
                .background(Theme.background)
                .hairlineFrame()
                .opacity(muted ? Theme.offOpacity : 1)
        } else {
            fields(gap: Theme.space4, column: 34, size: Theme.textSmall, key: Theme.muted)
                .opacity(muted ? Theme.offOpacity : 1)
        }
    }

    private func fields(gap: CGFloat, column: CGFloat, size: CGFloat, key: Color) -> some View {
        VStack(alignment: .leading, spacing: gap) {
            ForEach(PrivacyPageView.ledger, id: \.key) { field in
                HStack(alignment: .top, spacing: 0) {
                    Text(field.key)
                        .foregroundStyle(key)
                        .frame(width: column, alignment: .leading)
                    Text(field.what)
                        .foregroundStyle(Theme.muted)
                        .fixedSize(horizontal: false, vertical: true)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
                .font(Theme.mono(size))
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}
