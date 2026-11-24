import Foundation
import Testing

@testable import AikoKit

/// Every reply of the Office server is the same line on both systems: the agent reads the same
/// words on Windows and on the Mac. Fixtures/office-windows.json holds the lines OfficeServer.Answer
/// gave on Windows for one book passed through every call, the reply of each call holding the
/// Office for the next; OfficeFixtureTests of Aiko.Core.Tests writes it again whenever a reply
/// changes. Swift only: it compares the Mac against those lines.
struct OfficeReplyTests {
    @Test
    func everyReplyIsTheLineWindowsGave() {
        let fixture = OfficeFileTests.windows()
        let replies = fixture["replies"]?.arrayValue ?? []
        #expect(replies.count > 40)

        var book = OfficeBook(OfficeServerTests.sample(), .empty)
        for reply in replies {
            let line = reply["line"]?.stringValue ?? ""
            let answer = OfficeServer.answer(line, Self.input(book))

            #expect(answer.line == reply["reply"]?.stringValue, "\(line)")
            #expect(answer.changed == reply["changed"]?.boolValue, "\(line)")
            book = answer.book
        }

        #expect(OfficeFile.write(book.office) == fixture["officeAfterReplies"]?.stringValue)
        #expect(OfficeFile.write(book.archive) == fixture["archiveAfterReplies"]?.stringValue)
    }

    static func input(_ book: OfficeBook) -> OfficeServerInput {
        OfficeServerInput(
            book, OfficeServerTests.now, "0.9.0", "home",
            session: OfficeServerTests.session, folder: OfficeServerTests.folder, others: { [DayPlanOffice("work", work(), here: false)] })
    }

    /// The other environment: one card in its Today and one free in To do.
    static func work() -> OfficeData {
        var office = OfficeServerTests.otherOffice()
        office = OfficeDay.setFocus(office, 1, .today, actor: .owner).office
        return OfficeCards.add(office, "KL", "Plan the term", OfficeServerTests.now, .owner, description: "- [ ] Do", status: .todo).office
    }
}
