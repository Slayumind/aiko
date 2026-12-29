import AikoKit
import AppKit
import SwiftUI

/// A pair of the keys line and what it does. Run is the action of the key. For a pair that holds,
/// run starts the hold when the mouse goes down on it and release ends it when the mouse goes up,
/// as the key down and the key up do.
struct KeyAction {
    let pair: KeyPair
    let run: @MainActor () -> Void
    var release: (@MainActor () -> Void)?

    init(_ pair: KeyPair, _ run: @escaping @MainActor () -> Void, release: (@MainActor () -> Void)? = nil) {
        self.pair = pair
        self.run = run
        self.release = release
    }
}

/// The keys of a screen: its pairs with each key once, and the pair a pressed key runs.
@MainActor
enum KeyActions {
    /// Of two pairs with one key the first is kept, so the line never offers a pair its key cannot
    /// reach.
    static func once(_ actions: [KeyAction]) -> [KeyAction] {
        var seen: Set<String> = []
        return actions.filter { $0.pair.key.isEmpty || seen.insert($0.pair.key).inserted }
    }

    /// A key went down: the open pair with this key runs, so a key does what its pair says and
    /// nothing the line does not offer (D-609). A held pair starts its hold once. True when a pair
    /// took the key.
    static func press(_ event: NSEvent, in actions: [KeyAction]) -> Bool {
        guard let name = KeyNames.of(event),
              let action = once(actions).first(where: { runs($0.pair, on: name) && $0.pair.tone != .closed }) else { return false }
        if !(action.pair.holds && event.isARepeat) {
            action.run()
        }
        return true
    }

    /// A held pair says how long, «Space 0.5s»; its key is the key of the hold.
    private static func runs(_ pair: KeyPair, on name: String) -> Bool {
        name == (pair.holds ? InputMap.key(.hold) : pair.key)
    }

    /// A key went up: the hold of its pair ends. True when a held pair has this key.
    static func release(_ event: NSEvent, in actions: [KeyAction]) -> Bool {
        guard let name = KeyNames.of(event),
              let action = actions.first(where: { $0.pair.holds && runs($0.pair, on: name) }) else { return false }
        action.release?()
        return true
    }
}

/// A key of the keyboard in the words of InputMap: «Cmd+Shift+W», «Esc», «→». The place of the key
/// decides, not the letter it types, so the keys work with a Russian layout too. The twin of
/// InputKeys.cs.
enum KeyNames {
    static func of(_ event: NSEvent) -> String? {
        guard let key = plain[event.keyCode] else { return nil }
        var name = ""
        if event.modifierFlags.contains(.control) { name += "Ctrl+" }
        if event.modifierFlags.contains(.command) { name += "Cmd+" }
        if event.modifierFlags.contains(.option) { name += "Alt+" }
        if event.modifierFlags.contains(.shift) { name += "Shift+" }
        return name + key
    }

    /// The name with the arrows of a list and of a step under the one name of their action: «↑↓» and
    /// «Shift+←→».
    static func ofPair(_ event: NSEvent) -> String? {
        switch of(event) {
        case "↑", "↓": InputMap.key(.pick)
        case "Shift+←", "Shift+→": InputMap.key(.step)
        case let name: name
        }
    }

    /// Where an arrow goes: −1 up or left, +1 down or right.
    static func step(_ event: NSEvent) -> Int { event.keyCode == 126 || event.keyCode == 123 ? -1 : 1 }

    /// The codes of the ANSI layout.
    static let plain: [UInt16: String] = [
        0: "A", 11: "B", 8: "C", 2: "D", 14: "E", 3: "F", 5: "G", 4: "H", 34: "I", 38: "J", 40: "K",
        37: "L", 46: "M", 45: "N", 31: "O", 35: "P", 12: "Q", 15: "R", 1: "S", 17: "T", 32: "U",
        9: "V", 13: "W", 7: "X", 16: "Y", 6: "Z",
        29: "0", 18: "1", 19: "2", 20: "3", 21: "4", 23: "5", 22: "6", 26: "7", 28: "8", 25: "9",
        36: "Enter", 76: "Enter", 49: "Space", 53: "Esc", 48: "Tab", 51: "Del", 117: "Del",
        123: "←", 124: "→", 125: "↓", 126: "↑",
        122: "F1", 120: "F2", 99: "F3", 118: "F4", 96: "F5", 97: "F6",
    ]
}

