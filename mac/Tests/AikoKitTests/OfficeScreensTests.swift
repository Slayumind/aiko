import Foundation
import Testing

@testable import AikoKit

/// The rules behind Focus and the Roadmap on the Mac: the days and months in the words of the
/// window, as .NET writes them on Windows, and the arithmetic of dragging a row between columns,
/// which Windows keeps in ColumnDrag.cs.
struct OfficeScreensTests {
    static let tuesday = DateOnly(2026, 11, 24)

    // ---- days and months ----

    @Test
    func aDayNextToItsNumberTakesTheGenitiveInRussian() {
        #expect(OfficeDates.format(Self.tuesday, "ddd, d MMMM", .russian) == "вт, 24 ноября")
        #expect(OfficeDates.format(Self.tuesday, "ddd, MMMM d", .english) == "Tue, November 24")
    }

    @Test
    func aMonthAloneIsInTheNominative() {
        #expect(OfficeDates.format(Self.tuesday, "MMMM", .russian) == "ноябрь")
        #expect(OfficeDates.format(Self.tuesday, "MMMM yyyy", .russian) == "ноябрь 2026")
        #expect(OfficeDates.format(Self.tuesday, "MMMM", .english) == "November")
    }

    @Test
    func theShortDayOfTheArchive() {
        #expect(OfficeDates.format(DateOnly(2026, 10, 3), "dd.MM", .russian) == "03.10")
        #expect(OfficeDates.format(DateOnly(2026, 10, 3), "MMM d", .english) == "Oct 3")
    }

    @Test
    func aTextOfStringsTakesItsWordsAndDays() {
        let text = "{0} · {1:ddd, d MMMM}"
        #expect(OfficeDates.fill(text, [.text("обещание"), .day(Self.tuesday)], .russian) == "обещание · вт, 24 ноября")
        #expect(OfficeDates.fill("{0} of {1}", [.text("3")], .english) == "3 of {1}")
    }

    @Test
    func aMonthOfTheRoadmapHasBothForms() {
        #expect(OfficeDates.monthName("2026-10", genitive: true, .russian) == "октября")
        #expect(OfficeDates.monthName("2026-10", genitive: false, .russian) == "октябрь")
        #expect(OfficeDates.monthName("2026-10", genitive: true, .english) == "October")
        #expect(OfficeDates.monthName("later", genitive: true, .english) == "later")
    }

    // ---- the drag between columns ----

    /// Today with a group name over two rows, and Tomorrow with two rows; every row is 30 high.
    static let columns: [[ColumnItem]] = [
        [ColumnItem(id: nil, top: 0, height: 20), ColumnItem(id: 1, top: 20, height: 30), ColumnItem(id: 2, top: 50, height: 30)],
        [ColumnItem(id: 3, top: 0, height: 30), ColumnItem(id: 4, top: 30, height: 30)],
    ]

    @Test
    func aRowLandsBeforeTheFirstRowWhoseMiddleIsBelow() {
        let drag = ColumnDrag.of(Self.columns, id: 1)!
        #expect(drag.aim(1, middle: 10) == ColumnAim(column: 1, before: 3, gap: 0))
        #expect(drag.aim(1, middle: 40) == ColumnAim(column: 1, before: 4, gap: 30))
        #expect(drag.aim(1, middle: 200) == ColumnAim(column: 1, before: nil, gap: 60))
    }

    @Test
    func aGroupNameIsNeverAPlace() {
        let drag = ColumnDrag.of(Self.columns, id: 3)!
        #expect(drag.aim(0, middle: 5) == ColumnAim(column: 0, before: 1, gap: 20))
    }

    @Test
    func theRowsOfItsOwnColumnCloseUpBehindIt() {
        let drag = ColumnDrag.of(Self.columns, id: 1)!

        // Out of every column: row 2 stands where row 1 stood.
        #expect(drag.shift(0, 2, aim: nil) == -30)
        #expect(drag.shift(0, 0, aim: nil) == 0)

        // Back in its own place: the gap opens where it was, and nothing moves.
        let home = drag.aim(0, middle: 30)
        #expect(home == ColumnAim(column: 0, before: 2, gap: 20))
        #expect(drag.shift(0, 2, aim: home) == 0)

        // Over the next column at its top: both rows there slide down.
        let next = drag.aim(1, middle: 0)
        #expect(drag.shift(1, 0, aim: next) == 30)
        #expect(drag.shift(1, 1, aim: next) == 30)
    }

    @Test
    func aColumnThatIsNotThereIsNoAim() {
        let drag = ColumnDrag.of(Self.columns, id: 4)!
        #expect(drag.aim(2, middle: 0) == nil)
        #expect(drag.aim(0, middle: 1000) == ColumnAim(column: 0, before: nil, gap: 80))
        #expect(ColumnDrag.of(Self.columns, id: 9) == nil)
    }
}
