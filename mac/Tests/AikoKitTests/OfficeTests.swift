import Foundation
import Testing

@testable import AikoKit

/// The Office core: the file, cards, focus, repeats, releases, archive, sessions and the folder of
/// the Office. The twin of OfficeTests in Aiko.Core.Tests.
struct OfficeTests {
    static let now = OfficeMoment(2026, 11, 23, 10, 0, offsetMinutes: 60)

    static let monday = DateOnly(2026, 11, 23)

    @Test
    func theFileKeepsEveryFieldAndTheWordsAsTyped() {
        var office = Self.sample()
        office = OfficeCards.comment(office, 1, "Готово, «ёлочки» и \"кавычки\"", "agent", Self.now).office
        office = OfficeDay.setFocus(office, 1, .today, actor: .owner).office

        let json = OfficeFile.write(office)
        let read = OfficeFile.readOffice(json)

        #expect(!read.spoiled)
        #expect(json.contains("«ёлочки»"))
        #expect(json.contains("\"status\": \"Todo\""))
        #expect(OfficeFile.write(read.value) == json)
    }

    /// The whole release in focus for today: its open cards, To do before Backlog, each in its
    /// place in the deck. A done card stays out, and a card already in Today keeps its place.
    @Test
    func aReleaseGoesIntoFocusWithItsOpenCards() {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko")]
        office.releases = [OfficeRelease(number: 1, deck: "AIKO", name: "Cards & Decks")]
        let cards: [(String, CardStatus)] = [("Backlog one", .backlog), ("To do one", .todo), ("Done one", .done), ("In today", .todo)]
        for (title, status) in cards {
            office = OfficeCards.add(office, "AIKO", title, Self.now, .owner, status: status, release: 1).office
        }

        office = OfficeCards.add(office, "AIKO", "Other release", Self.now, .owner, status: .todo).office
        office = OfficeDay.setFocus(office, 4, .today, actor: .owner).office

        let result = OfficeDay.focusRelease(office, 1, .today, actor: .owner)

        #expect(result.count == 2)
        #expect(OfficeDay.list(result.office, .today).map(\.title) == ["In today", "To do one", "Backlog one"])
        #expect(OfficeDay.focusRelease(office, 9, .today, actor: .owner).refusal == .notFound)
    }

    @Test
    func aFileThatIsNotAnOfficeOrFromANewerAikoIsSpoiled() {
        #expect(OfficeFile.readOffice("[1]").spoiled)
        #expect(OfficeFile.readOffice("{\"schema\": 99}").spoiled)
        #expect(!OfficeFile.readOffice("").spoiled)
        #expect(!OfficeFile.readArchive(nil).spoiled)
    }

    @Test
    func cardNumbersAreNeverUsedTwice() {
        let office = Self.sample()
        let deleted = OfficeCards.delete(office, 2, .owner).office
        let added = OfficeCards.add(deleted, "AIKO", "Next", Self.now, .agent)

        #expect(added.number == 3)
    }

    @Test
    func aDeckCodeIsTwoToSixLettersOrDigitsWithALetterFirst() {
        let office = Self.sample()

        #expect(OfficeCards.addDeck(office, OfficeDeck(code: "1A", name: "X"), .owner).refusal == .badCode)
        #expect(OfficeCards.addDeck(office, OfficeDeck(code: "aiko", name: "X"), .owner).refusal == .codeTaken)
        #expect(OfficeCards.addDeck(office, OfficeDeck(code: "kl", name: "Kodiaks"), .owner).office.decks.last?.code == "KL")
    }

    @Test
    func doneIsRefusedWhileTheChecklistHasOpenItems() {
        let office = Self.sample()

        let refused = OfficeCards.done(office, 1, Self.now)
        #expect(refused.refusal == .openChecklist)
        #expect(refused.count == 1)

        let ticked = OfficeCards.setChecklistItem(office, 1, 1, true).office
        let done = OfficeCards.done(ticked, 1, Self.now)
        #expect(done.done)
        #expect(done.office.findCard(1)?.doneAt == Self.now)
    }

