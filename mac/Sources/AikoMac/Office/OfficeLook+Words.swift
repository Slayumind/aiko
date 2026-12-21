import AikoKit
import SwiftUI

/// Every word table of the Office window in one place: the names of columns, types, statuses and
/// lists, the repeat, the count of cards, the time of a comment and the months of the roadmap. The
/// dates come in the language of the window from OfficeCalendar. The word part of OfficeLook.cs.
extension OfficeLook {
    static var russian: Bool { Strings.language == .russian }

    /// The words of the row (D-588), the same on every screen.
    static func when(_ when: Horizon) -> String {
        switch when {
        case .today: return Strings.officeToday
        case .tomorrow: return Strings.officeTomorrow
        case .week: return Strings.officeWeek
        case .later: return Strings.officeLater
        case .done: return Strings.officeDone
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
        counted(count, Strings.officeCardsOne, Strings.officeCardsFew, Strings.officeCardsMany)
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

    /// The place of the row as a word of a line or a choice: lower case.
    static func whenWord(_ when: Horizon) -> String {
        switch when {
        case .today: return Strings.officeWhenToday
        case .tomorrow: return Strings.officeWhenTomorrow
        case .week: return Strings.officeWhenWeek
        case .later: return Strings.officeWhenLater
        case .done: return Strings.officeWhenDone
        }
    }

    /// The names of the columns of a scale (D-588): «Сегодня», «Завтра», «На неделе» or «Этот месяц ·
    /// декабрь», «Следующий · январь», «Позже».
    static func planColumns(_ scale: PlanScale) -> [String] {
        scale == .day ? OfficeDay.near.map { when($0) } : [
            Strings.format(Strings.planMonthThis, month(ahead: 0)), Strings.format(Strings.planMonthNext, month(ahead: 1)),
            Strings.officeRoadmapLater,
        ]
    }

    /// The heads of the columns of the Plan: the month scale names its months over the counts, so
    /// its heads are «Этот месяц», «Следующий», «Позже».
    static func planHeads(_ scale: PlanScale) -> [String] {
        scale == .day ? planColumns(.day) : [Strings.planHeadThisMonth, Strings.planHeadNextMonth, Strings.officeRoadmapLater]
    }

    /// The month a column of the month scale stands for, said over its count; nil for «Позже».
    static func planMonth(_ column: Int) -> String? {
        column < 2 ? month(ahead: column) : nil
    }

    /// A number with the form of its word: one of the three formats, as the language counts.
    static func counted(_ count: Int, _ one: String, _ few: String, _ many: String) -> String {
        let form = russian ? CountForm.of(Int64(count)) : count == 1 ? .one : .many
        return Strings.format(form == .one ? one : form == .few ? few : many, count)
    }

    /// «2 комментария», "2 comments".
    static func comments(_ count: Int) -> String {
        counted(count, Strings.searchCommentsOne, Strings.searchCommentsFew, Strings.searchCommentsMany)
    }

    static func author(_ author: String) -> String {
        switch author {
        case "agent": return Strings.officeCommentAgent
        case "owner": return Strings.officeCommentOwner
        default: return author
        }
    }

    /// «Готово в 16:20» today, «Готово 6 декабря» on another day.
    static func doneWords(_ at: OfficeMoment) -> String {
        OfficeCalendar.daysAgo(at, OfficeStore.now) == 0
            ? Strings.format(Strings.officeDoneAt, time(at)) : Strings.format(Strings.officeDoneOn, day(at))
    }

    // ---- dates in the language of the window ----

    /// The name of a month inside a line: «декабрь», "December".
    static func month(_ date: DateOnly) -> String { DateWords.month(date.month) }

    /// The name of this month or of a month after it.
    static func month(ahead: Int) -> String { DateWords.month((OfficeStore.today.month - 1 + ahead) % 12 + 1) }

    /// The name of a month of the roadmap ("2026-10").
    static func monthName(_ month: String) -> String { DateWords.month(month) ?? month }

    /// «6 декабря», "December 6".
    static func day(_ date: DateOnly) -> String { DateWords.dayMonth(date) }

    static func day(_ at: OfficeMoment) -> String { day(OfficeCalendar.day(at, on: OfficeStore.now)) }

    /// «пн», "Mon", and the label of a day column: «вс 30», "Sun 30".
    static func weekday(_ date: DateOnly) -> String { OfficeCalendar.weekday(date, russian: russian) }

    static func weekdayDay(_ date: DateOnly) -> String { weekday(date) + " \(date.day)" }

    static func time(_ at: OfficeMoment) -> String { OfficeCalendar.time(at, on: OfficeStore.now, russian: russian) }

    /// «4 дек», "Dec 4" at the right of a row: three letters of the month in both languages.
    static func rowDate(_ at: OfficeMoment) -> String {
        let date = OfficeCalendar.day(at, on: OfficeStore.now)
        return Strings.format(Strings.searchRowDate, date.day, DateWords.shortMonth(date.month))
    }

    /// «30 ноя», "Nov 30": the day of a line of the feed of a release.
    static func feedDay(_ date: DateOnly) -> String {
        let month = DateWords.shortMonth(date.month)
        return russian ? "\(date.day) \(month)" : "\(month) \(date.day)"
    }

    static func capital(_ words: String) -> String { words.prefix(1).uppercased() + words.dropFirst() }
}
