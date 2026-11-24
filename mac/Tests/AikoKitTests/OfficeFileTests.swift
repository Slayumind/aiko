import Foundation
import Testing

@testable import AikoKit

/// office.json and archive.json between the two systems: a file written on Windows reads here and
/// is written back byte for byte, and the same steps write the same file on both. The Windows side
/// is Fixtures/office-windows.json, which OfficeFixtureTests of Aiko.Core.Tests writes with
/// OfficeFile.Write; the steps below are its Steps one for one. Swift only: Windows has nothing to
/// compare against.
struct OfficeFileTests {
    static let now = OfficeMoment(2026, 11, 23, 10, 0, offsetMinutes: 60)

    static let monday = DateOnly(2026, 11, 23)

    /// The Windows side, read by the path of this file: the fixture is not a resource of the tests.
    static func windows() -> JsonObject {
        let path = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
            .appendingPathComponent("Fixtures").appendingPathComponent("office-windows.json")
        return JsonNode.parse(try? String(contentsOf: path, encoding: .utf8))?.objectValue ?? JsonObject()
    }

    @Test
    func aFileWrittenOnWindowsIsWrittenBackByteForByte() {
        let fixture = Self.windows()
        let office = fixture["office"]?.stringValue ?? ""
        let archive = fixture["archive"]?.stringValue ?? ""

        let readOffice = OfficeFile.readOffice(office)
        let readArchive = OfficeFile.readArchive(archive)

        #expect(!office.isEmpty && !readOffice.spoiled && !readArchive.spoiled)
        #expect(OfficeFile.write(readOffice.value) == office)
        #expect(OfficeFile.write(readArchive.value) == archive)
    }

    @Test
    func theSameStepsWriteTheSameFileOnBothSystems() {
        let fixture = Self.windows()
        let (office, archive) = Self.steps()

        #expect(OfficeFile.write(office) == fixture["office"]?.stringValue)
        #expect(OfficeFile.write(archive) == fixture["archive"]?.stringValue)
    }

    @Test
    func aFileWithCarriageReturnsReadsTheSame() {
        let office = Self.windows()["office"]?.stringValue ?? ""

        let read = OfficeFile.readOffice(office.replacingOccurrences(of: "\n", with: "\r\n"))

        #expect(!read.spoiled)
        #expect(OfficeFile.write(read.value) == office)
    }

    /// What System.Text.Json reads and how it writes it back, checked on Windows on 2026-11-24, as
    /// are the numbers below.
    @Test(arguments: [
        ("2026-11-23T10:00:00Z", "2026-11-23T10:00:00+00:00"),
        ("2026-11-23T10:00:00.123456789+01:00", "2026-11-23T10:00:00.1234567+01:00"),
        ("2026-11-23T10:00:00.5-03:30", "2026-11-23T10:00:00.5-03:30"),
        ("2026-11-23T10:00+01:00", "2026-11-23T10:00:00+01:00"),
    ])
    func aMomentIsWrittenAsWindowsWritesIt(_ text: String, _ written: String) {
        #expect(OfficeMoment.parse(text)?.jsonText == written)
    }

    @Test(arguments: ["2026-1-5T10:00:00Z", "2026-11-23 10:00:00Z", "2026-11-31T10:00:00Z", "2026-11-23T24:00:00Z", "2026-11-23T10:00:00+1"])
    func aMomentOfAnotherFormIsRefused(_ text: String) {
        #expect(OfficeMoment.parse(text) == nil)
    }

    @Test(arguments: [
        (0.0, "0"), (1.0, "1"), (2.5, "2.5"), (-1.5, "-1.5"), (0.1, "0.1"), (0.0001, "0.0001"), (1e-5, "1E-05"),
        (-1e-5, "-1E-05"), (1e-7, "1E-07"), (1e16, "10000000000000000"), (1234567890123456.8, "1234567890123456.8"),
        (1e17, "1E+17"), (1.25e17, "1.25E+17"), (5e-324, "5E-324"), (1.7976931348623157e308, "1.7976931348623157E+308"),
    ])
    func aPositionIsWrittenAsWindowsWritesIt(_ value: Double, _ written: String) {
        #expect(OfficeNumber.text(value) == written)
    }