/// The keys line at the bottom of a screen or a window (DESIGN, «Строка клавиш»): a hairline over
/// it, then the pairs «key verb» 16 apart, the key muted and the verb quiet. Ready is ink, closed
/// keeps its key and its verb goes pale, danger is red always. Every pair is a button. The line
/// never wraps; a pair that does not fit is left out whole, with the ones after it. The pairs of the
/// window (KeyPairs.ofWindow) keep their place at the right end. The twin of KeysLine.cs.
struct KeysLine<Said: View>: View {
    let actions: [KeyAction]
    /// A word the screen says at the right end of the line for a moment, such as «Saved».
    @ViewBuilder let said: () -> Said

    var body: some View {
        let shown = KeyActions.once(actions)
        HStack(spacing: Theme.keysPairGap) {
            WholeRow(gap: Theme.keysPairGap) { pairs(shown.filter { !KeyPairs.ofWindow($0.pair) }) }
                .frame(maxWidth: .infinity, alignment: .leading)
            pairs(shown.filter { KeyPairs.ofWindow($0.pair) })
            said()
        }
        .padding(.horizontal, Theme.pageGutter)
        .frame(maxWidth: .infinity, alignment: .leading)
        .frame(height: Theme.keysBar)
        .background(AnswerSpot())
        .background(Theme.background)
        .overlay(alignment: .top) { Rule() }
    }

    private func pairs(_ actions: [KeyAction]) -> some View {
        ForEach(Array(actions.enumerated()), id: \.offset) { _, action in
            KeyPairButton(action: action)
        }
    }
}

extension KeysLine where Said == EmptyView {
    init(actions: [KeyAction]) {
        self.init(actions: actions) { EmptyView() }
    }
}

/// One pair as a button with no frame: the key and the verb, in the tones of the pair. With no key
/// it is the verb alone: a click runs it, while a field beside it takes the letters.
struct KeyPairButton: View {
    let action: KeyAction

    @State private var hovered = false
    @State private var held = false

    var body: some View {
        let pair = action.pair
        HStack(spacing: pair.key.isEmpty ? 0 : Theme.keysKeyGap) {
            Text(pair.key).foregroundStyle(hovered ? hover : pair.tone == .ready ? Theme.ink : danger ?? Theme.muted)
            Text(pair.verb)
                .foregroundStyle(hovered ? hover : pair.tone == .ready ? Theme.ink : danger ?? Theme.quietText)
                .opacity(pair.tone == .closed ? Theme.offOpacity : 1)
        }
        .font(Theme.mono(Theme.textSmall))
        .lineLimit(1)
        .fixedSize()
        .contentShape(Rectangle())
        .onHoverFading { hovered = $0 }
        .gesture(press)
    }

    private var danger: Color? { action.pair.tone == .danger ? Theme.destructive : nil }

    private var hover: Color { action.pair.tone == .danger ? Theme.destructiveLight : Theme.ink }

    /// A plain pair runs on the click; a held one starts on the press and ends when the mouse goes
    /// up, on the pair or beside it.
    private var press: some Gesture {
        DragGesture(minimumDistance: 0)
            .onChanged { _ in
                if action.pair.holds, !held {
                    held = true
                    action.run()
                }
            }
            .onEnded { end in
                if action.pair.holds {
                    held = false
                    action.release?()
                } else if abs(end.translation.width) < 6, abs(end.translation.height) < 6 {
                    action.run()
                }
            }
    }
}

/// A row of elements from the left that shows each one whole or not at all: the first element that
/// does not fit, and every one after it, takes no room and is not drawn. The twin of WholeRow.cs.
struct WholeRow: Layout {
    var gap: CGFloat = 0

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let places = places(subviews, room: proposal.width ?? .infinity)
        return CGSize(
            width: places.last.map { $0.left + $0.size.width } ?? 0,
            height: subviews.map { $0.sizeThatFits(.unspecified).height }.max() ?? 0)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let places = places(subviews, room: bounds.width)
        for (at, view) in subviews.enumerated() {
            if at < places.count {
                view.place(at: CGPoint(x: bounds.minX + places[at].left, y: bounds.midY), anchor: .leading, proposal: .unspecified)
            } else {
                // Not drawn: far outside of every window.
                view.place(at: CGPoint(x: bounds.minX - 100_000, y: bounds.midY), anchor: .leading, proposal: .unspecified)
            }
        }
    }

    private func places(_ subviews: Subviews, room: CGFloat) -> [(left: CGFloat, size: CGSize)] {
        var found: [(left: CGFloat, size: CGSize)] = []
        var left: CGFloat = 0
        for view in subviews {
            let size = view.sizeThatFits(.unspecified)
            if left + size.width > room + 0.5 { break }
            found.append((left, size))
            left += size.width + gap
        }
        return found
    }
}
