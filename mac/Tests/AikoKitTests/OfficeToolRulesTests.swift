import Foundation
import Testing

@testable import AikoKit

/// The small rules behind the Office tools: the form of texts (D-473), the deck of a folder, the day
/// plan (D-491, D-492) and the core functions the tools needed. The twin of OfficeToolRulesTests.
struct OfficeToolRulesTests {
    static let now = OfficeMoment(2026, 11, 23, 10, 0, offsetMinutes: 60)

    static let monday = DateOnly(2026, 11, 23)

    // ---- the form of texts and references: the tables are in spec/cases/office-text ----

    @Test
    func theWarningsOfACardFollowItsType() {
        #expect(OfficeText.description("A thought.", .idea).isEmpty)
        #expect(OfficeText.description("A thought.", .task) == [.noChecklist])
        #expect(OfficeText.comment(String(repeating: "a", count: OfficeText.maxCommentLength + 1)) == [.longComment])
    }

    // ---- folders ----

    @Test
    func aFolderInsideADeckFolderFindsTheDeepestDeck() {
        var office = OfficeData()
        office.decks = [
            OfficeDeck(code: "AIKO", name: "Aiko").with { $0.folders = [#"C:\Projects\aiko\"#] },
            OfficeDeck(code: "SITE", name: "Site").with { $0.folders = [#"C:\Projects\aiko\site"#] },
        ]

        #expect(OfficeRefs.deckOfFolder(office, #"c:\projects\AIKO"#)?.code == "AIKO")
        #expect(OfficeRefs.deckOfFolder(office, #"C:\Projects\aiko\docs"#)?.code == "AIKO")
        #expect(OfficeRefs.deckOfFolder(office, #"C:\Projects\aiko\site\src"#)?.code == "SITE")
        #expect(OfficeRefs.deckOfFolder(office, #"C:\Projects\aikoish"#) == nil)
        #expect(OfficeRefs.deckOfFolder(office, nil) == nil)
    }

    // ---- the day plan ----

    @Test
    func theDayPlanFitsTheSumOfBothNormsMinusWhatIsTaken() {
        var home = Self.office("AIKO", 4).with { $0.dailyNorm = 2 }
        home = OfficeDay.setFocus(home, 1, .today, actor: .owner).office
        let work = Self.office("KL", 3).with { $0.dailyNorm = 2 }

        let plan = OfficeDayPlan.propose([DayPlanOffice("home", home, here: true), DayPlanOffice("work", work, here: false)], Self.monday)

        #expect(plan.norm == 4)
        #expect(plan.taken == 1)
        #expect(plan.picks.count == 3)
    }

    @Test
    func theDayPlanTakesLaterThisWeekFirstThenReleasesOfThisMonthThenToDo() {
        var office = Self.office("AIKO", 4).with { $0.dailyNorm = 9 }
        office = OfficeReleases.add(office, "AIKO", "R", "", [], .owner).office
        office = OfficeReleases.plan(office, 1, .thisMonth, Self.monday, .owner).office
        office = OfficeCards.setRelease(office, 3, 1, .owner).office
        office = OfficeDay.setFocus(office, 4, .week, actor: .owner).office
        office = OfficeDay.setFocus(office, 2, .tomorrow, actor: .owner).office

        let plan = OfficeDayPlan.propose([DayPlanOffice("home", office, here: true)], Self.monday)

        #expect(plan.picks.map(\.card.number) == [4, 3, 1])
        #expect(plan.picks.map(\.reason) == [.laterThisWeek, .releaseThisMonth, .toDo])
    }

    @Test
    func theDayPlanLeavesOutBlockedDoneAndBacklogCardsAndAFullDay() {
        var office = Self.office("AIKO", 3)
        office = OfficeCards.add(office, "AIKO", "Waiting", Self.now, .owner).office
        office = OfficeCards.block(office, 4, [1]).office
        office = OfficeCards.done(office, 2, Self.now).office
        office = OfficeCards.place(office, 3, .backlog, Self.now, actor: .owner).office

        #expect(OfficeDayPlan.propose([DayPlanOffice("home", office, here: true)], Self.monday).picks.isEmpty)

        var full = Self.office("AIKO", 2).with { $0.dailyNorm = 1 }
        full = OfficeDay.setFocus(full, 1, .today, actor: .owner).office
        let plan = OfficeDayPlan.propose([DayPlanOffice("home", full, here: true)], Self.monday)
        #expect(plan.free == 0)
        #expect(plan.picks.isEmpty)
    }

    // ---- core functions the tools added ----

    @Test
    func aCriterionGetsNewWordsOnTheOwnersWordAndKeepsItsTick() {
        var office = OfficeReleases.add(Self.office("AIKO", 0), "AIKO", "R", "", ["Old"], .owner).office
        office = OfficeReleases.tick(office, 1, 1, true, .agent).office

        #expect(OfficeReleases.editCriterion(office, 1, 1, "New", .agent).refusal == .ownerOnly)
        #expect(OfficeReleases.editCriterion(office, 1, 7, "New", .agentOnRequest).refusal == .notFound)
        let edited = OfficeReleases.editCriterion(office, 1, 1, " New ", .agentOnRequest).office.findRelease(1)?.criteria[0]
        #expect(edited == ReleaseCriterion(id: 1, text: "New", done: true))
    }

    @Test
    func theNextCardCanSkipTheOneTheSessionHolds() {
        var office = Self.office("AIKO", 2)
        office = OfficeReleases.add(office, "AIKO", "R", "", [], .owner).office
        office = OfficeCards.setRelease(office, 1, 1, .owner).office
        office = OfficeCards.setRelease(office, 2, 1, .owner).office

        #expect(OfficeSessions.nextCard(office, 1, "s")?.number == 1)
        #expect(OfficeSessions.nextCard(office, 1, "s", skip: 1)?.number == 2)
    }

    /// A deck with this many cards in To do, each with a closed checklist.
    static func office(_ deck: String, _ cards: Int) -> OfficeData {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: deck, name: deck)]
        for index in stride(from: 1, through: cards, by: 1) {
            office = OfficeCards.add(office, deck, "Card \(index)", now, .owner, description: "- [x] Item", status: .todo).office
        }

        return office
    }
}
