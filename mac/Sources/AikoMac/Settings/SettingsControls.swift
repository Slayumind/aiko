import AikoKit
import AppKit
import SwiftUI

/// The few controls the settings need, in the new look. The twin of Theme/Controls.xaml: a
/// switch, a tick, a field and a card you pick; the buttons are pairs of keys (PageKeys.swift). Corners are square, every
/// line is a hairline, and the one font is Geist Mono (D-435).
///
/// They live in one file so the settings pages and the checklist page cannot drift apart, which
/// is the same reason the WPF ones share a dictionary.
enum Control {
    /// Group labels on the site are small, mono and in capitals. The capitals are typed into
    /// strings.json, so no code upper-cases anything a translator wrote.
    static func sectionLabel(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textTiny))
            .foregroundStyle(Lit(Theme.quietText))
    }

    static func rowName(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.ink)
    }

    /// Wraps, as RowNote does in most places on Windows; a caller that wants one line says so.
    static func rowNote(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textTiny))
            .foregroundStyle(Lit(Theme.muted))
    }

    static func rowHint(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Lit(Theme.muted))
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
    }

    static func pageTitle(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textTitle, weight: .medium))
            .foregroundStyle(Theme.ink)
    }

    static func hairline() -> some View {
        Rule()
    }
}

extension View {
    /// The one hover of the window (D-161): what the mouse changes fades in and out with the hover
    /// curve, as Fade on Windows, and never snaps. A bare onHover that sets a state is refused by
    /// the design tests.
    func onHoverFading(_ set: @escaping (Bool) -> Void) -> some View {
        onHover { inside in
            withAnimation(Motion.curve(Motion.standard, Motion.hover)) { set(inside) }
        }
    }

    /// A hairline frame on the edge of the view, square as every frame of the new look.
    func hairlineFrame(_ colour: Color = Theme.hairline) -> some View {
        overlay(Rectangle().strokeBorder(colour, lineWidth: Theme.iconLine))
    }
}

/// A plan name or a count: mono on a faint plate.
struct Chip: View {
    let text: String

    var body: some View {
        Text(text)
            .font(Theme.mono(Theme.textTiny))
            .foregroundStyle(Theme.ink)
            .lineLimit(1)
            .officeChipFace()
    }
}

/// Both values stand in a row and the chosen one is in brackets: Off [On] (D-438). The brackets
/// of the other value keep their place, so nothing moves when it flips.
struct AikoSwitch: View {
    let isOn: Bool
    var enabled = true
    let set: (Bool) -> Void

    @State private var hovering = false

    var body: some View {
        HStack(spacing: 8) {
            value(Strings.switchOff, chosen: !isOn, tone: Theme.ink)
            value(Strings.switchOn, chosen: isOn, tone: Theme.positive)
        }
        .padding(.vertical, 3)
        .opacity(enabled ? 1 : 0.5)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 && enabled }
        .onTapGesture { if enabled { set(!isOn) } }
    }

    private func value(_ word: String, chosen: Bool, tone: Color) -> some View {
        let ink = chosen ? tone : (hovering ? Theme.ink : Theme.quietText)
        let brackets = chosen ? ink : Color.clear
        return (Text("[").foregroundColor(brackets) + Text(word).foregroundColor(ink) + Text("]").foregroundColor(brackets))
            .font(Theme.mono(Theme.textBody, weight: chosen ? .medium : .regular))
    }
}

/// A card you pick, with a small picture of a screen inside: the choice is seen and not read.
struct PickCard<Content: View>: View {
    let chosen: Bool
    let pick: () -> Void
    @ViewBuilder let content: () -> Content

    @State private var hovering = false

    var body: some View {
        content()
            .padding(11)
            .frame(maxWidth: .infinity)
            .lit(hovering)
            .background(chosen ? Theme.raised : .clear)
            .hairlineFrame()
            .contentShape(Rectangle())
            .onHoverFading { hovering = $0 }
            .onTapGesture(perform: pick)
    }
}

/// The one yes or no of the window (Keyline): «[x]» or «[ ]», then the words, which wrap, and a quiet
/// line under them that says what the choice does. The brackets are quiet, the sign is Positive. The
/// whole row hears the click, and the words grow one step brighter under the mouse. The twin of the
/// Tick and Dot styles in Controls.xaml.
struct Tick: View {
    let isOn: Bool
    let title: String
    var under: String?
    var underTone = Theme.quietText
    var medium = false
    var size: CGFloat = Theme.textSmall
    /// A short word beside the name, such as the plan of an environment.
    var chip = ""
    let press: () -> Void

    @State private var hovering = false

    /// How far the words stand from the left: «[x]» and the room after it.
    static let indent: CGFloat = 30

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 0) {
            (Text("[").foregroundColor(Theme.quietText)
                + Text(isOn ? "x" : " ").foregroundColor(Theme.positive)
                + Text("]").foregroundColor(Theme.quietText))
                .font(Theme.mono(size))
                .frame(width: Self.indent, alignment: .leading)
            VStack(alignment: .leading, spacing: medium ? 4 : 2) {
                HStack(spacing: 8) {
                    Text(title)
                        .font(Theme.mono(size, weight: medium ? .medium : .regular))
                        .foregroundStyle(hovering ? Theme.ink : Theme.muted)
                    if !chip.isEmpty { Chip(text: chip) }
                }
                if let under {
                    Text(under)
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(underTone)
                }
            }
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture(perform: press)
    }
}

/// A quiet line of a question, under its words and ticks.
struct QuietHint: View {
    let text: String

    init(_ text: String) { self.text = text }

    var body: some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Lit(Theme.quietText))
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
    }
}

