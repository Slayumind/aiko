import AikoKit
import SwiftUI

/// The square of an icon action, the twin of ActionSize on Windows: a bar action is 38 by 38 on
/// the Raised ground, a row action 28 by 28 on the light layer, since the row under it is lit.
enum ActionSize {
    case bar
    case row

    var side: CGFloat {
        switch self {
        case .bar: Theme.actionBar
        case .row: Theme.actionRow
        }
    }
}

/// An action of a bar or a row: an icon in its square, in its tone. The size chooses the icon
/// (D-536): 16 in a bar, 12 in a row, so a button inside a line of text is never bigger. Under the
/// mouse the icon takes the hover tone, with no ground (D-540): Ink, or Positive for done and
/// Destructive for delete (D-479). The tip says what it does. Its light is its own, so a lit row
/// does not light it.
struct OfficeAction: View {
    let icon: String
    let tip: String
    var hoverTone = Theme.ink
    var tone = Theme.muted
    var size = ActionSize.bar
    let action: () -> Void

    @State private var hovering = false

    var body: some View {
        Button(action: action) {
            Glyph(icon, size == .bar ? .medium : .small, hovering ? hoverTone : tone)
                .frame(width: size.side, height: size.side)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .lit(false)
        .onHover { inside in
            withAnimation(Motion.curve(Motion.standard, Motion.hover)) { hovering = inside }
        }
        .tip(tip)
    }
}