    @Test
    func aValueOfTheWrongKindSpoilsTheFile() {
        let card = ##"{"number":1,"title":"T","created":"2026-11-23T10:00:00Z""##

        #expect(!OfficeFile.readOffice(#"{"cards":[\#(card)}]}"#).spoiled)
        #expect(OfficeFile.readOffice(#"{"cards":[{"title":"T","created":"2026-11-23T10:00:00Z"}]}"#).spoiled)
        #expect(OfficeFile.readOffice(#"{"cards":[{"number":1.0,"title":"T","created":"2026-11-23T10:00:00Z"}]}"#).spoiled)
        #expect(OfficeFile.readOffice(#"{"day":"2026-1-5"}"#).spoiled)
        #expect(OfficeFile.readOffice(#"{"cards":[\#(card),"status":null}]}"#).spoiled)
        #expect(OfficeFile.readOffice(#"{"cards":[\#(card),"status":"todo"}]}"#).value.cards.first?.status == .todo)
        #expect(OfficeFile.readOffice(#"{"cards":[\#(card),"status":1}]}"#).value.cards.first?.status == .todo)
        #expect(OfficeFile.readOffice(#"{"Cards":[\#(card)}]}"#).value.cards.isEmpty)
    }

    /// The steps the Windows side took to write the fixture. Each one is a core change, so the same
    /// rules give the same file.
    static func steps() -> (OfficeData, OfficeArchive) {
        var office = OfficeData()
        office.decks = [
            OfficeDeck(code: "AIKO", name: "Aiko").with {
                $0.icon = "aiko"
                $0.color = "indigo"
                $0.folders = ["C:/Users/me/aiko"]
            },
            OfficeDeck(code: "FA", name: "Семья").with {
                $0.kind = .area
                $0.description = "Дом \"и\" <дети> & всё"
            },
        ]
        office = OfficeCards.add(office, "AIKO", "First «ёлочки»", now, .owner, description: "Why.\n- [x] One\n- [ ] Two").office
        office = OfficeCards.add(office, "AIKO", "Second", now.adding(ticks: 1_234_500), .owner, status: .todo).office
        office = OfficeCards.add(office, nil, "Loose", OfficeMoment(2026, 11, 23, 9, 0), .owner, type: .idea).office
        office = OfficeReleases.add(office, "AIKO", "Cards & Decks", "The Office.", ["Decks work", "Cards work"], .owner).office
        office = OfficeReleases.plan(office, 1, .thisMonth, DateOnly(2026, 10, 5), .owner).office
        office = OfficeReleases.plan(office, 1, .nextMonth, monday, .owner).office
        office = OfficeReleases.tick(office, 1, 1, true, .owner).office
        office = OfficeCards.setRelease(office, 1, 1, .owner).office
        office = OfficeCards.comment(office, 1, "Готово\nдва", "agent", now).office
        office = OfficeCards.block(office, 3, [2]).office
        office = OfficeDay.setFocus(office, 2, .today, actor: .owner).office
        office = OfficeDay.setRepeat(office, 1, .weekly, monday).office
        office = OfficeCards.place(office, 3, .backlog, now, before: 1, actor: .owner).office
        office = OfficeReleases.add(office, "FA", "Calm", "", [], .owner).office
        office = OfficeReleases.ship(office, 2, now, .owner, fromVersion: "0.1.0", toVersion: "0.2.0").office
        office = OfficeSessions.linkToCard(office, "s-1", 2, now).office
        office = OfficeSessions.linkToRelease(office, "s-2", 1, now).office
        office = OfficeDay.skip(office, 1, monday).office
        office = OfficeCards.place(office, 2, .todo, now, before: 1, actor: .owner).office
        office = OfficeCards.add(office, "AIKO", "Third", now, .owner).office
        office = OfficeCards.add(office, "AIKO", "Fourth", now, .owner).office
        office = OfficeCards.place(office, 5, .backlog, now, before: 4, actor: .owner).office
        office = office.with {
            $0.day = monday
            $0.dailyNorm = 7
        }

        let withGone = OfficeCards.add(office, "AIKO", "Gone", now, .owner).office
        let archive = OfficeArchiving.archive(OfficeBook(withGone, .empty), [6], now, .owner).book.archive
        return (office, archive)
    }
}
