import AikoKit
import SwiftUI

/// The page of the window itself: its zoom, the sound of the notices and voice input. The twin of
/// Settings/TerminalPage.xaml(.cs).
struct TerminalPageView: View {
    @ObservedObject var state: SettingsState

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            PageHead(title: Strings.navTerminal)

            // The keys are in the hint: they are faster than the page (D-384).
            Control.blockLabel(Strings.zoomLabel)
            BracketChoice(
                words: WindowZoom.steps.map { Strings.format(Strings.zoomStep, $0) },
                chosen: WindowZoom.steps.firstIndex(of: WindowZoom.read(state.app.windowZoom)),
                size: Theme.textBody) { at in
                    if let at { state.change { $0.windowZoom = WindowZoom.steps[at] } }
                }
            QuietHint(Strings.zoomWhat).padding(.top, Theme.space6)

            // The notices are counts and need no switch (D-409); only the sound of a question has
            // one (D-375).
            Control.blockLabel(Strings.notifyLabel)
            SwitchRow(title: Strings.notifySound, isOn: state.app.notifySound, under: Strings.notifyWhat, size: Theme.textBody) { on in
                state.change { $0.notifySound = on }
            }
            .padding(.vertical, Theme.space4)

            VoiceSectionView(state: state)
        }
    }
}
