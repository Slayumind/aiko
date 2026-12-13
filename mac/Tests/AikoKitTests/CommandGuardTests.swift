import Foundation
import Testing

@testable import AikoKit

/// spec/cases/command-guard: the commands the hook stops before they run (D-594). The twin of
/// CommandGuardCaseTests.cs.
struct CommandGuardTests {
    private static let cases = SpecCases.json("command-guard")

    private static let push = GuardRisk(.push, "git push")

    private static let ask = GuardAsk(id: "a1", kind: .push, command: "git push", folder: "C:/work", askedAt: 1_000)

    @Test
    func theGuardFindsWhatCannotBeUndone() throws {
        let rows = try #require(Self.cases["cases"]?.arrayValue)
        #expect(!rows.isEmpty)
        for row in rows {
            let risk = CommandGuard.check(
                row["command"]?.stringValue, row["shell"]?.stringValue == "powershell" ? .powerShell : .bash,
                folder: try #require(Self.cases["folder"]?.stringValue), home: try #require(Self.cases["home"]?.stringValue),
                temp: try #require(Self.cases["temp"]?.stringValue))
            #expect(risk?.kind.rawValue.lowercased() == row["kind"]?.stringValue?.lowercased(), "\(row["name"]?.stringValue ?? "")")
        }
    }

    /// The folders of a Mac: the project, the home and the temporary folder of the system.
    @Test(arguments: [
        ("rm build/a.o", nil),
        ("rm ~/Documents/a.txt", .removeOutside),
        ("rm /Users/me/work/app/a.txt", nil),
        ("rm \"$TMPDIR/a.txt\"", nil),
        ("cd .. && rm a.txt", .removeOutside),
        ("/bin/rm -rf build", .removeTree),
        ("echo ok\r\ngit push", .push),
        ("zsh -lc 'git push'", .push),
    ] as [(String, GuardKind?)])
    func theFoldersOfAMacAreReadToo(command: String, kind: GuardKind?) {
        let risk = CommandGuard.check(
            command, .bash, folder: "/Users/me/work/app", home: "/Users/me", temp: "/var/folders/x/T/")
        #expect(risk?.kind == kind)
    }

    @Test
    func theRiskNamesThePartThatCannotBeUndone() {
        let risk = CommandGuard.check(
            "dotnet test && git push origin main", .bash, folder: "C:/work/app", home: "C:/Users/me", temp: "C:/Temp")
        #expect(risk?.command == "git push origin main")
    }

    @Test
    func onlyACallOfBashOrPowerShellIsRead() throws {
        let bash = try #require(GuardHook.read(#"{"tool_name":"Bash","tool_input":{"command":"git push"},"cwd":"C:/work"}"#))
        #expect(bash == ("git push", "C:/work", .bash))
        let power = try #require(GuardHook.read(#"{"tool_name":"PowerShell","tool_input":{"command":"rm x"}}"#))
        #expect(power == ("rm x", "", .powerShell))
        #expect(GuardHook.read(#"{"tool_name":"Edit","tool_input":{"file_path":"a"}}"#) == nil)
        #expect(GuardHook.read("not json") == nil)
    }

    @Test
    func eachVerdictSaysAllowDenyOrAskAndAPassSaysNothing() {
        func decision(_ verdict: GuardVerdict) -> String? {
            JsonNode.parse(GuardHook.output(verdict, Self.push))?["hookSpecificOutput"]?["permissionDecision"]?.stringValue
        }

        #expect(decision(.allowed) == "allow")
        #expect(decision(.allowedForSession) == "allow")
        #expect(decision(.refused) == "deny")
        #expect(decision(.expired) == "deny")
        #expect(decision(.askClaude) == "ask")
        #expect(GuardHook.output(.pass, Self.push) == nil)
    }

    @Test
    func onlyTheAnswerToThisQuestionCountsAndWithoutOneItExpiresIn30Minutes() {
        #expect(GuardHook.answered(Self.ask, nil, 61_000) == nil)
        #expect(GuardHook.answered(Self.ask, GuardAnswer(id: "old", allow: true, at: 2_000), 2_000) == nil)
        #expect(GuardHook.answered(Self.ask, GuardAnswer(id: "a1", allow: true, at: 2_000), 2_000) == .allowed)
        #expect(GuardHook.answered(Self.ask, GuardAnswer(id: "a1", allow: false, at: 2_000), 2_000) == .refused)
        #expect(GuardHook.answered(Self.ask, nil, 1_000 + 30 * 60_000) == .expired)
    }

    @Test
    func anAnswerForTheSessionAllowsTheKindAndOnlyThatKind() {
        #expect(GuardHook.answered(Self.ask, GuardAnswer(id: "a1", allow: true, at: 2_000, forSession: true), 2_000) == .allowedForSession)
        #expect(GuardHook.answered(Self.ask, GuardAnswer(id: "a1", allow: false, at: 2_000, forSession: true), 2_000) == .refused)

        let allowed = GuardAllowance.none.with(.push)
        #expect(GuardHook.allowed(Self.push, allowed) == .allowedForSession)
        #expect(GuardHook.allowed(GuardRisk(.removeOutside, "rm -f C:/x"), allowed) == nil)
        #expect(GuardHook.allowed(Self.push, .none) == nil)
    }

    @Test
    func anAllowanceSurvivesItsFileAndABrokenOneAllowsNothing() {
        let allowed = GuardAllowance.none.with(.push).with(.removeTree)
        #expect(GuardAllowance.fromJson(allowed.toJson()) == allowed)
        #expect(GuardAllowance.fromJson("not json").kinds.isEmpty)
        #expect(GuardAllowance.fromJson(nil).kinds.isEmpty)
        #expect(GuardAllowance.fromJson(#"{"kinds":["Push","Nonsense"]}"#).kinds == [.push])
    }

    @Test
    func aQuestionAndAnAnswerSurviveTheirFiles() {
        let ask = GuardAsk(id: "a1", kind: .removeTree, command: "rm -rf \"C:/x y\"", folder: "C:/work", askedAt: 42)
        #expect(GuardAsk.fromJson(ask.toJson()) == ask)
        let answer = GuardAnswer(id: "a1", allow: true, at: 43, forSession: true)
        #expect(GuardAnswer.fromJson(answer.toJson()) == answer)
        #expect(GuardAsk.fromJson("{broken") == nil)
        #expect(GuardAsk.askFile("../evil", "a1") == nil)
        #expect(GuardAsk.askFile("s-1", "../a1") == nil)
    }

    /// Two subagents of one session ask at once: each question has its own file and its own answer.
    @Test
    func eachQuestionOfASessionHasItsOwnFiles() throws {
        #expect(GuardAsk.askFile("s-1", "a1") == "s-1.a1.ask.json")
        #expect(GuardAsk.answerFile("s-1", "a1") == "s-1.a1.answer.json")
        #expect(GuardAsk.allowFile("s-1") == "s-1.allow.json")
        #expect(try #require(GuardAsk.ofAskFile("s-1.a1.ask.json")) == ("s-1", "a1"))
        #expect(GuardAsk.ofAskFile("s-1.ask.json") == nil)
        #expect(GuardAsk.ofAskFile("s-1.allow.json") == nil)
    }

    @Test
    func aWindowThatStartsTakesAwayAllowancesAndExpiredQuestionsOnly() {
        let ask = Self.ask.toJson()
        #expect(GuardAsk.isLeftover("s-1.allow.json", "{}", 0))
        #expect(!GuardAsk.isLeftover("s-1.a1.ask.json", ask, 2_000))
        #expect(GuardAsk.isLeftover("s-1.a1.ask.json", ask, Self.ask.expiresAt))
        #expect(GuardAsk.isLeftover("s-1.a1.ask.json", "{broken", 2_000))
        #expect(!GuardAsk.isLeftover("s-1.a1.answer.json", "{}", 2_000))
    }

    @Test
    func theRulesPluginWaitsForTheGuardAndBlocksOnItsFailure() throws {
        let file = try #require(RulesPlugin.files("/aiko/bridge").first { $0.path == "hooks/hooks.json" })
        let before = try #require(JsonNode.parse(file.content)?["hooks"]?["PreToolUse"]?.arrayValue?.first)
        #expect(before["matcher"]?.stringValue == "Bash|PowerShell")
        let hook = try #require(before["hooks"]?.arrayValue?.first)
        #expect(hook["args"]?.arrayValue?.first?.stringValue == "guard")
        #expect(hook["onFailure"]?.stringValue == "block")
        #expect((hook["timeout"]?.int64Value ?? 0) > 30 * 60)
        #expect(hook["async"] == nil)
        #expect(BridgeMode.forArguments(["guard"]) == .commandGuard)
    }

    @Test
    func theBranchIsReadFromTheHead() {
        #expect(GuardWords.branch("ref: refs/heads/feature/a\n") == "feature/a")
        #expect(GuardWords.branch("0123456789abcdef") == "0123456")
        #expect(GuardWords.branch(nil) == nil)
    }
}