    @Test
    func theAgentChangesNoReleaseWithoutTheOwnersWord() {
        let office = Self.sample()

        #expect(OfficeCards.setRelease(office, 2, 1, .agent).refusal == .ownerOnly)
        #expect(OfficeReleases.edit(office, 1, .agent, name: "New").refusal == .ownerOnly)
        #expect(OfficeCards.add(office, "AIKO", "X", Self.now, .agent, release: 1).refusal == .ownerOnly)
        #expect(OfficeCards.setRelease(office, 2, 1, .agentOnRequest).done)
        #expect(OfficeReleases.tick(office, 1, 1, true, .agent).done)
        #expect(OfficeReleases.tick(office, 1, 1, false, .agent).refusal == .ownerOnly)
        #expect(OfficeReleases.ship(office, 1, Self.now, .agentOnRequest).refusal == .ownerOnly)
    }

    @Test
    func blockersMakeNoLoops() {
        let office = OfficeCards.block(Self.sample(), 2, [1]).office

        #expect(office.findCard(2)?.type == .blocker)
        #expect(OfficeCards.block(office, 1, [2]).refusal == .blockLoop)
        #expect(OfficeCards.block(office, 1, [1]).refusal == .blockLoop)
        #expect(OfficeCards.blockersOf(office, 1).map(\.number) == [2])
    }

    @Test
    func aCardLandsAboveTheCardItIsDroppedOn() {
        let office = OfficeCards.add(Self.sample(), "AIKO", "Third", Self.now, .owner).office

        let moved = OfficeCards.place(office, 3, .backlog, Self.now, before: 2, actor: .owner).office

        #expect(OfficeCards.column(moved, "AIKO", .backlog).map(\.number) == [1, 3, 2])
    }

    @Test
    func aCardTakenIntoFocusMovesToToDo() {
        let office = OfficeDay.setFocus(Self.sample(), 2, .week, actor: .owner).office

        #expect(office.findCard(2)?.status == .todo)
        #expect(office.findCard(2)?.focus?.list == .week)
        #expect(OfficeDay.setFocus(Self.done(office, 2), 2, .today, actor: .owner).refusal == .doneCard)
    }

    @Test
    func aNewDayKeepsThePromiseAndBringsTomorrowIn() {
        var office = Self.sample().with { $0.day = Self.monday }
        office = OfficeCards.add(office, "AIKO", "Third", Self.now, .owner).office
        office = OfficeDay.setFocus(office, 1, .today, actor: .owner).office
        office = OfficeDay.setFocus(office, 2, .today, actor: .owner).office
        office = OfficeDay.setFocus(office, 3, .tomorrow, actor: .owner).office
        office = Self.done(office, 2)

        let tuesday = OfficeDay.roll(office, Self.monday.addingDays(1))

        #expect(OfficeDay.list(tuesday, .today).map(\.number) == [1, 3])
        #expect(tuesday.findCard(2)?.focus == nil)
        #expect(tuesday.day == Self.monday.addingDays(1))
    }

    @Test
    func closingTheDaySendsWhatIsNotDoneToTomorrow() {
        let office = OfficeDay.setFocus(Self.sample().with { $0.day = Self.monday }, 1, .today, actor: .owner).office

        let closed = OfficeDay.closeDay(office)

        #expect(closed.findCard(1)?.focus?.list == .tomorrow)
        #expect(OfficeDay.roll(closed, Self.monday.addingDays(1)).findCard(1)?.focus?.list == .today)
    }

    @Test
    func laterThisWeekIsClearedOnANewWeek() {
        let office = OfficeDay.setFocus(Self.sample().with { $0.day = Self.monday }, 1, .week, actor: .owner).office

        #expect(OfficeDay.roll(office, Self.monday.addingDays(6)).findCard(1)?.focus != nil)
        #expect(OfficeDay.roll(office, Self.monday.addingDays(7)).findCard(1)?.focus == nil)
        #expect(OfficeDay.roll(office, Self.monday.addingDays(7)).findCard(1)?.status == .todo)
    }

