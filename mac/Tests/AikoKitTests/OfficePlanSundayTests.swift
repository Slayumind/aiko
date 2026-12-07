import Foundation
import Testing

@testable import AikoKit

/// On Sunday the week is over: an empty «later this week» is not drawn (D-567). The twin of
/// OfficePlanSundayTests.cs.
struct OfficePlanSundayTests {
    static let sunday = DateOnly(2026, 12, 6)
    static let monday = DateOnly(2026, 12, 7)

    static func empty(_ index: Int) -> PlanColumn { PlanColumn(index: index, groups: [], norm: nil, bar: []) }

    @Test
    func anEmptyLaterThisWeekHidesOnSundayOnly() {
        #expect(OfficePlan.hides(.day, Self.empty(2), Self.sunday))
        #expect(!OfficePlan.hides(.day, Self.empty(2), Self.monday))
    }

    @Test
    func todayTomorrowAndTheMonthScaleAlwaysStand() {
        #expect(!OfficePlan.hides(.day, Self.empty(0), Self.sunday))
        #expect(!OfficePlan.hides(.day, Self.empty(1), Self.sunday))
        #expect(!OfficePlan.hides(.month, Self.empty(2), Self.sunday))
    }
}
