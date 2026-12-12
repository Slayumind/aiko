import Foundation
import Testing

@testable import AikoKit

/// The folder of a session for a card or a release, and the dates of the Office in words. The prose of a description
/// is a shared case (office-checklist).
struct OfficeDocumentsTests {
    static let now = OfficeMoment(2026, 11, 24, 19, 22, offsetMinutes: 60)

    // ---- The release ----

    @Test
    func aSessionStartsInTheFirstFolderOfTheDeckOrInTheOffice() {
        var office = OfficeTests.sample()

        #expect(OfficeDocuments.sessionFolder(office, deck: "AIKO", officeFolder: "/office") == "/office")
        #expect(OfficeDocuments.sessionFolder(office, deck: nil, officeFolder: "/office") == "/office")

        office.decks[0].folders = ["/work/aiko", "/work/site"]
        #expect(OfficeDocuments.sessionFolder(office, deck: "AIKO", officeFolder: "/office") == "/work/aiko")
        #expect(OfficeDocuments.sessionFolder(office, deck: "aiko", officeFolder: "/office") == "/work/aiko")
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
