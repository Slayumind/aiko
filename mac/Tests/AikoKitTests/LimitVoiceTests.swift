import Foundation
import Testing

@testable import AikoKit

/// The persona says once a step that the limit is near its end (D-614). The twin of
/// LimitVoiceTests.cs.
struct LimitVoiceTests {
    private static let now = Date(timeIntervalSince1970: 1_796_990_400)

    private static let input = #"{"session_id":"s1","prompt":"go on"}"#

    private static let hour: TimeInterval = 3600

    private static func limit(_ percent: Int, resetInHours: Double = 30, at: Date = now) -> LimitSnapshot {
        LimitSnapshot(
            environment: "Kodiaks", source: .statusLine, receivedAt: at,
            windows: [LimitWindow(kind: .sevenDay, percent: percent, resetsAt: at.addingTimeInterval(resetInHours * hour))])
    }

    @Test
    func farFromTheEndAndAtTheEndNothingIsSaid() {
        #expect(LimitVoice.onPrompt(Self.input, Self.limit(74), nil, Self.now) == nil)
        #expect(LimitVoice.onPrompt(Self.input, Self.limit(100), nil, Self.now) == nil)
    }

    @Test
    func eachStepIsSaidOnceInASession() throws {
        let first = try #require(LimitVoice.onPrompt(Self.input, Self.limit(77), nil, Self.now))
        #expect(first.context.contains("weekly limit of this environment is at 77 %"))
        #expect(first.context.contains("Do not suggest moving the work to another environment"))

        // The same window of the limit: only the percent moved.
        #expect(LimitVoice.onPrompt(Self.input, Self.limit(80), first.json, Self.now.addingTimeInterval(300)) == nil)
        let close = LimitVoice.onPrompt(Self.input, Self.limit(92), first.json, Self.now.addingTimeInterval(600))
        #expect(close?.context.contains("92 %") == true)
    }

    @Test
    func anotherSessionHearsItToo() throws {
        let first = try #require(LimitVoice.onPrompt(Self.input, Self.limit(77), nil, Self.now))
        #expect(LimitVoice.onPrompt(#"{"session_id":"s2","prompt":"hi"}"#, Self.limit(77), first.json, Self.now) != nil)
    }

    @Test
    func aNewWindowOfTheLimitIsSaidAgain() throws {
        let first = try #require(LimitVoice.onPrompt(Self.input, Self.limit(77, resetInHours: 2), nil, Self.now))
        let later = Self.now.addingTimeInterval(3 * Self.hour)
        #expect(LimitVoice.onPrompt(Self.input, Self.limit(78, resetInHours: 168, at: later), first.json, later) != nil)
    }

    @Test
    func oldNumbersAndAHookWithoutASessionSayNothing() {
        let old = Self.limit(90, resetInHours: 120, at: Self.now.addingTimeInterval(-48 * Self.hour))
        #expect(LimitVoice.onPrompt(Self.input, old, nil, Self.now) == nil)
        #expect(LimitVoice.onPrompt(#"{"prompt":"x"}"#, Self.limit(90), nil, Self.now) == nil)
        #expect(LimitVoice.onPrompt(Self.input, nil, nil, Self.now) == nil)
    }

    @Test
    func thePromptHookJoinsTheLimitLineWithItsOwn() {
        let step = MemoryBridge.onPrompt(Self.input, nil, DateOnly(2026, 12, 11), given: nil, Date(), more: "limit line")
        #expect(step.output?.contains("limit line") == true)
    }
}
