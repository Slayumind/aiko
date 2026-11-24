import AikoKit
import AppKit
import SwiftUI

/// What one document window has open besides its fields: the list of a chip, the question before
/// a delete, and the refusal said under the chips until the next change. Esc closes the question
/// first, then the list; only then the window.
@MainActor
final class OfficeDocumentState: ObservableObject {
    @Published var question: OfficeQuestion?
    @Published var said: String?
    let float = OfficeFloat()

    /// True when Esc closed something of the page.
    func escape() -> Bool {
        if question != nil {
            question = nil
            return true
        }
        if float.anchor != nil {
            float.close()
            return true
        }
        return false
    }

    /// One change by the person through the store. A refusal is said under the chips until the
    /// next change; goal says it in the words of an area.
    @discardableResult
    func change(_ store: OfficeStore, goal: Bool = false, _ change: (OfficeData) -> OfficeResult) -> OfficeResult {
        float.close()
        said = nil
        let result = store.change(change)
        said = OfficeLook.refusal(result, goal: goal)
        return result
    }
}

/// The bar of a document window, 38 high with its line, as OfficeCardPage.BarHeight: the deck and
/// what the window shows on the left, the actions on the right. The window is dragged by it.
struct DocumentBar<Actions: View>: View {
    let deck: OfficeDeck?
    let words: String
    @ViewBuilder let actions: () -> Actions

    static var height: CGFloat { 38 }

    var body: some View {
        VStack(spacing: 0) {
            HStack(spacing: 0) {
                HStack(spacing: 8) {
                    OfficeLook.deckIcon(deck, .small)
                    Text(words)
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(Theme.quietText)
                        .lineLimit(1)
                        .truncationMode(.tail)
                }
                .padding(.horizontal, 14)
                .frame(maxWidth: .infinity, alignment: .leading)
                HStack(spacing: 0) {
                    actions()
                }
            }
            .frame(height: Self.height)
            Rule()
        }
    }

    /// The thin line between the actions and the cross.
    static var divider: some View {
        Rule(down: true).padding(.horizontal, 4).padding(.vertical, 9).frame(height: height)
    }
}

/// An action of a bar that cannot be pressed now: its icon faint in QuietText, the tip says why,
/// as done while the checklist is open (D-480) and ship while a criterion is (D-515).
struct OfficeActionOff: View {
    let icon: String
    let tip: String
    var width: CGFloat = 40
    var height: CGFloat = DocumentBar<EmptyView>.height

    var body: some View {
        Glyph(icon, .medium, Theme.quietText)
            .opacity(0.45)
            .frame(width: width, height: height)
            .contentShape(Rectangle())
            .onHover { inside in
                (inside ? NSCursor.operationNotAllowed : NSCursor.arrow).set()
            }
            .tip(tip)
    }
}

/// The chips of a page in rows, 8 apart both ways, as the WrapPanel on Windows. A chip wider than
/// the row is cut to it.
struct ChipFlow: Layout {
    var spacing: CGFloat = 8

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let placed = arrange(proposal.width ?? .infinity, subviews)
        return placed.size
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let placed = arrange(bounds.width, subviews)
        for (index, frame) in placed.frames.enumerated() {
            subviews[index].place(
                at: CGPoint(x: bounds.minX + frame.minX, y: bounds.minY + frame.minY),
                proposal: ProposedViewSize(width: frame.width, height: frame.height))
        }
    }

    private func arrange(_ width: CGFloat, _ subviews: Subviews) -> (frames: [CGRect], size: CGSize) {
        var frames: [CGRect] = []
        var x: CGFloat = 0
        var y: CGFloat = 0
        var rowHeight: CGFloat = 0
        var widest: CGFloat = 0
        for subview in subviews {
            let ideal = subview.sizeThatFits(.unspecified)
            let size = CGSize(width: min(ideal.width, width), height: ideal.height)
            if x > 0 && x + size.width > width {
                x = 0
                y += rowHeight + spacing
                rowHeight = 0
            }
            frames.append(CGRect(origin: CGPoint(x: x, y: y), size: size))
            x += size.width + spacing
            rowHeight = max(rowHeight, size.height)
            widest = max(widest, x - spacing)
        }
        return (frames, CGSize(width: widest, height: y + rowHeight))
    }
}

/// A field of a new release: it looks as BareField and keeps its words in the page until Create.
struct DraftField: View {
    @Binding var text: String
    var size = Theme.textBody
    var tone = Theme.ink
    var weight = Font.Weight.regular
    var placeholder = ""
    var focusedAtStart = false

    @FocusState private var focused: Bool

    var body: some View {
        TextField("", text: $text, prompt: Text(placeholder).foregroundColor(Theme.quietText), axis: .vertical)
            .textFieldStyle(.plain)
            .font(Theme.mono(size, weight: weight))
            .foregroundStyle(tone)
            // 2 in from the text around it, as the words of a text box on Windows.
            .padding(.leading, 2)
            .focused($focused)
            .onSubmit { focused = false }
            .onAppear {
                if focusedAtStart {
                    DispatchQueue.main.async { focused = true }
                }
            }
    }
}

/// Why a change was refused, in caution, under the chips (D-480, D-515).
struct SaidLine: View {
    let words: String

    var body: some View {
        Text(words)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.caution)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
    }
}

