import AikoKit
import SwiftUI

/// The hold of Space or of the mouse on a red pair (D-557, D-589): half a second, and then
/// confirmed is called once. Released earlier, nothing happens. A timer runs only while the key is
/// down. The twin of HoldFill.cs.
@MainActor
final class HoldModel: ObservableObject {
    /// How full the hold is, from 0 to 1.
    @Published private(set) var progress: Double = 0

    var confirmed: (() -> Void)?

    private let hold: HoldToConfirm
    private var frames: Timer?

    /// The clock comes in for a check that holds without waiting.
    init(now: @escaping () -> Date = Date.init) {
        hold = HoldToConfirm(now: now)
    }

    var holding: Bool { hold.holding }

    /// The key or the mouse went down. Repeats of a held key change nothing.
    func press() {
        hold.press()
        if frames == nil {
            let timer = Timer(timeInterval: Motion.holdFrame, repeats: true) { [weak self] _ in
                MainActor.assumeIsolated { self?.follow() }
            }
            frames = timer
            RunLoop.main.add(timer, forMode: .common)
        }
        follow()
    }

    /// The key or the mouse went up, or Esc: the fill is empty again unless the hold has ended.
    func release() {
        hold.release()
        follow()
    }

    private func follow() {
        let done = hold.tick()
        progress = hold.progress
        if !hold.holding {
            frames?.invalidate()
            frames = nil
        }
        if done {
            // Before the step: it may hand the keys to another session at once.
            SpentKey.confirmed()
            confirmed?()
        }
    }

    /// For a picture: the fill as full as asked.
    func showForCheck(_ progress: Double) { self.progress = progress }
}

/// The fill that grows from the left while the hold lasts. It lies under the words of a strip or a
/// row.
struct HoldFill: View {
    @ObservedObject var hold: HoldModel
    var tone = Theme.dangerHold

    var body: some View {
        Rectangle()
            .fill(tone)
            .scaleEffect(x: hold.progress, anchor: .leading)
            .allowsHitTesting(false)
    }
}

/// The red strip that asks before a delete (D-552, D-555): a red frame with «Удалить навсегда» in a
/// gap of its top line, and plain words inside of what goes and what stays, the names in ink.
/// Holding Space or the red pair fills it from the left. The green one ships a release (D-591). The
/// twin of HoldStrip.cs.
struct HoldStrip<Extra: View>: View {
    let hold: HoldModel
    /// The text with {0}, {1} and on for the names.
    let words: String
    var names: [String] = []
    var caption = Strings.holdStripCaption
    var ready = false
    /// The question waits for its answer and holds the window (OpenQuestion). The green strip asks
    /// nothing, and a strip that stays after its answer asks no more.
    var asks = true
    @ViewBuilder var extra: () -> Extra

    var body: some View {
        TitledFrame(padding: EdgeInsets(top: 4, leading: 0, bottom: 10, trailing: 0), line: tone) {
            Text(caption).font(Theme.mono(Theme.textSmall)).foregroundStyle(tone)
        } content: {
            VStack(alignment: .leading, spacing: 8) {
                WrappedText(NamedWords.text(words, names), size: Theme.textSmall)
                extra()
            }
            .padding(.horizontal, 14)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .background {
            HoldFill(hold: hold, tone: ready ? Theme.readyHold : Theme.dangerHold)
                .padding(.top, Theme.textSmall / 2)
        }
        .fixedSize(horizontal: false, vertical: true)
        .background(AnswerSpot(asks: asks && !ready))
    }

    private var tone: Color { ready ? Theme.positive : Theme.destructive }
}

extension HoldStrip where Extra == EmptyView {
    init(hold: HoldModel, words: String, names: [String] = [], caption: String = Strings.holdStripCaption, ready: Bool = false) {
        self.init(hold: hold, words: words, names: names, caption: caption, ready: ready) { EmptyView() }
    }
}

/// Words with holes: the plain parts muted, the names in ink.
@MainActor
enum NamedWords {
    static func text(_ words: String, _ names: [String]) -> Text {
        var rest = Substring(words)
        var text = Text("")
        while let open = rest.range(of: "{"), let close = rest[open.upperBound...].range(of: "}"),
              let at = Int(rest[open.upperBound..<close.lowerBound]) {
            text = text + Text(String(rest[..<open.lowerBound])).foregroundColor(Theme.muted)
                + Text(at < names.count ? names[at] : "").foregroundColor(Theme.ink)
            rest = rest[close.upperBound...]
        }
        return text + Text(String(rest)).foregroundColor(Theme.muted)
    }
}

/// A text of a list or a document that wraps, with the line height of the mockups (LineShare).
struct WrappedText: View {
    private let text: Text
    private let size: CGFloat

    init(_ text: Text, size: CGFloat) {
        self.text = text
        self.size = size
    }

    var body: some View {
        text
            .font(Theme.mono(size))
            .lineSpacing(Self.extra(size))
            .padding(.vertical, Self.extra(size) / 2)
            .fixedSize(horizontal: false, vertical: true)
    }

    /// What LineShare adds to the natural line of the font at this size.
    static func extra(_ size: CGFloat) -> CGFloat {
        let font = Theme.monoFont(size)
        return max(0, size * Theme.lineShare - (font.ascender - font.descender + font.leading))
    }
}
