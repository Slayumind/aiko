import AikoKit
import SwiftUI

/// Every word table of the Office window in one place: the names of columns, types, statuses and
/// lists, the repeat, the count of cards, the time of a comment and the months of the roadmap. The
/// dates come in the language of the window from OfficeCalendar. The word part of OfficeLook.cs.
extension OfficeLook {
    static var russian: Bool { Strings.language == .russian }

    /// The head of a column starts with a capital letter, whatever the words it is made of
    /// (D-518): "Этот месяц · ноябрь", "Card". Values in chips and section labels stay small.
    static func head(_ words: String) -> String {
        guard let first = words.first else { return words }
        return first.uppercased() + words.dropFirst()
    }

    /// The name of a column of the deck screen.
    static func columnName(_ status: CardStatus) -> String {
        switch status {
        case .backlog: return Strings.officeColumnBacklog
        case .todo: return Strings.officeColumnTodo
        case .done: return Strings.officeColumnDone
        }
    }

    static func typeWord(_ type: CardType) -> String {
        switch type {
        case .debt: return Strings.officeTypeDebt
        case .idea: return Strings.officeTypeIdea
        case .blocker: return Strings.officeTypeBlocker
        case .task: return Strings.officeTypeTask
        }
    }

    /// "48 карточек", "1 card". The Russian forms count by the last digits (21 карточка); English
    /// has "one" only for 1.
    static func cards(_ count: Int) -> String {
        let form = russian ? CountForm.of(Int64(count)) : count == 1 ? .one : .many
        let words = switch form {
        case .one: Strings.officeCardsOne
        case .few: Strings.officeCardsFew
        case .many: Strings.officeCardsMany
        }
        return Strings.format(words, count)
    }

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
