import AikoKit
import SwiftUI

/// The bar at the top of every Office screen and of the card, as in the mockups: what the screen is
/// on the left, its actions as icons on the right (D-473), a hairline under it. The twin of
/// OfficeHeader.cs: 44 high with its line, 20 inside on the left and 6 on the right. The left part
/// takes the room the actions leave.
struct OfficeBar<Left: View, Actions: View>: View {
    @ViewBuilder let left: () -> Left
    @ViewBuilder let actions: () -> Actions

    static var height: CGFloat { 43 }

    var body: some View {
        VStack(spacing: 0) {
            HStack(spacing: 0) {
                left()
                    .frame(maxWidth: .infinity, alignment: .leading)
                HStack(spacing: 0) {
                    actions()
                }
            }
            .padding(.leading, Theme.pageGutter)
            .padding(.trailing, 6)
            .frame(height: Self.height)
            Rule()
        }
    }
}

/// The name of a screen with a number after it in quiet text: "Decks 6".
struct OfficeTitle: View {
    let text: String
    var count: Int?

    var body: some View {
        HStack(spacing: 8) {
            Text(text)
                .font(Theme.mono(Theme.textBody, weight: .medium))
                .foregroundStyle(Theme.ink)
            if let count {
                Text("\(count)")
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.quietText)
            }
        }
        .lineLimit(1)
    }
}

/// "Decks / [icon] name" of a screen under the deck list. "Decks" goes back to the list.
struct OfficeCrumb<Icon: View>: View {
    let scene: OfficeScene?
    @ViewBuilder let icon: () -> Icon
    let name: String

    @State private var hovering = false

    var body: some View {
        HStack(spacing: 0) {
            Text(Strings.officeDecks + " /")
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(hovering ? Theme.ink : Theme.quietText)
                .onHoverFading { hovering = $0 }
                .onTapGesture { scene?.go(OfficePlace(.decks)) }
            icon()
                .padding(.horizontal, 8)
            Text(name)
                .font(Theme.mono(Theme.textBody, weight: .medium))
                .foregroundStyle(Theme.ink)
                .truncationMode(.tail)
        }
        .lineLimit(1)
    }
}

/// The square of an icon action, the twin of ActionSize on Windows: a bar action is 38 by 38 on
/// the Raised ground, a row action 28 by 28 on the light layer, since the row under it is lit.
enum ActionSize {
    case bar
    case row
    /// A quiet button of a list, as small as the buttons of a folder.
    case quiet

    var side: CGFloat {
        switch self {
        case .bar: Theme.actionBar
        case .row: Theme.actionRow
        case .quiet: 22
        }
    }
}

/// An action of a bar or a row: an icon of 16 in its square (12 when quiet), in its tone. Under the mouse the
/// square gets its ground and the icon the hover tone: Ink, or Positive for done and Destructive
/// for delete (D-479). The tip says what it does.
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
            Glyph(icon, size == .quiet ? .small : .medium, hovering ? hoverTone : tone)
                .frame(width: size.side, height: size.side)
                .background(ground.opacity(hovering ? 1 : 0))
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { inside in
            withAnimation(Motion.curve(Motion.standard, Motion.hover)) { hovering = inside }
        }
        .tip(tip)
    }

    private var ground: Color {
        size == .bar ? Theme.raised : Theme.hoverLayer
    }
}
