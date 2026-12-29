import AikoKit
import AppKit
import Combine
import SwiftUI

/// The keys of the settings page that is open (D-558). A button of a page is a pair «key action» at
/// the right of its block: a click on the pair or its key does the action. A red pair opens a question
/// under its block, a red strip; while it is open the keys line of the window asks for Space held half
/// a second or Esc. The window hands every key down here. The twin of PageKeys.cs.
@MainActor
final class PageKeys: ObservableObject {
    /// The question open now, or nil.
    @Published private(set) var asking: SettingsQuestion?

    /// What Esc stops on the page before it closes the settings, as a sign-in in the browser.
    var stop: (@MainActor () -> Void)? {
        didSet { changed() }
    }

    /// A question opened or closed: the keys line follows.
    var changed: () -> Void = {}

    /// A part of the page that is to come into sight: a question as it opens, the open item of the
    /// checklist.
    let toShow = PassthroughSubject<AnyHashable, Never>()

    /// The person pressed a key other than Del: they went on to something else.
    let wentOn = PassthroughSubject<Void, Never>()

    /// The pairs on the page now, in the order they came.
    private var bound: [PageKeyBinding] = []

    func put(_ binding: PageKeyBinding) {
        take(binding)
        bound.append(binding)
    }

    func take(_ binding: PageKeyBinding) {
        bound.removeAll { $0 === binding }
    }

    /// Opens a question under its block; another one open closes.
    func ask(_ question: SettingsQuestion) {
        if let asking, asking !== question { asking.close() }
        asking = question
        question.open { [weak self, weak question] in
            guard let self, self.asking === question else { return }
            self.asking = nil
            self.changed()
        }
        toShow.send(question.id)
        changed()
    }

    /// Esc, or another page: the question closes and nothing happens.
    func cancel() {
        guard let open = asking else { return }
        open.close()
        asking = nil
        changed()
    }

    /// The keys line of the settings: Esc closes them, or the answers of the open question.
    func line(close: @escaping @MainActor () -> Void) -> [KeyAction] {
        let pairs = SettingsKeys.line(asking: asking?.verb, canCancel: stop != nil)
        guard let asking else { return [KeyAction(pairs[0], stop ?? close)] }
        return [
            KeyAction(pairs[0], { asking.hold.press() }, release: { asking.hold.release() }),
            KeyAction(pairs[1], { [weak self] in self?.cancel() }),
        ]
    }

    /// A key went down anywhere in the window. True when the page took it. Letters and Del belong to a
    /// field somebody types in; the pairs of a form answer there too.
    func keyDown(_ event: NSEvent, typing: Bool) -> Bool {
        let name = KeyNames.of(event)
        if !event.isARepeat, name != InputMap.key(.delete) { wentOn.send() }
        if let asking {
            if name == InputMap.key(.hold) {
                if !event.isARepeat { asking.hold.press() }
                return true
            }
            if name == InputMap.key(.back) {
                cancel()
                return true
            }
            return false
        }

        // Several blocks may give the same key: the pair that came last answers. A closed pair takes
        // no key, so another pair of the page may answer to it meanwhile.
        guard !event.isARepeat,
              let found = bound.last(where: { $0.pair.key == name && $0.pair.tone != .closed && (!typing || $0.inField) })
        else { return false }
        found.run()
        return true
    }

    func keyUp(_ event: NSEvent) -> Bool {
        guard let asking, KeyNames.of(event) == InputMap.key(.hold) else { return false }
        asking.hold.release()
        return true
    }
}

/// A pair on the page and what it does now.
@MainActor
final class PageKeyBinding: ObservableObject {
    private(set) var pair = KeyPair("", "")
    private(set) var run: @MainActor () -> Void = {}
    private(set) var inField = false

    func use(_ pair: KeyPair, inField: Bool, _ run: @escaping @MainActor () -> Void) {
        self.pair = pair
        self.inField = inField
        self.run = run
    }
}

/// A pair at the right of a block: a click or its key while it is on the page. A closed one does
/// nothing. inField: the key also works while somebody types, for the pairs of a form.
struct PagePair: View {
    let pair: KeyPair
    var inField = false
    let run: @MainActor () -> Void

    @EnvironmentObject private var keys: PageKeys
    @StateObject private var binding = PageKeyBinding()

    init(_ pair: KeyPair, inField: Bool = false, _ run: @escaping @MainActor () -> Void) {
        self.pair = pair
        self.inField = inField
        self.run = run
    }

    var body: some View {
        let _ = binding.use(pair, inField: inField, run)
        KeyPairButton(action: KeyAction(pair) { if pair.tone != .closed { run() } })
            .onAppear { keys.put(binding) }
            .onDisappear { keys.take(binding) }
    }
}

/// The question before a delete or a reset in the settings (D-558): its step in the words of the keys
/// line, «начать заново», and the hold that answers it.
@MainActor
final class SettingsQuestion: ObservableObject, Identifiable {
    let verb: String
    let hold = HoldModel()