    @Test
    func aDailyCardComesBackIntoTodayAfterItIsDone() {
        var office = OfficeDay.setRepeat(Self.sample().with { $0.day = Self.monday }, 2, .daily, Self.monday).office
        #expect(office.findCard(2)?.focus?.list == .today)

        office = Self.done(office, 2)
        #expect(office.findCard(2)?.focus?.list == .today)

        let tuesday = OfficeDay.roll(office, Self.monday.addingDays(1))
        let card = tuesday.findCard(2)
        #expect(card?.status == .todo)
        #expect(card?.focus?.list == .today)
        #expect(card?.doneAt == nil)
    }

    @Test
    func aDailyCardNotDoneIsNotCopiedAndStaysInToday() {
        let office = OfficeDay.setRepeat(Self.sample().with { $0.day = Self.monday }, 2, .daily, Self.monday).office

        let tuesday = OfficeDay.roll(office, Self.monday.addingDays(1))

        #expect(tuesday.cards.filter { $0.title == "Second" }.count == 1)
        #expect(tuesday.findCard(2)?.focus?.list == .today)
    }

    @Test
    func aWeeklyCardComesFirstInLaterThisWeekOnMonday() {
        var office = OfficeDay.setFocus(Self.sample().with { $0.day = Self.monday }, 1, .week, actor: .owner).office
        office = OfficeDay.setRepeat(office, 2, .weekly, Self.monday).office
        office = OfficeDay.skip(office, 2, Self.monday).office
        #expect(office.findCard(2)?.status == .backlog)
        #expect(office.findCard(2)?.repeatsOn == Self.monday.addingDays(7))

        let next = OfficeDay.roll(office, Self.monday.addingDays(7))

        #expect(OfficeDay.list(next, .week).first?.number == 2)
    }

    @Test
    func onlyTheOwnerMarksACardAsMust() {
        let office = OfficeDay.setFocus(Self.sample(), 1, .week, actor: .owner).office

        #expect(OfficeDay.setMust(office, 1, true, .agentOnRequest).refusal == .ownerOnly)
        let must = OfficeDay.setMust(office, 1, true, .owner).office.findCard(1)?.focus
        #expect(must?.must == true)
        #expect(must?.list == .today)
    }

    @Test
    func movingAPromiseThatWasNotKeptIsWrittenDown() {
        var office = Self.sample()
        office = OfficeReleases.plan(office, 1, .thisMonth, DateOnly(2026, 10, 5), .owner).office
        #expect(office.findRelease(1)?.month == "2026-10")

        let moved = OfficeReleases.plan(office, 1, .nextMonth, Self.monday, .owner).office.findRelease(1)

        #expect(moved?.month == "2026-12")
        #expect(moved?.moves == [ReleaseMove(from: "2026-10", to: "2026-12", on: Self.monday)])
        #expect(OfficeReleases.plan(office, 1, .later, Self.monday, .agent).refusal == .ownerOnly)
    }

    @Test
    func archiveTakesCardsOutAndRestoreBringsThemBack() {
        let book = OfficeBook(OfficeCards.block(Self.sample(), 2, [1]).office, .empty)

        #expect(OfficeArchiving.archive(book, [1], Self.now, .agent).refusal == .ownerOnly)
        let archived = OfficeArchiving.archive(book, [1], Self.now, .owner).book
        #expect(archived.office.findCard(1) == nil)
        #expect(archived.office.findCard(2)?.blocks.isEmpty == true)
        #expect(archived.archive.cards.map(\.archivedAt) == [Self.now])

        let back = OfficeArchiving.restore(archived, 1).book
        #expect(back.office.findCard(1)?.status == .todo)
        #expect(back.office.findCard(1)?.archivedAt == nil)
        #expect(back.archive.cards.isEmpty)

        #expect(OfficeArchiving.delete(archived, 1, .owner).book.archive.cards.isEmpty)
    }

