import AikoKit
import SwiftUI

/// One button for the whole window, the twin of Widgets.Flat: every button is outlined. The main
/// action has the brighter line and medium words, a ghost one has no line, the red one stops
/// something.
struct WindowButton: View {
    enum Look {
        case main
        case outlined
        case ghost
        case danger
    }

    let title: String
    var look = Look.outlined
    var plus = false
    var aside: String?
    /// The colours of the words and the key, when the caller gives its own, such as the colour of a
    /// limit near its end (D-537).
    var words: Color?
    var asideTone: Color?
    let press: () -> Void

    var body: some View {
        Button(action: press) {
            // The gaps of Widgets.Flat: 8 after the plus, 12 before the key at the right end.
            HStack(spacing: 0) {
                if plus {
                    LineMark(data: "M5,0 L5,10 M0,5 L10,5", tone: ink)
                        .padding(.trailing, 8)
                }
                Text(title)
                    .font(Theme.mono(Theme.textBody, weight: look == .main ? .medium : .regular))
                    .foregroundStyle(Lit(words ?? ink))
                    .lineLimit(1)
                if let aside {
                    Spacer(minLength: 12)
                    Text(aside).font(Theme.mono(Theme.textTiny)).foregroundStyle(Lit(asideTone ?? Theme.muted))
                }
            }
            .padding(.horizontal, 12)
            .frame(height: 32)
            .modifier(HoverLight())
            .hairlineFrame(line)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
    }

    private var ink: Color {
        switch look {
        case .danger: Theme.destructive
        case .ghost: Theme.muted
        case .main, .outlined: Theme.ink
        }
    }

    private var line: Color {
        switch look {
        case .main: Theme.muted
        case .danger: Theme.destructive
        case .outlined: Theme.hairline
        case .ghost: .clear
        }
    }
}
