import Foundation
import Testing

@testable import AikoKit

/// An agent is a description, not code: the made-up agent of spec/cases/agent-description starts,
/// comes back and tells what it does with no word about it in the core.
/// The twin of AgentDescriptionTests.cs.
struct AgentDescriptionTests {
    static let cases = SpecCases.json("agent-description")

    static func other() throws -> AgentDescription {
        try #require(AgentDescription.parse(cases["agent"]?.toJsonString(escaping: .relaxed)))
    }

    static func words(_ node: JsonNode?) -> [String] {
        (node?.arrayValue ?? []).compactMap(\.stringValue)
    }

    @Test
    func anAgentKnownOnlyByItsDescriptionStartsAndComesBack() throws {
        let other = try Self.other()
        for row in Self.cases["starts"]?.arrayValue ?? [] {
            let name = row["name"]?.stringValue ?? ""
            let request = LaunchRequest(
                configDirectory: row["configDirectory"]?.stringValue ?? "",
                userProfile: Self.cases["userProfile"]?.stringValue ?? "",
                environmentName: "Work",
                sessionId: row["sessionId"]?.stringValue ?? "",
                started: row["started"]?.boolValue ?? false,
                hooksFile: row["hooksFile"]?.stringValue ?? "",
                conversationId: row["conversationId"]?.stringValue ?? "",
                firstPrompt: row["firstPrompt"]?.stringValue ?? "",
                planning: row["planning"]?.boolValue ?? false)

            let plan = AgentLaunchPlan.forRequest(
                .windows, other, request, inheritedVariables: Self.words(row["inherited"]))

            #expect(plan.arguments == Self.words(row["arguments"]), "\(name)")
            #expect(
                plan.variables.first { $0.name == "OTHER_HOME" }?.value == row["config"]?.stringValue, "\(name)")
            #expect(plan.variables.filter { $0.value == nil }.map(\.name) == Self.words(row["removed"]), "\(name)")
        }
    }

    @Test
    func theToolsOfAnAgentAreToldByItsDescription() throws {
        let other = try Self.other()
        for row in Self.cases["tools"]?.arrayValue ?? [] {
            var hook = JsonObject()
            hook["hook_event_name"] = .string("PreToolUse")
            hook["tool_name"] = row["tool"]
            hook["tool_input"] = row["input"]

            let found = TerminalEvent.fromHook(JsonNode.object(hook).toJsonString(escaping: .relaxed), now: 1, agent: other)

            let name = row["name"]?.stringValue ?? ""
            #expect(found?.kind.rawValue == row["kind"]?.stringValue, "\(name)")
            #expect(found?.detail == row["detail"]?.stringValue, "\(name)")
        }
    }

    @Test
    func aBrokenDescriptionReadsAsNone() {
        for row in Self.cases["broken"]?.arrayValue ?? [] {
            #expect(AgentDescription.parse(row["text"]?.stringValue) == nil, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func claudeIsInTheCatalogAndAnUnknownAgentIsNot() {
        #expect(AgentCatalog.claude.id == AgentCatalog.claudeId)
        #expect(AgentCatalog.find("CLAUDE") == AgentCatalog.claude)
        #expect(AgentCatalog.find("somebody") == nil)
        #expect(AgentCatalog.find(nil) == nil)
    }

    @Test
    func aSessionOfClaudeComesBackByItsOwnIdUntilItMovesOn() throws {
        var session = TerminalSession(id: "s-1", environment: "Work", folder: "/work", name: "one")

        #expect(session.resumeId == "s-1")
        session.conversation = "c-2"
        #expect(session.resumeId == "c-2")
        #expect(try Self.other().conversationOf("s-1", "") == "")
    }

    /// SwiftPM cannot read files outside mac/, so both cores keep a copy of every description.
    @Test
    func theMacCopiesAreByteForByteTheWindowsOnes() throws {
        func files(_ folder: String) throws -> [String: Data] {
            let url = SpecCases.repository().appendingPathComponent(folder)
            let found = try FileManager.default.contentsOfDirectory(at: url, includingPropertiesForKeys: nil)
            return try Dictionary(uniqueKeysWithValues: found.map { ($0.lastPathComponent, try Data(contentsOf: $0)) })
        }

        #expect(try files("src/Aiko.Core/AgentDescriptions") == files("mac/Sources/AikoKit/AgentDescriptions"))
    }
}