    @Test
    func archiveSearchFindsByCardOrReleaseNewestFirst() {
        let archive = OfficeArchive(cards: [
            Self.card(1, "Old one").with {
                $0.archivedAt = Self.now.adding(days: -40)
                $0.release = 1
            },
            Self.card(2, "New one").with { $0.archivedAt = Self.now },
            Self.card(3, "Other").with { $0.archivedAt = Self.now.adding(days: -1) },
        ])

        #expect(OfficeArchiving.search(archive, nil, { _ in nil }).map(\.number) == [2, 3, 1])
        #expect(OfficeArchiving.search(archive, "ONE", { _ in nil }).map(\.number) == [2, 1])
        #expect(OfficeArchiving.search(archive, "cards &", { $0 == 1 ? "Cards & Decks" : nil }).map(\.number) == [1])
    }

    @Test
    func criteriaAreClosedOnlyWhenThereAreSomeAndAllAreTicked() {
        #expect(!OfficeReleases.criteriaClosed(0, 0))
        #expect(!OfficeReleases.criteriaClosed(1, 2))
        #expect(OfficeReleases.criteriaClosed(2, 2))
    }

    @Test
    func aSecondSessionDoesNotTakeTheCardAnotherOneWorksOn() {
        var office = OfficeCards.setRelease(Self.sample(), 2, 1, .owner).office
        office = OfficeSessions.linkToCard(office, "s1", 1, Self.now).office

        #expect(OfficeSessions.linkToCard(office, "s2", 1, Self.now).refusal == .takenBySession)
        office = OfficeSessions.linkToRelease(office, "s2", 1, Self.now).office
        #expect(OfficeSessions.nextCard(office, 1, "s2")?.number == 2)
        #expect(OfficeSessions.nextCard(office, 1, "s1")?.number == 1)
        #expect(OfficeReleases.progress(office, 1) == (0, 2))

        #expect(OfficeSessions.of(OfficeSessions.keepOnly(office, ["s2"]), "s1") == nil)
    }

    /// The terminal says the release with its criteria ticked, or the title of a card without a
    /// release, and nothing for a session without a link (D-497, D-498, D-530).
    @Test
    func theTerminalLineNamesTheReleaseOrTheLoneCard() {
        var office = OfficeSessions.linkToRelease(Self.sample(), "s1", 1, Self.now).office
        office = OfficeSessions.linkToCard(office, "s2", 2, Self.now).office

        #expect(OfficeSessions.line(office, "s1") == SessionLine("AIKO", 1, nil, "Aiko: Cards & Decks", 0, 1))
        office = OfficeReleases.addCriterion(office, 1, "Releases work", .owner).office
        office = OfficeReleases.tick(office, 1, 1, true, .owner).office
        #expect(OfficeSessions.line(office, "s1") == SessionLine("AIKO", 1, nil, "Aiko: Cards & Decks", 1, 2))
        office = OfficeReleases.removeCriterion(office, 1, 1, .owner).office
        office = OfficeReleases.removeCriterion(office, 1, 2, .owner).office
        #expect(OfficeSessions.line(office, "s1") == SessionLine("AIKO", 1, nil, "Aiko: Cards & Decks", 0, 0))
        #expect(OfficeSessions.line(office, "s2") == SessionLine("AIKO", nil, 2, "Second", 0, 0))
        #expect(OfficeSessions.line(office, "s3") == nil)
        #expect(OfficeSessions.line(OfficeReleases.delete(office, 1, .owner).office, "s1") == nil)
    }

