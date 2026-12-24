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

    /// The caption over a block of a page, with the room that parts two blocks. The twin of BlockLabel.
    static func blockLabel(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Lit(Theme.quietText))
            .padding(.top, 24)
            .padding(.bottom, Theme.space8)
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

/// A short word on a faint plate.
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

/// A place where Aiko waits: a small picture of a screen and its name, so the choice is seen and not
/// read. The chosen name is in brackets, and its picture has a line of Ink.
struct PlaceCard: View {
    let name: String
    let show: ScreenPicture.Where
    let chosen: Bool
    let pick: () -> Void

    @State private var hovering = false

    var body: some View {
        VStack(alignment: .leading, spacing: Theme.space6) {
            ScreenPicture(show: show)
                .hairlineFrame(chosen ? Theme.ink : hovering ? Theme.muted : Theme.hairline)
            Text(BracketChoice.bracketed(name, chosen))
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(chosen ? Theme.ink : hovering ? Theme.muted : Theme.quietText)
        }
        .frame(width: 170, alignment: .leading)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture(perform: pick)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(name)
        .accessibilityAddTraits(chosen ? [.isButton, .isSelected] : .isButton)
    }
}

/// The one yes or no of the window (Keyline): «[x]» or «[ ]», then the words, which wrap, and a quiet
/// line under them that says what the choice does. The brackets are quiet, the sign is Positive. The
/// whole row hears the click, and the words grow one step brighter under the mouse. The twin of the
/// Tick style in Controls.xaml.
struct Tick: View {
    let isOn: Bool
    let title: String
    var under: String?
    var size: CGFloat = Theme.textSmall
    /// A quiet word after the name, such as the plan of an environment.
    var aside = ""
    let press: () -> Void

    @State private var hovering = false
    @FocusState private var focused: Bool

    /// How far the words stand from the left: «[x]» and the room after it.
    static let indent: CGFloat = 30

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 0) {
            (Text("[").foregroundColor(Theme.quietText)
                + Text(isOn ? "x" : " ").foregroundColor(Theme.positive)
                + Text("]").foregroundColor(Theme.quietText))
                .font(Theme.mono(size))
                .frame(width: Self.indent, alignment: .leading)
            VStack(alignment: .leading, spacing: 2) {
                (Text(title).foregroundColor(hovering ? Theme.ink : Theme.muted)
                    + Text(aside.isEmpty ? "" : " · " + aside).foregroundColor(Theme.quietText))
                    .font(Theme.mono(size))
                if let under {
                    Text(under)
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(Theme.quietText)
                }
            }
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture(perform: press)
        .focusable()
        .focused($focused)
        .focusEffectDisabled()
        .onKeyPress(.space, phases: .down) { _ in
            press()
            return .handled
        }
        .focusRing(focused)
        // VoiceOver hears one tick: its name with the quiet word, on or off, and what it does.
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(aside.isEmpty ? title : title + ", " + aside)
        .accessibilityValue(isOn ? "1" : "0")
        .accessibilityHint(under ?? "")
        .accessibilityAddTraits(.isToggle)
        .accessibilityAction(.default, press)
    }
}

extension View {
    /// The focus of the keyboard (Keyline): a line of Ink around the thing, on a ring of Background
    /// that fills the gap. The twin of Widgets.FocusRing.
    func focusRing(_ focused: Bool) -> some View {
        overlay {
            if focused {
                ZStack {
                    Rectangle().strokeBorder(Theme.background, lineWidth: Theme.focusGap).padding(Theme.ruleLine - Theme.focusRing)
                    Rectangle().strokeBorder(Theme.ink, lineWidth: Theme.ruleLine).padding(-Theme.focusRing)
                }
                .allowsHitTesting(false)
            }
        }
    }
}

/// A quiet line that explains: under the words and ticks of a question, and beside the pairs of a page.
struct QuietHint: View {
    let text: String
    let tone: Color

    init(_ text: String, tone: Color = Theme.quietText) {
        self.text = text
        self.tone = tone
    }

    var body: some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(tone)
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
    /// Somebody types in it now, for a page that fills the field again when the value changes.
    var onFocus: (Bool) -> Void = { _ in }
    var onCommit: () -> Void = {}

    @FocusState private var focused: Bool

    var body: some View {
        TextField(placeholder, text: $text)
            .focused($focused)
            .onSubmit(onCommit)
            .onChange(of: focused) { _, now in
                onFocus(now)
                if !now { onCommit() }
            }
            .fieldFace(size, focused: focused)
    }
}

/// The same field for a word nobody may read, such as a key.
struct SecretField: View {
    @Binding var text: String
    let onSubmit: () -> Void

    @FocusState private var focused: Bool

    var body: some View {
        SecureField("", text: $text)
            .focused($focused)
            .onSubmit(onSubmit)
            .fieldFace(Theme.textSmall, focused: focused)
    }
}

