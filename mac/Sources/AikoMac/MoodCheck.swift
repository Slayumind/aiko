import AikoKit
import AppKit

/// --try-mood: the face Aiko has while nothing happens follows the limits (D-673), and she looks again by
/// herself after a reset. Which face is the rule of TrayMood; here the player of the shell has to tell it.
/// The numbers are made up and nothing is saved. The twin of MoodPlayerTests.cs.
@MainActor
enum MoodCheck {
    static func run() {
        let play = MoodPlay()
        var told: [AikoFace] = []
        play.faceChanged = { told.append($0) }

        play.follow(settings(persona: true))
        play.onLimits(at(74))
        check("below 75 % she stays calm", told.isEmpty, told)
        play.onLimits(at(75))
        play.onLimits(at(80))
        check("from 75 % she is tired, and says it once", told == [.tired], told)
        play.follow(settings(persona: false))
        check("a persona turned off takes the tired face away", told == [.tired, .fresh], told)
        play.onLimits(at(100))
        check("without a persona she stays calm", told == [.tired, .fresh], told)

        // The owner closed the last session of an agent at its end: it troubles nobody (D-675).
        play.onLimits(withRoomyClaude(codexInUse: false))
        play.follow(settings(persona: true))
        told = []
        play.onLimits(withRoomyClaude(codexInUse: true))
        play.onLimits(withRoomyClaude(codexInUse: false))
        check("an agent nobody works with does not make her tired", told == [.tired, .fresh], told)

        // A limit turns over with nobody at work, and no new number comes to say it.
        play.onLimits(at(40))
        told = []
        let limits = at(80, resetsIn: 0.3)
        play.limitsDue = { play.onLimits(limits) }
        play.onLimits(limits)
        DispatchQueue.main.asyncAfter(deadline: .now() + 3) {
            check("after a reset she is calm by herself", told == [.tired, .fresh], told)
            play.stop()
            NSApp.terminate(nil)
        }
    }

    private static func settings(persona: Bool) -> EnvironmentSettings {
        var main = AikoEnvironment("Main", ["/made-up/.claude"])
        main.persona = persona
        return EnvironmentSettings([main])
    }

    private static func withRoomyClaude(codexInUse: Bool) -> [(name: String, agents: [AgentLimit])] {
        let codex = AgentLimit("codex", at(100)[0].agents[0].snapshot, inUse: codexInUse)
        return [("Main", at(6)[0].agents + [codex])]
    }

    private static func at(_ percent: Int, resetsIn seconds: TimeInterval = 10_800) -> [(name: String, agents: [AgentLimit])] {
        let now = Date()
        let window = LimitWindow(kind: .fiveHour, percent: percent, resetsAt: now.addingTimeInterval(seconds))
        let snapshot = LimitSnapshot(environment: "Main", source: .statusLine, receivedAt: now, windows: [window])
        return [("Main", [AgentLimit(AgentCatalog.claudeId, snapshot)])]
    }

    private static func check(_ what: String, _ ok: Bool, _ told: [AikoFace]) {
        Log.write("self test: \(ok ? "ok" : "FAILED"): \(what) (\(told.map { "\($0)" }.joined(separator: ", ")))")
    }
}