    @Test
    func everyEnvironmentGetsItsOfficeFolderFirstAndKeepsItBound() {
        let settings = EnvironmentSettings([
            AikoEnvironment("Aiko", [#"C:\Users\me\.claude"#], projectFolders: [#"D:\code"#]),
            AikoEnvironment("Work", [#"C:\Users\me\.claude-work"#], officeFolder: #"E:\office"#),
        ])

        let (ensured, changed) = OfficeFolders.ensure(settings, .windows, #"C:\Users\me"#)

        #expect(changed)
        #expect(ensured.environments[0].projectFolders == [#"C:\Users\me\Aiko\office-aiko"#, #"D:\code"#])
        #expect(ensured.environments[1].projectFolders == [#"E:\office"#])
        #expect(!OfficeFolders.ensure(ensured, .windows, #"C:\Users\me"#).changed)

        #expect(EnvironmentEdits.unbind(ensured, #"E:\office\"#) == ensured)
        #expect(EnvironmentEdits.bind(ensured, #"E:\office"#, "Aiko") == ensured)
        #expect(EnvironmentSettings.fromJson(ensured.toJson()).environments[1].officeFolder == #"E:\office"#)
        #expect(
            ProjectBinding.environmentFor(
                .windows, workingDirectory: #"E:\office"#, settings: ensured, userProfile: #"C:\Users\me"#)?.name == "Work")
    }

    @Test
    func theOfficeFolderIsTheFirstGroupOfSessionsEvenWhenEmpty() {
        let sessions = TerminalSessions.empty.add(id: "s1", environment: "Aiko", folder: #"D:\code"#, name: "code", now: 1)

        let groups = sessions.groups("Aiko", pinned: #"C:\Users\me\Aiko\office-aiko"#)

        #expect(groups.map(\.folder) == [#"C:\Users\me\Aiko\office-aiko"#, #"D:\code"#])
        #expect(groups[0].sessions.isEmpty)
        #expect(sessions.groups("Aiko").map(\.folder) == [#"D:\code"#])
    }

    @Test
    func aFileWithoutEmptyListsReadsWithEmptyLists() {
        let json = #"{"schema": 1, "decks": [{"code": "AIKO", "name": "Aiko"}], "releases": [{"number": 1, "deck": "AIKO", "name": "R", "month": "2026-10"}], "cards": [{"number": 1, "title": "T", "created": "2026-11-23T10:00:00+01:00"}]}"#

        let office = OfficeFile.readOffice(json).value

        #expect(office.releases[0].moves.isEmpty)
        #expect(office.cards[0].blocks.isEmpty)
        #expect(office.decks[0].folders.isEmpty)
        #expect(OfficeReleases.plan(office, 1, .later, Self.monday, .owner).done)
    }

    @Test
    func theDayLoadCountsThisEnvironmentAndBothAgainstTheirNorms() {
        var here = Self.sample().with { $0.dailyNorm = 1 }
        here = OfficeDay.setFocus(here, 1, .today, actor: .owner).office
        here = OfficeDay.setFocus(here, 2, .today, actor: .owner).office
        here = Self.done(here, 2)
        var other = Self.sample().with { $0.dailyNorm = 5 }
        other = OfficeDay.setFocus(other, 1, .today, actor: .owner).office
        other = OfficeDay.setFocus(other, 2, .tomorrow, actor: .owner).office

        let alone = OfficeDay.load(here, [])
        let both = OfficeDay.load(here, [other])

        #expect(alone == DayLoad(2, 1, 1, 2, 1, false))
        #expect(alone.over)
        #expect(both.bothTaken == 3 && both.bothNorm == 6 && both.hasOthers)
        #expect(!both.bothOver)
    }

    static func sample() -> OfficeData {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko").with {
            $0.icon = "aiko"
            $0.color = "indigo"
        }]
        office = OfficeCards.add(office, "AIKO", "First", now, .owner, description: "Why.\n- [x] One\n- [ ] Two").office
        office = OfficeCards.add(office, "AIKO", "Second", now, .owner).office
        office = OfficeReleases.add(office, "AIKO", "Aiko: Cards & Decks", "The Office in Aiko.", ["Decks work"], .owner).office
        return OfficeCards.setRelease(office, 1, 1, .owner).office
    }

    static func done(_ office: OfficeData, _ number: Int) -> OfficeData {
        let result = OfficeCards.done(office, number, now)
        #expect(result.done)
        return result.office
    }

    static func card(_ number: Int, _ title: String) -> OfficeCard {
        OfficeCard(number: number, deck: "AIKO", title: title, created: now)
    }
}
