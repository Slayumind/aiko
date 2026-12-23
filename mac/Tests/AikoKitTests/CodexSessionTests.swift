import Foundation
import Testing

@testable import AikoKit

/// A session of Codex in the terminal of Aiko, by the rows of spec/cases/codex-session.
/// The twin of CodexSessionTests.cs.
struct CodexSessionTests {
    static let cases = SpecCases.json("codex-session")

    static func codex() throws -> AgentDescription { try #require(AgentCatalog.find("codex")) }

    static func rows(_ key: String) -> [JsonNode] { cases[key]?.arrayValue ?? [] }

    static func words(_ node: JsonNode?) -> [String] { (node?.arrayValue ?? []).compactMap(\.stringValue) }

    static func request(
        _ row: JsonNode, bridge: String? = nil, office: Bool? = nil, started: Bool? = nil
    ) -> LaunchRequest {
        func word(_ key: String) -> String { row[key]?.stringValue ?? "" }
        return LaunchRequest(
            configDirectory: "C:\\Users\\me\\.codex-work", userProfile: "C:\\Users\\me", environmentName: "Work",
            sessionId: "s-1", started: started ?? (row["started"]?.boolValue ?? false),
            conversationId: word("conversation"), firstPrompt: word("prompt"),
            bridgePath: bridge ?? word("bridge"), account: word("account"),
            office: office ?? (row["office"]?.boolValue ?? false), sandbox: row["sandbox"]?.boolValue ?? false,
            persona: row["persona"]?.boolValue ?? false)
    }

    @Test
    func aStartBringsTheRulesAndTheOfficeAsSettingsOfOneRun() throws {
        let codex = try Self.codex()
        #expect(!Self.rows("starts").isEmpty)
        for row in Self.rows("starts") {
            let name = row["name"]?.stringValue ?? ""
            let all = AgentLaunchPlan.forRequest(.windows, codex, Self.request(row), inheritedVariables: []).arguments
            #expect((row["noDaemon"]?.boolValue ?? false) == all.contains("--no-daemon"), "\(name)")
            let arguments = all.filter { $0 != "--no-daemon" }
            let flags = Int(row["flags"]?.int64Value ?? 0)
            let settings = arguments.prefix(flags * 2).joined(separator: "\n")

            #expect(arguments.filter { $0 == "-c" }.count == flags, "\(name)")
            #expect(Array(arguments.dropFirst(flags * 2)) == Self.words(row["last"]), "\(name)")
            for piece in Self.words(row["has"]) {
                #expect(settings.contains(piece), "\(name): \(piece)")
            }
            for piece in Self.words(row["hasNot"]) where piece != "{" {
                #expect(!settings.contains(piece), "\(name): \(piece)")
            }
            #expect(!settings.contains("{bridge") && !settings.contains("{account"), "\(name)")
        }
    }

    @Test
    func theRowSaysWhatCodexDoes() throws {
        let codex = try Self.codex()
        #expect(!Self.rows("events").isEmpty)
        for row in Self.rows("events") {
            let found = TerminalEvent.fromHook(row["input"]?.toJsonString(escaping: .relaxed), now: 1, agent: codex)

            let name = row["name"]?.stringValue ?? ""
            #expect(found?.kind.rawValue == row["kind"]?.stringValue, "\(name)")
            #expect(found?.detail == row["detail"]?.stringValue, "\(name)")
        }
    }

    @Test
    func theTitleSaysOnlyWhetherATurnGoesOn() throws {
        let codex = try Self.codex()
        for row in Self.rows("titles") {
            let title = ClaudeTitle.parse(row["title"]?.stringValue, codex)

            #expect(title?.working == row["working"]?.boolValue)
            #expect(title?.sessionName == nil)
        }

        #expect(ClaudeTitle.parse("\u{2733} the subject", AgentCatalog.claude)?.sessionName == "the subject")
    }

    /// From the hook and the title to the sign the tab of the environment and the island draw.
    @Test
    func theTabAndTheIslandShowWhatCodexDoes() throws {
        let codex = try Self.codex()
        #expect(!Self.rows("signs").isEmpty)
        for row in Self.rows("signs") {
            var title: ClaudeTitle?
            var last: TerminalEvent?
            var now: Int64 = 0
            var seenAt: Int64 = 0
            var answeredAt: Int64 = 0
            for step in row["steps"]?.arrayValue ?? [] {
                now += 1000
                if let text = step["title"]?.stringValue {
                    title = ClaudeTitle.parse(text, codex)
                } else if let hook = step["hook"] {
                    let came = try #require(
                        TerminalEvent.fromHook(hook.toJsonString(escaping: .relaxed), now: now, agent: codex))
                    last = came.replaces(last) ? TerminalEvent.fromJson(came.toJson()) : last
                } else if step["typed"] != nil {
                    answeredAt = now
                } else {
                    seenAt = now
                }
            }

            let name = row["name"]?.stringValue ?? ""
            let activity = TerminalPulse.of(title, last, seenAt: seenAt, answeredAt: answeredAt)
            let signs = SessionCounts.of([(id: "s", activity: activity)]).marks
                .filter { $0.count > 0 }.map { StateSigns.text($0.sign) }.joined()
            let says = TerminalPulse.says(activity, last)

            #expect(signs == row["sign"]?.stringValue ?? "", "\(name)")
            #expect(says?.kind.rawValue == row["says"]?.stringValue, "\(name)")
            #expect(says?.detail == row["detail"]?.stringValue, "\(name)")
        }
    }