    /// After the step the strip stays and says what happens, as removing Aiko does.
    let staysAfter: Bool

    @Published private(set) var isOpen = false

    /// The question waits for its answer; a strip that stays after it waits no more.
    @Published private(set) var waits = false

    /// The step itself; the strip on the page says it.
    var confirmed: () -> Void = {}

    private var answered: () -> Void = {}

    init(_ verb: String, staysAfter: Bool = false) {
        self.verb = verb
        self.staysAfter = staysAfter
        hold.confirmed = { [weak self] in self?.onConfirmed() }
    }

    func open(answered: @escaping () -> Void) {
        self.answered = answered
        isOpen = true
        waits = true
    }

    func close() {
        hold.release()
        isOpen = false
        waits = false
    }

    private func onConfirmed() {
        answered()
        waits = false
        if !staysAfter { isOpen = false }
        confirmed()
    }
}

/// The question under its block while it is open: a red strip with the words of what goes and what
/// stays, and the tick boxes of the question under them.
struct QuestionStrip<Extra: View>: View {
    @ObservedObject var question: SettingsQuestion
    let words: String
    var names: [String] = []
    let confirmed: () -> Void
    @ViewBuilder var extra: () -> Extra

    var body: some View {
        let _ = question.confirmed = confirmed
        if question.isOpen {
            HoldStrip(hold: question.hold, words: words, names: names, caption: SettingsKeys.caption(question.verb), asks: question.waits, extra: extra)
                .padding(.top, 10)
                .padding(.bottom, 6)
                .id(question.id)
        }
    }
}

extension QuestionStrip where Extra == EmptyView {
    init(question: SettingsQuestion, words: String, names: [String] = [], confirmed: @escaping () -> Void) {
        self.init(question: question, words: words, names: names, confirmed: confirmed) { EmptyView() }
    }
}

/// A line of a page: the words on the left, the pairs on the right, at the top of the words. The
/// words keep a width that reads; where the page has less, the pairs stand under them. The twin of
/// PairLine.cs.
struct PageLine<Left: View, Pairs: View>: View {
    @ViewBuilder let left: () -> Left
    @ViewBuilder let pairs: () -> Pairs

    var body: some View {
        PairLine {
            ZStack(alignment: .topLeading) { left() }
            PagePairs(pairs: pairs)
        }
    }
}

/// The words and the pairs of a line, in this order.
private struct PairLine: Layout {
    /// The least width the words take beside the pairs.
    private static let wordsWidth: CGFloat = 240

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let place = place(subviews, proposal.width ?? .infinity)
        let height = place.under ? place.words.height + place.pairs.height : max(place.words.height, place.pairs.height)
        return CGSize(width: proposal.width ?? place.words.width + place.taken, height: height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        guard subviews.count == 2 else { return }
        let place = place(subviews, bounds.width)
        subviews[0].place(at: bounds.origin, proposal: ProposedViewSize(width: place.room, height: nil))
        subviews[1].place(
            at: place.under ? CGPoint(x: bounds.minX, y: bounds.minY + place.words.height) : CGPoint(x: bounds.maxX - place.pairs.width, y: bounds.minY),
            proposal: ProposedViewSize(width: place.pairs.width, height: nil))
    }

    private func place(_ subviews: Subviews, _ width: CGFloat) -> (words: CGSize, pairs: CGSize, taken: CGFloat, room: CGFloat, under: Bool) {
        guard subviews.count == 2 else { return (.zero, .zero, 0, width, false) }
        let oneLine = subviews[1].sizeThatFits(.unspecified)
        let taken = oneLine.width > 0 ? oneLine.width + Theme.pageGutter : 0
        let needed = min(Self.wordsWidth, subviews[0].sizeThatFits(.unspecified).width)
        let under = taken > 0 && width - taken < needed
        let room = max(0, under ? width : width - taken)
        let pairs = under ? subviews[1].sizeThatFits(ProposedViewSize(width: width, height: nil)) : oneLine
        return (subviews[0].sizeThatFits(ProposedViewSize(width: room, height: nil)), pairs, taken, room, under)
    }
}

/// Pairs side by side, 20 apart. A pair with no room on the line goes under it.
struct PagePairs<Pairs: View>: View {
    @ViewBuilder let pairs: () -> Pairs

    var body: some View {
        Flow(gap: 20, lineGap: 0) { pairs() }
    }
}

/// Folders in the words of a page.
enum PageText {
    /// A folder the way people read it: ~/.claude-work rather than the whole path.
    static func shortPath(_ folder: String) -> String {
        folder.hasPrefix(Store.home) ? "~" + folder.dropFirst(Store.home.count) : folder
    }

    /// A folder inside a sentence: short, and kept on one line, because a line that breaks at a hyphen
    /// or a slash reads as two words. A word joiner around each of them does it.
    static func pathInText(_ folder: String) -> String {
        shortPath(folder).map { $0 == "-" || $0 == "/" ? "\u{2060}\($0)\u{2060}" : String($0) }.joined()
    }
}