/// The field of a new comment in a thin frame, with the send icon on the right. Enter sends;
/// Option+Return starts a new line; Esc empties it.
struct CommentField: View {
    let send: (String) -> Void

    @State private var text = ""

    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            TextField("", text: $text, prompt: Text(Strings.officeCommentField).foregroundColor(Theme.quietText), axis: .vertical)
                .textFieldStyle(.plain)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.ink)
                .onSubmit(sendText)
                .onExitCommand { text = "" }
                .padding(.top, 1)
                .padding(.leading, 2)
            OfficeAction(icon: "add-comment", tip: Strings.officeCommentSend, width: 24, height: 20, action: sendText)
        }
        .padding(EdgeInsets(top: 6, leading: 10, bottom: 6, trailing: 4))
        .hairlineFrame()
    }

    private func sendText() {
        guard !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
        let body = text
        text = ""
        send(body)
    }
}

/// The words of the document windows that the deck screen does not say: statuses and lists in
/// small letters, the repeat, the time of a comment and the months of the roadmap. The dates come
/// in the language of the window from OfficeCalendar.
@MainActor
enum DocumentWords {
    private static var russian: Bool { Strings.language == .russian }

    static func status(_ status: CardStatus) -> String {
        switch status {
        case .backlog: return Strings.officeStatusBacklog
        case .todo: return Strings.officeStatusTodo
        case .done: return Strings.officeStatusDone
        }
    }

    static func focus(_ list: FocusList?) -> String {
        switch list {
        case .today: return Strings.officeFocusToday
        case .tomorrow: return Strings.officeFocusTomorrow
        case .week: return Strings.officeFocusWeek
        case nil: return Strings.officeFocusNone
        }
    }

    static func repeats(_ repeats: CardRepeat) -> String {
        switch repeats {
        case .daily: return Strings.officeRepeatDaily
        case .weekly: return Strings.officeRepeatWeekly
        case .none: return Strings.officeRepeatNone
        }
    }

    /// When a comment was written: "today, 19:22", "yesterday, 19:22" or "23 November, 19:22".
    static func when(_ at: OfficeMoment, _ now: OfficeMoment) -> String {
        let time = OfficeCalendar.time(at, on: now, russian: russian)
        switch OfficeCalendar.daysAgo(at, now) {
        case ...0: return Strings.format(Strings.officeTodayAt, time)
        case 1: return Strings.format(Strings.officeYesterday, time)
        default: return OfficeCalendar.dayMonth(OfficeCalendar.day(at, on: now), russian: russian) + ", " + time
        }
    }

    /// When a repeating card comes again (D-507): a day for a daily one, a week for a weekly one.
    static func repeatAgain(_ card: OfficeCard) -> String? {
        guard card.repeats != .none, let on = card.repeatsOn else { return nil }
        if card.repeats == .daily {
            return OfficeCalendar.fill(Strings.officeRepeatAgainDay, [OfficeCalendar.dayMonth(on, russian: russian)])
        }
        let start = OfficeDay.weekStart(on)
        let end = DateOnly.fromDaysSinceEpoch(start.daysSinceEpoch + 6)
        return OfficeCalendar.fill(Strings.officeRepeatAgainWeek, [
            OfficeCalendar.dayMonth(start, russian: russian), OfficeCalendar.dayMonth(end, russian: russian),
        ])
    }

    /// A column of the roadmap: "this month · November", "next · December", "later".
    static func column(_ column: RoadmapColumn, _ today: DateOnly) -> String {
        switch column {
        case .thisMonth:
            return OfficeCalendar.fill(Strings.officeThisMonth, [OfficeCalendar.monthName(today.month, genitive: false, russian: russian)])
        case .nextMonth:
            let next = today.month % 12 + 1
            return OfficeCalendar.fill(Strings.officeNextMonth, [OfficeCalendar.monthName(next, genitive: false, russian: russian)])
        case .later:
            return Strings.officeLater
        }
    }

    /// "moved from October", or nil for a release that was never moved.
    static func movedFrom(_ release: OfficeRelease, _ today: DateOnly) -> String? {
        OfficeDocuments.movedFrom(release, today).map {
            Strings.format(Strings.officeMovedFrom, OfficeCalendar.monthName($0, genitive: true, russian: russian))
        }
    }

    /// Every move of a release, one a line, for the tip of its mark.
    static func moves(_ release: OfficeRelease) -> String {
        release.moves.map { move in
            let from = OfficeCalendar.monthName(move.from, genitive: true, russian: russian)
            let on = OfficeCalendar.dayMonth(move.on, russian: russian)
            guard let to = move.to else {
                return OfficeCalendar.fill(Strings.officeMoveLater, [from, on])
            }
            return OfficeCalendar.fill(Strings.officeMove, [from, OfficeCalendar.monthName(to, genitive: false, russian: russian), on])
        }
        .joined(separator: "\n")
    }
}

/// "Moved from October" in caution: a promise from a month that is over, or a release the owner
/// moved. The tip holds every move.
struct MovedMark: View {
    let words: String
    let tip: String

    var body: some View {
        HStack(spacing: 5) {
            Glyph("pending", .small, Theme.caution)
            OfficeLook.tiny(words, Theme.caution)
        }
        .padding(.top, 2)
        .tip(tip)
    }
}
