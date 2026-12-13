import AikoKit
import SwiftUI

/// The title bar of the window from two branches (D-595), the twin of ShowBar in
/// TerminalPanel.TitleBar.cs: «Aiko · Агенты» on the left, the search and the settings on the right.
/// The three window buttons of the Mac stand where Windows has its own, on the other side, so the
/// title comes right after them.
struct TitleBarView: View {
    @ObservedObject var state: TerminalState

    /// The height of the bar, as TerminalPanel.BarHeight.
    static let height: CGFloat = 40

    /// Room for the three window buttons of the Mac on the left.
    static let windowButtons: CGFloat = 76

    var body: some View {
        HStack(spacing: 0) {
            Color.clear.frame(width: Self.windowButtons)
            Text("Aiko")
                .font(Theme.mono(Theme.textBody, weight: .medium))
                .tracking(Theme.textBody * Theme.titleTracking)
                .foregroundStyle(Theme.ink)
                .padding(.leading, 4)
            // The first run has nothing to switch: its bar keeps only the window buttons (D-394).
            if !state.firstRun {
                Text(" · " + state.where)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.muted)
                    .lineLimit(1)
                    .truncationMode(.tail)
                Spacer(minLength: 8)
                BarButton(tip: Strings.officeSearchTip, lit: state.searching, action: { state.onSearch?() }) {
                    Glyph("search", .medium, state.searching ? Theme.ink : Theme.muted)
                }
                // The last button of the bar: on the Mac nothing stands after it, so its plate ends at the
                // edge of the window.
                BarButton(tip: state.settingsOpen ? Strings.settingsCloseTip : Strings.settings, lit: state.settingsOpen,
                          trailing: 0, action: { state.onSettings?() }) {
                    Glyph(path: BarMarks.gear, name: "bar-gear", .medium)
                }
                .overlay(alignment: .topTrailing) {
                    // A quiet dot while a newer version is out (D-391); the General page says which.
                    if state.updateDot {
                        Circle().fill(Theme.positive).frame(width: 6, height: 6)
                            .padding(.top, 6).padding(.trailing, 7)
                            .allowsHitTesting(false)
                    }
                }
            } else {
                Spacer(minLength: 0)
            }
        }
        .frame(height: Self.height)
        .background(Theme.background)
        .overlay(alignment: .bottom) { Rule() }
    }
}

/// A button of the bar, as BarButton on Windows: under the mouse its mark grows brighter (D-540).
/// While what it opens is open, a plate reaches from the top of the window to the line under the
/// bar.
struct BarButton<Mark: View>: View {
    let tip: String
    var width = Theme.actionTitle
    var lit = false
    var trailing: CGFloat = 4
    let action: () -> Void
    @ViewBuilder let mark: () -> Mark

    @State private var hovered = false

    var body: some View {
        Button(action: action) {
            mark()
                .frame(width: width)
                .frame(maxHeight: .infinity)
                .lit(hovered)
                .background(Theme.raised.opacity(lit ? 1 : 0))
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .padding(.trailing, trailing)
        .padding(.bottom, 1)
        .onHoverFading { hovered = $0 }
        .tip(tip)
    }
}
