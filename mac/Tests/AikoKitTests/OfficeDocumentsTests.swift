import Foundation
import Testing

@testable import AikoKit

/// What the windows of a card and a release decide: the prose of a description, the order of the
/// cards of a release, the folder of a session, the month a release moved from and the dates in
/// words.
struct OfficeDocumentsTests {
    static let now = OfficeMoment(2026, 11, 24, 19, 22, offsetMinutes: 60)

    // ---- The description ----

    @Test
    func theProseLeavesOutTheChecklistLines() {
        let description = "Why it matters.\nSecond line.\n\n- [x] One\n- [ ] Two\n* [X] Three"

        #expect(OfficeDocuments.prose(description) == "Why it matters.\nSecond line.")
        #expect(OfficeDocuments.prose("- [ ] Only an item") == "")
        #expect(OfficeDocuments.prose("") == "")
    }

    @Test
    func newProseKeepsTheChecklistAfterIt() {
        let description = "Old words.\r\n\r\n- [x] One\r\n- [ ] Two"

        #expect(OfficeDocuments.withChecklist(" New words. ", description) == "New words.\n\n- [x] One\n- [ ] Two")
        #expect(OfficeDocuments.withChecklist("", description) == "- [x] One\n- [ ] Two")
        #expect(OfficeDocuments.withChecklist("Just words.", "Old.") == "Just words.")
    }

    /// The prose saved back with its checklist gives the same checklist: an edit of the words never
    /// ticks, adds or loses an item.
    @Test
    func anEditOfTheProseKeepsTheChecklist() {
        let description = "Why.\n- [x] One\n- [ ] Two"
        let edited = OfficeDocuments.withChecklist("Why now.", description)

        #expect(Checklist.items(edited) == Checklist.items(description))
        #expect(OfficeDocuments.prose(edited) == "Why now.")
    }

    // ---- The release ----

    @Test
    func theCardsOfAReleaseGoToDoThenBacklogThenDone() {
        var office = OfficeTests.sample()
        office = OfficeCards.add(office, "AIKO", "Third", OfficeTests.now, .owner, status: .todo, release: 1).office
        office = OfficeCards.add(office, "AIKO", "Fourth", OfficeTests.now, .owner, release: 1).office
        office = OfficeCards.add(office, "AIKO", "Fifth", OfficeTests.now, .owner, status: .done, release: 1).office
        office = OfficeCards.add(office, "AIKO", "Out of it", OfficeTests.now, .owner, status: .todo).office

        #expect(OfficeDocuments.releaseCards(office, 1).map(\.title) == ["Third", "First", "Fourth", "Fifth"])
        #expect(OfficeDocuments.releaseCards(office, 9).isEmpty)
    }

    @Test
    func aSessionStartsInTheFirstFolderOfTheDeckOrInTheOffice() {
        var office = OfficeTests.sample()

        #expect(OfficeDocuments.sessionFolder(office, deck: "AIKO", officeFolder: "/office") == "/office")
        #expect(OfficeDocuments.sessionFolder(office, deck: nil, officeFolder: "/office") == "/office")

        office.decks[0].folders = ["/work/aiko", "/work/site"]
        #expect(OfficeDocuments.sessionFolder(office, deck: "AIKO", officeFolder: "/office") == "/work/aiko")
        #expect(OfficeDocuments.sessionFolder(office, deck: "aiko", officeFolder: "/office") == "/work/aiko")
    }

    @Test
    func aReleaseIsMovedFromAMonthThatIsOverOrFromItsLastMove() {
        let today = DateOnly(2026, 11, 24)
        var release = OfficeRelease(number: 1, deck: "AIKO", name: "Cards & Decks")
        #expect(OfficeDocuments.movedFrom(release, today) == nil)

        release.month = "2026-12"
        release.moves = [ReleaseMove(from: "2026-10", to: "2026-11", on: DateOnly(2026, 10, 31)),
                         ReleaseMove(from: "2026-11", to: "2026-12", on: DateOnly(2026, 11, 20))]
        #expect(OfficeDocuments.movedFrom(release, today) == "2026-11")

        release.month = "2026-10"
        #expect(OfficeDocuments.movedFrom(release, today) == "2026-10")
    }

    // ---- The dates ----

    @Test
    func monthsHaveTheirNamesInBothLanguages() {
        #expect(OfficeCalendar.monthName("2026-10", genitive: true, russian: true) == "октября")
        #expect(OfficeCalendar.monthName("2026-11", genitive: false, russian: true) == "ноябрь")
        #expect(OfficeCalendar.monthName("2026-11", genitive: true, russian: false) == "November")
        #expect(OfficeCalendar.monthName("later", genitive: false, russian: true) == "later")
        #expect(OfficeCalendar.dayMonth(DateOnly(2026, 11, 3), russian: true) == "3 ноября")
        #expect(OfficeCalendar.dayMonth(DateOnly(2026, 11, 3), russian: false) == "November 3")
    }

    @Test
    func aMomentIsReadOnTheClockOfNow() {
        // 08:05 UTC is 09:05 on the clock of now, an hour east.
        let morning = OfficeMoment(2026, 11, 24, 8, 5)
        let lateYesterday = OfficeMoment(2026, 11, 23, 23, 30, offsetMinutes: 60)

        #expect(OfficeCalendar.time(morning, on: Self.now, russian: true) == "09:05")
        #expect(OfficeCalendar.time(morning, on: Self.now, russian: false) == "9:05 AM")
        #expect(OfficeCalendar.time(Self.now, on: Self.now, russian: false) == "7:22 PM")
        #expect(OfficeCalendar.time(OfficeMoment(2026, 11, 24, 0, 1, offsetMinutes: 60), on: Self.now, russian: false) == "12:01 AM")
        #expect(OfficeCalendar.daysAgo(morning, Self.now) == 0)
        #expect(OfficeCalendar.daysAgo(lateYesterday, Self.now) == 1)
        #expect(OfficeCalendar.day(lateYesterday, on: Self.now) == DateOnly(2026, 11, 23))
    }

    @Test
    func theSharedStringsAreFilledWithWordsReady() {
        #expect(OfficeCalendar.fill("this month · {0:MMMM}", ["November"]) == "this month · November")
        #expect(OfficeCalendar.fill("с {0} на {1}, {2:d MMMM}", ["октября", "ноябрь", "31 октября"])
            == "с октября на ноябрь, 31 октября")
        #expect(OfficeCalendar.fill("{0} costs $1", ["a $2 \\ b"]) == "a $2 \\ b costs $1")
    }
}