/// A setting that is on or off, with the quiet line that says what it does.
struct SwitchRow: View {
    let title: String
    let isOn: Bool
    var under: String?
    var size: CGFloat = Theme.textSmall
    let set: (Bool) -> Void

    var body: some View {
        Tick(isOn: isOn, title: title, under: under, size: size) { set(!isOn) }
    }
}

/// A one line field in a hairline frame: one step brighter under the mouse, Ink with the keyboard.
struct NameField: View {
    @Binding var text: String
    var size: CGFloat = Theme.textSmall
    var placeholder = ""
    var onCommit: () -> Void = {}

    @FocusState private var focused: Bool
    @State private var hovering = false

    var body: some View {
        TextField(placeholder, text: $text)
            .textFieldStyle(.plain)
            .font(Theme.mono(size))
            .foregroundStyle(Theme.ink)
            .focused($focused)
            .onSubmit(onCommit)
            .onChange(of: focused) { _, now in if !now { onCommit() } }
            .padding(.horizontal, 8)
            .padding(.vertical, 5)
            .hairlineFrame(focused ? Theme.ink : hovering ? Theme.muted : Theme.hairline)
            .onHoverFading { hovering = $0 }
    }
}

/// The exact text Aiko is about to write into somebody else's file. Shown, not described.
struct CodeBlock: View {
    let text: String

    var body: some View {
        Text(text)
            .font(Theme.mono(Theme.textTiny))
            .foregroundStyle(Theme.ink)
            .textSelection(.enabled)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.horizontal, 10)
            .padding(.vertical, 8)
            .background(Theme.background)
            .hairlineFrame()
    }
}

/// One choice out of a list, as a menu. The twin of Theme/DropDown.cs.
struct DropDown: View {
    let items: [String]
    let index: Int

    /// Group titles, each above the item with its index. A title cannot be picked.
    var headers: [Int: String] = [:]
    let pick: (Int) -> Void

    var body: some View {
        Menu {
            ForEach(Array(items.enumerated()), id: \.offset) { at, item in
                if let header = headers[at] {
                    if at > 0 { Divider() }
                    Text(header)
                }
                Button(item) { pick(at) }
            }
        } label: {
            HStack(spacing: 6) {
                Text(items.indices.contains(index) ? items[index] : "—")
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(Theme.ink)
                    .lineLimit(1)
                Spacer(minLength: 4)
                PathMark(data: PathMark.chevron, box: CGSize(width: 8, height: 5))
            }
            .padding(.horizontal, 10)
            .frame(height: 30)
            .hairlineFrame()
        }
        // A borderless menu draws an arrow of its own before the label and drops the plate the
        // label asked for, so the button style is the plain one and the whole face is ours.
        .menuStyle(.button)
        .buttonStyle(.plain)
        .menuIndicator(.hidden)
        .fixedSize(horizontal: false, vertical: true)
    }
}

/// "Saved", for a moment, after a change. With no Save button this is how the person knows the
/// change took (D-179). The twin of SavedMark.cs.
struct SavedMark: View {
    let shown: Bool

    var body: some View {
        HStack(spacing: 5) {
            PathMark(data: PathMark.saved, box: CGSize(width: 10, height: 8), lineWidth: Theme.iconLine, tone: Theme.positive)
            Text(Strings.saved)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Lit(Theme.muted))
        }
        .opacity(shown ? 1 : 0)
        .animation(Motion.curve(Motion.standard, Motion.hover), value: shown)
        .allowsHitTesting(false)
    }
}

/// A block that unfolds under something. The twin of Theme/RevealPanel.cs.
struct Reveal<Content: View>: View {
    let isOpen: Bool
    @ViewBuilder let content: () -> Content

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if isOpen {
                content()
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .animation(Motion.curve(Motion.standard, Motion.screen), value: isOpen)
    }
}

/// Rows of settings in one hairline frame, split by hairlines.
struct RowsBox<Content: View>: View {
    @ViewBuilder let content: () -> Content

    var body: some View {
        VStack(alignment: .leading, spacing: 0) { content() }
            .frame(maxWidth: .infinity, alignment: .leading)
            .hairlineFrame()
    }
}

extension View {
    /// The box of a warning (CautionBox).
    func cautionBox() -> some View {
        frame(maxWidth: .infinity, alignment: .leading)
            .background(Theme.cautionZone)
            .hairlineFrame(Theme.cautionZoneLine)
    }
}

/// The picture of a screen beside each answer of "where to show Aiko". The menu bar runs along the
/// top of every Mac screen, so the mark sits up there and not down by a taskbar.
struct ScreenPicture: View {
    enum Where {
        case menuBar
        case island
    }

    let show: Where
    var height: CGFloat = 46

    var body: some View {
        ZStack(alignment: .top) {
            Rectangle().fill(Theme.background)

            switch show {
            case .menuBar:
                ZStack(alignment: .trailing) {
                    Rectangle().fill(Theme.raised).frame(height: 8)
                    Rectangle().fill(Theme.ink).frame(width: 5, height: 5).padding(.trailing, 6)
                }
                .frame(height: 8)
            case .island:
                Rectangle()
                    .fill(Theme.raised)
                    .frame(width: 38, height: 9)
            }
        }
        .frame(height: height)
        .hairlineFrame()
    }
}

/// Picking a folder, the one dialog the settings window opens.
enum FolderPicker {
    @MainActor
    static func pick(title: String) -> String? {
        let panel = NSOpenPanel()
        panel.message = title
        panel.canChooseFiles = false
        panel.canChooseDirectories = true
        panel.allowsMultipleSelection = false
        panel.prompt = title

        return panel.runModal() == .OK ? panel.url?.path : nil
    }
}
