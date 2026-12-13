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
