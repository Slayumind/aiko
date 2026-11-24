import Foundation
import Testing

@testable import AikoKit

/// The rules behind Focus, the Roadmap and the archive on the Mac: the days and months in the words
/// of the window, as .NET writes them on Windows, and the arithmetic of dragging a row between
/// columns, which Windows keeps in ColumnDrag.cs.
struct OfficeScreensTests {
    static let tuesday = DateOnly(2026, 11, 24)

    // ---- days and months ----

    @Test
    func aDayOfFocusHasItsWeekdayInLowerCaseInRussian() {
        #expect(OfficeCalendar.weekdayDayMonth(Self.tuesday, russian: true) == "вт, 24 ноября")
        #expect(OfficeCalendar.weekdayDayMonth(Self.tuesday, russian: false) == "Tue, November 24")
        #expect(OfficeCalendar.weekday(DateOnly(2026, 11, 29), russian: true) == "вс")
    }

    @Test
    func aMonthOfTheArchiveIsInTheNominative() {
        #expect(OfficeCalendar.monthYear(Self.tuesday, russian: true) == "ноябрь 2026")
        #expect(OfficeCalendar.monthYear(Self.tuesday, russian: false) == "November 2026")
    }

    @Test
    func theShortDayOfTheArchive() {
        #expect(OfficeCalendar.shortDay(DateOnly(2026, 10, 3), russian: true) == "03.10")
        #expect(OfficeCalendar.shortDay(DateOnly(2026, 12, 24), russian: true) == "24.12")
        #expect(OfficeCalendar.shortDay(DateOnly(2026, 10, 3), russian: false) == "Oct 3")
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
