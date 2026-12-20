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
}
