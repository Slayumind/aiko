import Foundation
import Testing

@testable import AikoKit

/// The persona of Aiko in an agent beside Claude Code, by the rows of spec/cases/agent-persona. The
/// twin of AgentPersonaTests.cs.
struct AgentPersonaTests {
    private static let cases = SpecCases.json("agent-persona")

    private static func settings() -> EnvironmentSettings {
        EnvironmentSettings((cases["environments"]?.arrayValue ?? []).map { row in
            let name = row["name"]?.stringValue ?? ""
            var environment = AikoEnvironment(name, ["/x/" + name])
            environment.persona = row["persona"]?.boolValue ?? false
            return environment
        })
    }

    private static func sessions() -> TerminalSessions {
        (cases["sessions"]?.arrayValue ?? []).reduce(TerminalSessions.empty) { sessions, row in
            sessions.add(
                id: row["id"]?.stringValue ?? "", environment: row["environment"]?.stringValue ?? "", folder: "/work", name: "",
                now: 1, kind: row["kind"]?.stringValue == "shell" ? .shell : .agent, agent: row["agent"]?.stringValue ?? "")
        }
    }

    @Test
    func onlyAnAgentBesideClaudeCodeWhereSheIsOnGetsHer() {
        let rows = Self.cases["rows"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let got = AgentPersona.forSession(Self.settings(), Self.sessions(), row["session"]?.stringValue)
            #expect(got == row["persona"]?.boolValue, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func theHookBringsTheAgreementAndThenThePersona() {
        #expect(AgentPersona.hookText(false, .normal) == WorkingAgreement.text)
        let both = AgentPersona.hookText(true, .musou)
        #expect(both.hasPrefix(WorkingAgreement.text) && both.hasSuffix(PersonaPrompt.compose(.musou)))
    }

    /// Codex cuts the middle out of a hook's text that is over its limit, 2500 tokens when none is
    /// given. It counts four bytes as a token.
    @Test
    func codexTakesTheWholeTextAtEveryTemperament() throws {
        let request = LaunchRequest(
            configDirectory: "/x", userProfile: "/", environmentName: "Work", sessionId: "s-1", started: false,
            conversationId: "", firstPrompt: "", bridgePath: "/b", account: "/a", office: false, sandbox: false)
        let codex = try #require(AgentCatalog.find("codex"))
        let start = try #require(
            AgentLaunchPlan.forRequest(.macOS, codex, request, inheritedVariables: []).arguments
                .first { $0.hasPrefix("hooks.SessionStart=") })
        let limits = start.components(separatedBy: "additionalContextLimit=").dropFirst()
            .compactMap { Int($0.prefix { $0.isNumber }) }

        #expect(limits.count == 5)
        let limit = try #require(limits.first)
        for temperament in Temperament.allCases {
            #expect(AgentPersona.hookText(true, temperament).utf8.count / 4 <= limit, "\(temperament)")
        }

        // A letter of any language is at most three bytes, and a hook of the memory keeps to its own cut.
        #expect(limits.dropFirst(2).allSatisfy { $0 >= MemoryBridge.hookLimit * 3 / 4 })
    }

    @Test
    func onlyAHookThatNamesAnAgentAsksWhetherTheSessionGetsTheMemory() {
        #expect(MemoryBridge.isForAgent(["memory", "facts", "codex"]))
        #expect(!MemoryBridge.isForAgent(["memory", "facts"]))
        #expect(!MemoryBridge.isForAgent(["guard", "facts", "codex"]))
        #expect(MemoryBridge.modeFor(["memory", "facts", "codex"]) == .facts)
    }
}
