import Foundation
import Testing

@testable import AikoKit

/// A card in a release of another deck and on a criterion (D-564). The hold of a criterion by a
/// blocker is in spec/cases/office-release, "tick". The twin of OfficeCriterionTests.cs.
struct OfficeCriterionTests {
    static let now = OfficeMoment(2026, 12, 7, 12, 0, offsetMinutes: 60)

    static func office() -> OfficeData {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko"), OfficeDeck(code: "SP", name: "Space")]
        office = OfficeReleases.add(office, "AIKO", "Cards", "", ["Works", "Ships"], .owner).office
        return OfficeCards.add(office, "SP", "Waits for the API", now, .owner, type: .blocker).office
    }

    @Test
    func aCardGoesIntoAReleaseOfAnotherDeckAndNamesItsCriterion() {
        let result = OfficeCards.setRelease(Self.office(), 1, 1, .agentOnRequest, criterion: 2)

        #expect(result.done)
        #expect(result.office.findCard(1)?.release == 1)
        #expect(result.office.findCard(1)?.criterion == 2)
    }

    @Test
    func aCriterionTheReleaseDoesNotHaveIsNotFound() {
        #expect(OfficeCards.setRelease(Self.office(), 1, 1, .owner, criterion: 9).refusal == .notFound)
    }

    @Test
    func takingTheCardOutOfItsReleaseTakesTheCriterionToo() {
        let office = OfficeCards.setRelease(Self.office(), 1, 1, .owner, criterion: 2).office
        let result = OfficeCards.setRelease(office, 1, nil, .owner)

        #expect(result.office.findCard(1)?.release == nil)
        #expect(result.office.findCard(1)?.criterion == nil)
    }

    @Test
    func theCriterionGoesThroughTheFile() {
        let office = OfficeCards.setRelease(Self.office(), 1, 1, .owner, criterion: 2).office

        #expect(OfficeFile.readOffice(OfficeFile.write(office)).value.findCard(1)?.criterion == 2)
    }
}