private struct FieldFace: ViewModifier {
    let size: CGFloat
    let focused: Bool

    @State private var hovering = false

    func body(content: Content) -> some View {
        content
            .textFieldStyle(.plain)
            .font(Theme.mono(size))
            .foregroundStyle(Theme.ink)
            .padding(.horizontal, 8)
            .padding(.vertical, 6)
            .hairlineFrame(focused ? Theme.ink : hovering ? Theme.muted : Theme.hairline)
            .onHoverFading { hovering = $0 }
    }
}

private extension View {
    func fieldFace(_ size: CGFloat, focused: Bool) -> some View {
        modifier(FieldFace(size: size, focused: focused))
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
/// change took (D-179). The word stands at the right end of the keys line and lands with the snap,
/// shifted on a plate of Ink. The twin of SavedMark.cs.
struct SavedMark: View {
    let shown: Bool
    /// The number of the change it speaks of: another one lands anew.
    let change: Int

    @State private var frame: Int?
    @State private var tween = Tween()

    var body: some View {
        let shifted = SpiceFrames.isShifted(frame, of: Int(Theme.snapFrames))
        ZStack {
            if shown {
                Text(Strings.saved)
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(shifted ? Theme.background : Theme.muted)
                    .background(shifted ? Theme.ink : .clear)
                    .offset(x: shifted ? -Theme.shift : 0)
                    .fixedSize()
                    .transition(.asymmetric(insertion: .identity, removal: .opacity))
            }
        }
        .animation(Motion.curve(Motion.standard, Motion.screen), value: shown)
        .onChange(of: change) {
            tween.run(Motion.screen, nil) { frame = SpiceFrames.frame($0, of: Int(Theme.snapFrames)) }
        }
        .allowsHitTesting(false)
    }
}

/// The two ends of a frame, each running slotCorner along the top and the bottom: the open contour of
/// a slot (Keyline, "Slot"). The twin of SlotFrame.cs.
struct SlotFrame: Shape {
    func path(in rect: CGRect) -> Path {
        let half = Theme.ruleLine / 2
        let box = rect.insetBy(dx: half, dy: half)
        let corner = Theme.slotCorner
        var path = Path()
        for (edge, inside) in [(box.minX, box.minX + corner), (box.maxX, box.maxX - corner)] {
            path.move(to: CGPoint(x: inside, y: box.minY))
            path.addLine(to: CGPoint(x: edge, y: box.minY))
            path.addLine(to: CGPoint(x: edge, y: box.maxY))
            path.addLine(to: CGPoint(x: inside, y: box.maxY))
        }
        return path
    }
}

/// The head of a page of the settings. It is set letter by letter when another page opens; the head
/// of the first page stands at once.
struct PageHead: View {
    let title: String

    @Environment(\.settingsWidth) private var width
    @Environment(\.settingsPageTurned) private var turned
    @State private var share = 1.0
    @State private var tween = Tween()

    var body: some View {
        Head(text: SpiceFrames.typed(title, share), windowWidth: width)
            .accessibilityLabel(title)
            .onAppear {
                if turned { tween.run(Motion.screen, nil) { share = $0 } }
            }
    }
}

private struct SettingsPageTurnedKey: EnvironmentKey {
    static let defaultValue = false
}

extension EnvironmentValues {
    /// Whether another page was opened since the panel was built.
    var settingsPageTurned: Bool {
        get { self[SettingsPageTurnedKey.self] }
        set { self[SettingsPageTurnedKey.self] = newValue }
    }
}

private struct SettingsWidthKey: EnvironmentKey {
    static let defaultValue: CGFloat = 1000
}

extension EnvironmentValues {
    /// The width of the window the settings stand in: a head follows it.
    var settingsWidth: CGFloat {
        get { self[SettingsWidthKey.self] }
        set { self[SettingsWidthKey.self] = newValue }
    }
}

private struct SettingsPageWidthKey: EnvironmentKey {
    static let defaultValue: CGFloat = 708
}

extension EnvironmentValues {
    /// The width of the place of the page, from the menu to the edge of the window: the ground of a
    /// row reaches both.
    var settingsPageWidth: CGFloat {
        get { self[SettingsPageWidthKey.self] }
        set { self[SettingsPageWidthKey.self] = newValue }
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
    var height: CGFloat = 58

    var body: some View {
        ZStack(alignment: .top) {
            Rectangle().fill(Theme.background)

            switch show {
            case .menuBar:
                ZStack(alignment: .trailing) {
                    Rectangle().fill(Theme.barTrack)
                    Rectangle().fill(Theme.positive).frame(width: 5, height: 5).padding(.trailing, Theme.space8)
                }
                .frame(height: 9)
            case .island:
                Rectangle().fill(Theme.barTrack).frame(width: 40, height: 9)
            }
        }
        .frame(height: height)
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
