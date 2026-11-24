import Foundation
import Testing

@testable import AikoKit

/// The rules behind the archive screen, the Office part of the settings and the Office folder in
/// the session list. The twin of OfficeArchiveAndSettingsTests in Aiko.Core.Tests.
struct OfficeArchiveAndSettingsTests {
    static let moscow = 180

    static let now = OfficeMoment(2026, 11, 23, 10, 0, offsetMinutes: moscow)

    static let office = #"C:\Users\me\Aiko\office-aiko"#

    @Test
    func archiveSearchKeepsOnlyTheChosenDeck() {
        let archive = OfficeArchive(cards: [
            Self.card(1, "AIKO", "Make the archive").with { $0.archivedAt = Self.now },
            Self.card(2, "SL", "Make the site").with { $0.archivedAt = Self.now.adding(days: -1) },
            Self.card(3, "AIKO", "Fix the list").with { $0.archivedAt = Self.now.adding(days: -2) },
        ])

        #expect(OfficeArchiving.search(archive, nil, { _ in nil }, deck: "AIKO").map(\.number) == [1, 3])
        #expect(OfficeArchiving.search(archive, nil, { _ in nil }, deck: "aiko").map(\.number) == [1, 3])
        #expect(OfficeArchiving.search(archive, "make", { _ in nil }, deck: "AIKO").map(\.number) == [1])
        #expect(OfficeArchiving.search(archive, nil, { _ in nil }).map(\.number) == [1, 2, 3])
    }

    @Test
    func archiveMonthsFollowTheListAndTheClockOfTheArchiving() {
        let cards = [
            Self.card(1, "AIKO", "A").with { $0.archivedAt = Self.now },
            Self.card(2, "AIKO", "B").with { $0.archivedAt = Self.now.adding(days: -30) },

            // Late on the 31st of October in Moscow is already November in UTC: it stays in October.
            Self.card(3, "AIKO", "C").with { $0.archivedAt = OfficeMoment(2026, 10, 31, 23, 30, offsetMinutes: Self.moscow) },
            Self.card(4, "AIKO", "D").with { $0.archivedAt = OfficeMoment(2025, 12, 1, 9, 0, offsetMinutes: Self.moscow) },
        ]

        let months = OfficeArchiving.months(cards)

        #expect(months.map(\.month) == [DateOnly(2026, 11, 1), DateOnly(2026, 10, 1), DateOnly(2025, 12, 1)])
        #expect(months.map { $0.cards.map(\.number) } == [[1], [2, 3], [4]])
        #expect(OfficeArchiving.months([]).isEmpty)
    }

    @Test
    func dailyNormIsSetAndKeptBetweenOneAndTheMost() {
        #expect(OfficeData.empty.dailyNorm == OfficeData.defaultDailyNorm)
        #expect(OfficeDay.setDailyNorm(.empty, 7).office.dailyNorm == 7)
        #expect(OfficeDay.setDailyNorm(.empty, 0).office.dailyNorm == 1)
        #expect(OfficeDay.setDailyNorm(.empty, 500).office.dailyNorm == OfficeDay.maxDailyNorm)

        let office = OfficeDay.setDailyNorm(.empty, 8).office
        #expect(OfficeFile.readOffice(OfficeFile.write(office)).value.dailyNorm == 8)
    }

    @Test
    func sessionRowsStartWithTheOfficeFolderEvenWithNoSession() {
        let sessions = TerminalSessions.empty.add(id: "s1", environment: "Aiko", folder: #"D:\code"#, name: "code", now: 1)

        let rows = SessionRows.of(sessions, "Aiko", live: { _ in nil }, pinned: Self.office)

        #expect(rows.map(\.folder) == [Self.office, #"D:\code"#])
        #expect(rows[0].rows.isEmpty)
        #expect(SessionRows.of(sessions, "Aiko", live: { _ in nil }).map(\.folder) == [#"D:\code"#])
    }

    @Test
    func aSessionInTheOfficeFolderSpelledOtherwiseIsInItsGroup() {
        let sessions = TerminalSessions.empty
            .add(id: "s1", environment: "Aiko", folder: #"D:\code"#, name: "code", now: 1)
            .add(id: "s2", environment: "Aiko", folder: #"c:\users\me\aiko\office-aiko\"#, name: "office", now: 2)

        let groups = sessions.groups("Aiko", pinned: Self.office)

        #expect(groups.map(\.folder) == [Self.office, #"D:\code"#])
        #expect(groups[0].sessions.map(\.id) == ["s2"])
    }

    @Test
    func ctrlTabWalksTheSessionsInTheOrderOfTheListWithTheOfficeFirst() {
        let sessions = TerminalSessions.empty
            .add(id: "s1", environment: "Aiko", folder: #"D:\code"#, name: "code", now: 1)
            .add(id: "s2", environment: "Aiko", folder: Self.office, name: "office", now: 2)
        let model = TerminalWindowModel(environment: "Aiko", sessionId: nil)

        #expect(model.toNeighbour(1, sessions, pinned: Self.office).sessionId == "s2")
        #expect(model.toNeighbour(1, sessions).sessionId == "s1")
    }

    static func card(_ number: Int, _ deck: String, _ title: String) -> OfficeCard {
        OfficeCard(number: number, deck: deck, title: title, created: now)
    }
}
