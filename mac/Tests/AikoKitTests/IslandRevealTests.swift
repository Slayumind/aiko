import Foundation
import Testing

@testable import AikoKit

struct IslandRevealTests {
    static let now = utc(2026, 9, 14, 12)

    private func card(_ environment: String, _ percent: Int, stale: Bool = false) -> CardState {
        CardState.from(
            LimitSnapshot(
                environment: environment,
                source: .statusLine,
                receivedAt: stale ? Self.now.adding(hours: -2) : Self.now,
                windows: [LimitWindow(kind: .fiveHour, percent: percent, resetsAt: Self.now.adding(hours: 3))]),
            Self.now)
    }

    @Test(arguments: [
        (65, 76, true),
        (80, 91, true),
        (40, 95, true),
        (76, 80, false),
        (91, 20, false),
        (40, 60, false),
        (74, 75, true),
        (95, 100, true),
        (65, 71, false),
    ])
    func theIslandOpensWhenALimitReachesItsNextStep(before: Int, after: Int, opens: Bool) {
        #expect(IslandReveal.risen([card("Work", before)], [card("Work", after)]) == (opens ? ["Work"] : []))
    }

    @Test
    func theFirstNumbersAndNumbersAfterASilenceDoNotOpenIt() {
        #expect(IslandReveal.risen([], [card("Work", 92)]).isEmpty)
        #expect(IslandReveal.risen([card("Work", 50, stale: true)], [card("Work", 92)]).isEmpty)
    }

    @Test
    func onlyTheEnvironmentThatReachedAStepIsNamed() {
        let before = [card("Aiko", 30), card("Work", 65)]
        let after = [card("Aiko", 31), card("Work", 78)]

        #expect(IslandReveal.risen(before, after) == ["Work"])
    }
}