    @Test
    func theGuardReadsTheShellBehindBashAndAnswersAsCodexUnderstands() throws {
        let codex = try Self.codex()
        for row in Self.cases["guard"]?["shells"]?.arrayValue ?? [] {
            let agent = try #require(AgentCatalog.find(row["agent"]?.stringValue))
            let platform: PlatformConventions = row["platform"]?.stringValue == "windows" ? .windows : .macOS
            let expected: GuardShell = row["shell"]?.stringValue == "PowerShell" ? .powerShell : .bash

            #expect(GuardHook.bashOf(agent, platform) == expected)
        }

        let verdicts: [String: GuardVerdict] = [
            "Pass": .pass, "Allowed": .allowed, "AllowedForSession": .allowedForSession,
            "Refused": .refused, "Expired": .expired, "AskClaude": .askClaude,
        ]
        let risk = GuardRisk(.push, "git push")
        for row in Self.cases["guard"]?["outputs"]?.arrayValue ?? [] {
            let verdict = try #require(verdicts[row["verdict"]?.stringValue ?? ""])
            let output = GuardHook.output(verdict, risk, codex)
            let said = JsonNode.parse(output)?["hookSpecificOutput"]?["permissionDecision"]?.stringValue

            #expect(said == row["says"]?.stringValue)
            #expect((output == nil) == (row["says"]?.stringValue == nil))
        }

        #expect(GuardHook.output(.askClaude, risk, AgentCatalog.claude)?.contains("\"ask\"") == true)
    }

    @Test
    func thePersonIsAskedAboutTheHooksUntilTheyRunAndAgainWhenTheyChange() {
        func word(_ key: String) -> String { Self.cases["reviews"]?[key]?.stringValue ?? "" }

        let read = TerminalSessions.fromJson(TerminalSessions.empty.hooksRan(word("folder"), word("hooks")).toJson())

        #expect(TerminalSessions.empty.asksHooks(word("folder"), word("hooks")))
        #expect(!TerminalSessions.empty.asksHooks(word("folder"), ""))
        #expect(!read.asksHooks(word("folder"), word("hooks")))
        #expect(read.asksHooks(word("folder"), word("other")))
        #expect(!TerminalSessions.empty.toJson().contains("hooks"))
    }

    @Test
    func codexSaysItselfWhetherTheHooksAreReviewed() throws {
        #expect(!Self.rows("trust").isEmpty)
        for row in Self.rows("trust") {
            let line = try #require(row["line"]).toJsonString(escaping: .relaxed)

            #expect(HooksReview.trusted(line) == row["trusted"]?.boolValue, "\(row["name"]?.stringValue ?? "")")
        }

        #expect(HooksReview.trusted("not json") == nil)
        #expect(HooksReview.lines("/a b").allSatisfy { !$0.contains("\n") })
        let codex = try Self.codex()
        #expect(!codex.hooksServer.isEmpty)
    }

    /// The text of the review is the text of the hooks: the Office of an environment is not in it, so
    /// turning it on does not ask again.
    @Test
    func onlyAnAgentThatReviewsHooksHasSomethingToAsk() throws {
        let codex = try Self.codex()
        let row = try #require(Self.rows("starts").first)
        let text = AgentLaunchPlan.hooksText(.windows, codex, Self.request(row))

        #expect(!text.isEmpty)
        #expect(AgentLaunchPlan.hooksText(.windows, codex, Self.request(row, office: false, started: true)) == text)
        #expect(AgentLaunchPlan.hooksText(.windows, codex, Self.request(row, bridge: "")).isEmpty)
        #expect(AgentLaunchPlan.hooksText(.windows, AgentCatalog.claude, Self.request(row)).isEmpty)
    }

    /// The skills come and go with the same switches as for Claude Code, and nothing runs twice.
    @Test
    func thePluginsRunOnlyForWhatChanged() throws {
        let codex = try Self.codex()
        let plugins = try #require(codex.plugins)
        let office = AgentShelf.officeVersion()
        let full = ["aiko": "1.3.0+a", "aiko-office": office]
        func lines(_ taken: [String: String], _ now: [String: String]) -> [String] {
            AgentShelf.commands(plugins, "m", taken: taken, wanted: now).map { $0.joined(separator: " ") }
        }

        #expect(lines(AgentShelf.readNote(nil), full)
            == ["plugin marketplace add m", "plugin add aiko@aiko", "plugin add aiko-office@aiko"])
        #expect(lines(AgentShelf.readNote(AgentShelf.note(full)), full).isEmpty)
        #expect(lines(full, ["aiko-office": office]) == ["plugin remove aiko@aiko"])
        #expect(lines(full, ["aiko": "1.4.0+b", "aiko-office": office])
            == ["plugin marketplace add m", "plugin add aiko@aiko"])
        #expect(AgentShelf.officeFiles()["skills/office/SKILL.md"] != nil)
    }

    @Test
    func aRowNamesTheAgentOnlyWhenItIsNotTheOneOfTheEnvironment() {
        let sessions = TerminalSessions.empty
            .add(id: "a", environment: "Work", folder: "/w", name: "", now: 1)
            .add(id: "b", environment: "Work", folder: "/w", name: "", now: 1, agent: "codex")
            .add(id: "c", environment: "Work", folder: "/w", name: "", now: 1, kind: .shell)
        func agents(_ usual: String) -> [String] {
            SessionRows.of(sessions, "Work", live: { _ in nil }, usual: usual).first?.rows.map(\.agent) ?? []
        }

        #expect(agents("claude") == ["", "Codex", ""])
        #expect(agents("codex") == ["Claude", "", ""])
    }

    @Test
    func theHookNamesItsAgent() {
        #expect(TerminalEvent.agentFrom(["terminal-event", "codex"]).id == "codex")
        #expect(TerminalEvent.agentFrom(["terminal-event"]).id == "claude")
        #expect(TerminalEvent.agentFrom(["guard", "somebody"]).id == "claude")
    }
}
