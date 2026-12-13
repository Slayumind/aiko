import AikoKit
import SwiftUI

// The one hover of the window (D-540), the twin of Hover.cs on Windows. Under the mouse the
// words, icons and lines of an element grow one step brighter: quiet to muted, muted to ink,
// hairline to muted. Nothing lays a ground under them: a ground means "chosen". Colours of states
// and decks keep their own.

private struct HoverLitKey: EnvironmentKey {
    static let defaultValue = false
}

extension EnvironmentValues {
    /// True inside an element that is under the mouse, or lit for another reason.
    var hoverLit: Bool {
        get { self[HoverLitKey.self] }
        set { self[HoverLitKey.self] = newValue }
    }
}

/// A colour of the window that grows one step brighter inside a lit element. Every neutral text
/// and mark of a row takes its colour through it.
struct Lit: ShapeStyle {
    let tone: Color

    init(_ tone: Color) {
        self.tone = tone
    }

    func resolve(in environment: EnvironmentValues) -> Color {
        environment.hoverLit ? Lit.step(tone) ?? tone : tone
    }

    /// One step brighter; every other colour is a state, a deck or already ink, and stays.
    static func step(_ tone: Color) -> Color? {
        switch tone {
        case Theme.quietText: return Theme.muted
        case Theme.muted: return Theme.ink
        case Theme.hairline: return Theme.muted
        case Theme.limitNearMuted: return Theme.limitNear
        case Theme.limitCloseMuted: return Theme.caution
        case Theme.limitEndMuted: return Theme.destructive
        default: return nil
        }
    }
}

extension View {
    /// Lights the view: what takes its colour through Lit fades one step brighter over the hover
    /// time. An icon button inside sets its own light, so it keeps its own hover.
    func lit(_ on: Bool) -> some View {
        environment(\.hoverLit, on)
            .animation(Motion.curve(Motion.standard, Motion.hover), value: on)
    }
}

/// Lights the view while the mouse is over it.
struct HoverLight: ViewModifier {
    @State private var hovered = false

    func body(content: Content) -> some View {
        content
            .lit(hovered)
            .onHoverFading { hovered = $0 }
    }
}
