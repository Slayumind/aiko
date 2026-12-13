import Foundation
import Testing

@testable import AikoKit

/// The text of the Office hook at session start (D-547): the table of spec/cases/office-start, which
/// OfficeStartTests on Windows reads the same way, and the cut and trim of the work block.
struct OfficeStartTests {
    static let at = OfficeMoment(2026, 12, 5, 18, 0, offsetMinutes: 60)

    @Test
    func eachStartOfASessionGetsItsText() {
        let cases = SpecCases.json("office-start")
        let office = OfficeFile.readOffice(cases["office"]?.toJsonString()).value
        let environment = cases["environment"]?.stringValue ?? ""
        let rows = cases["cases"]?.arrayValue ?? []

        #expect(!rows.isEmpty)
        for row in rows {
            let name = row["name"]?.stringValue ?? ""
            let start = OfficeBridge.startFrom(environment, row["input"]?.toJsonString(), row["session"]?.stringValue,
                officeFolder: cases["officeFolder"]?.stringValue)

            let text = OfficeBridge.startText(office, start)

            for part in (row["has"]?.arrayValue ?? []).compactMap(\.stringValue) {
                #expect(text.contains(part), "\(name): has \"\(part)\"\n\(text)")
            }
            for part in (row["lacks"]?.arrayValue ?? []).compactMap(\.stringValue) {
                #expect(!text.contains(part), "\(name): lacks \"\(part)\"\n\(text)")
            }
        }
    }

    @Test(arguments: [
        (#"{"source":"compact"}"#, "compact"),
        (#"{"cwd":"C:\\work","source":"resume"}"#, "resume"),
        (#"{"cwd":"C:\\work"}"#, nil),
        (#"{"source":7}"#, nil),
        ("not json", nil),
        ("", nil),
    ] as [(String, String?)])
    func theSourceComesFromTheHookInput(_ input: String, _ source: String?) {
        #expect(OfficeBridge.sourceIn(input) == source)
    }

    @Test
    func aLongLastCommentIsCutToItsLimit() {
        let office = Self.linked(comment: String(repeating: "c", count: 3_000))

        let text = OfficeBridge.startText(office, OfficeStart("home", source: "compact", session: "s-1"))

        #expect(text.contains(String(repeating: "c", count: OfficeWorkNow.commentMax - 1) + "…"))
        #expect(!text.contains(String(repeating: "c", count: OfficeWorkNow.commentMax)))
    }

    /// A cut between the two halves of an emoji leaves half a character, which JSON cannot carry.
    @Test
    func aCutNeverSplitsAnEmoji() {
        let body = String(repeating: "c", count: OfficeWorkNow.commentMax - 2) + "\u{1F600}" + "tail"

        let cut = OfficeWorkNow.cut(body)

        #expect(cut == String(repeating: "c", count: OfficeWorkNow.commentMax - 2) + "…")
    }

    @Test
    func theWorkBlockLeavesOutTheLastCommentFirst() throws {
        let office = Self.linked(comment: "Stopped at the tests")
        let work = try #require(OfficeWorkNow.of(office, "s-1"))
        let whole = try #require(OfficeWorkNow.fit(office, work, Int.max))

        let fitted = try #require(OfficeWorkNow.fit(office, work, whole.unitCount - 1))

        #expect(whole.contains("Last comment"))
        #expect(!fitted.contains("Last comment"))
        #expect(fitted.contains("1. [x] Closed step 1"))
        #expect(fitted.contains("office_show AIKO-1 gives the whole card."))
        #expect(fitted.unitCount < whole.unitCount)
    }

    @Test
    func theWorkBlockThenLeavesOutTheClosedChecklistItems() throws {
        let office = Self.linked(comment: "Stopped at the tests")
        let work = try #require(OfficeWorkNow.of(office, "s-1"))
        let whole = try #require(OfficeWorkNow.fit(office, work, Int.max))
        let noComment = try #require(OfficeWorkNow.fit(office, work, whole.unitCount - 1))

        let fitted = try #require(OfficeWorkNow.fit(office, work, noComment.unitCount - 1))

        #expect(!fitted.contains("Closed step"))
        #expect(fitted.contains("4. [ ] Open step"))
        #expect(fitted.contains("Checklist (3 of 4 done, the done items are left out):"))
        #expect(fitted.contains("  2. Open criterion"))
    }

    @Test
    func theWholeStartTextStaysInTheHookLimit() {
        let closed = (1...200).map { "- [x] Closed step \($0) " + String(repeating: "x", count: 80) }
        let office = Self.linked(
            comment: String(repeating: "c", count: 3_000),
            description: closed.joined(separator: "\n") + "\n- [ ] The open step")

        let text = OfficeBridge.startText(office, OfficeStart("home", source: "compact", session: "s-1"))

        #expect(text.unitCount <= MemoryBridge.hookLimit)
        #expect(text.contains("[ ] The open step"))
        #expect(!text.contains("Closed step"))
        #expect(text.contains("Rules: without asking"))
    }

    @Test
    func aBlockThatCannotShrinkEnoughIsCutAtTheLimit() {
        var office = Self.linked(comment: "c")
        office.releases[0].criteria = (1...100).map {
            ReleaseCriterion(id: $0, text: "Open criterion \($0) " + String(repeating: "o", count: 200))
        }

        let text = OfficeBridge.startText(office, OfficeStart("home", source: "compact", session: "s-1"))

        #expect(text.unitCount <= MemoryBridge.hookLimit)
        #expect(text.contains("Rules: without asking"))
        #expect(text.contains("…"))
    }

    @Test
    func fixedSectionsTakeTheirRoomFirstAndKeepTheirOrder() {
        var room = -1
        let text = OfficeStartText.compose(
            [.fixed("one"), .fitting { given in room = given; return "two" }, .fixed("three")], 20)

        #expect(text == "one\ntwo\nthree")
        #expect(room == 20 - 3 - 5 - 2)
    }

    @Test
    func aFittingSectionWithNothingToSayLeavesNoLine() {
        let text = OfficeStartText.compose([.fixed("one"), .fitting { _ in nil }, .fixed("three")], 100)

        #expect(text == "one\nthree")
    }

    /// An Office with release #1 of three criteria, one ticked, and card 1 of it with three closed
    /// items and one open, linked to the session s-1.
    static func linked(comment: String, description: String? = nil) -> OfficeData {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko")]
        var release = OfficeRelease(number: 1, deck: "AIKO", name: "Release")
        release.goal = "The goal."
        release.criteria = [
            ReleaseCriterion(id: 1, text: "Ticked criterion", done: true),
            ReleaseCriterion(id: 2, text: "Open criterion"),
            ReleaseCriterion(id: 3, text: "Another open criterion"),
        ]
        office.releases = [release]
        var card = OfficeCard(number: 1, deck: "AIKO", title: "Card", created: at)
        card.release = 1
        card.description = description ?? "- [x] Closed step 1\n- [x] Closed step 2\n- [x] Closed step 3\n- [ ] Open step"
        card.comments = [OfficeComment(at: at, author: "agent", body: comment)]
        office.cards = [card]
        office.sessions = [SessionLink(session: "s-1", deck: "AIKO", release: 1, card: 1, since: at)]
        return office
    }
}
