import Foundation
import Testing

@testable import AikoKit

/// The chips of the left column (D-595), the pages in place of a terminal (D-609), the checklist of
/// the first run (AIKO-664) and the words shared by every screen, by the rows of
/// spec/cases/branch-chips, terminal-window and checklist-keys.
struct BranchChipsTests {
    private static var chips: JsonObject { SpecCases.json("branch-chips") }

    private static var checklist: JsonObject { SpecCases.json("checklist-keys") }

    private static let languages = [(StringLanguage.english, "en"), (StringLanguage.russian, "ru")]

    @Test
    func theAgentsChipTakesTheFaceOfTheMostImportantState() {
        for row in Self.chips["faces"]?.arrayValue ?? [] {
            func percents(_ name: String) -> [Int?] { (row[name]?.arrayValue ?? []).map { $0.int64Value.map { Int($0) } } }
            let face = BranchChips.face(
                Self.counts(row), rooms: percents("rooms"), fullest: percents("fullest"), persona: row["persona"]?.boolValue ?? false)
            #expect(face.map { "\($0)" } == row["face"]?.stringValue?.lowercased(), "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func aChipShowsOneSignAndEveryoneWhoWaits() {
        for row in Self.chips["marks"]?.arrayValue ?? [] {
            let mark = BranchChips.mark(Self.counts(row))
            #expect(mark?.sign.rawValue == row["sign"]?.stringValue)
            #expect(mark == nil || mark?.count == Self.int(row["count"]))
        }
    }

    @Test(arguments: languages)
    func theTipSaysTheWholeRow(_ language: StringLanguage, _ column: String) {
        Strings.$spoken.withValue(language) {
            for row in Self.chips["rows"]?.arrayValue ?? [] {
                #expect(BranchChips.row(Self.counts(row)) == row[column]?.stringValue)
            }

            for row in Self.chips["where"]?.arrayValue ?? [] {
                let branch: WindowBranch = row["branch"]?.stringValue == "Office" ? .office : .agents
                let words = BranchChips.where(branch, folded: row["folded"]?.boolValue ?? false, row["environment"]?.stringValue ?? "")
                #expect(words == row[column]?.stringValue)
            }
        }
    }

    @Test
    func theLimitShowsFromFiftyAndStepsAtSeventyFiveAndNinety() {
        for row in Self.chips["percents"]?.arrayValue ?? [] {
            let percent = row["percent"]?.int64Value.map { Int($0) }
            #expect(BranchChips.percent(percent) == row["text"]?.stringValue)
            #expect("\(BranchChips.tone(percent))" == row["tone"]?.stringValue?.lowercased())
        }
    }

    @Test
    func inANarrowChipThePercentGoesFirst() {
        for row in Self.chips["fit"]?.arrayValue ?? [] {
            let fit = BranchChips.fit(
                row["room"]?.doubleValue ?? 0, name: row["name"]?.doubleValue ?? 0, mark: row["mark"]?.doubleValue ?? 0,
                percent: row["percent"]?.doubleValue ?? 0, agent: row["agent"]?.doubleValue ?? 0)
            #expect(fit.agent == (row["showAgent"]?.boolValue ?? false))
            #expect(fit.mark == row["showMark"]?.boolValue && fit.percent == row["showPercent"]?.boolValue)
        }
    }

    @Test
    func aPairSharesItsRoomEquallyUntilAContentDoesNotFit() {
        for row in Self.chips["shares"]?.arrayValue ?? [] {
            let needs = (row["needs"]?.arrayValue ?? []).map { $0.doubleValue ?? 0 }
            let shares = BranchChips.shares(row["room"]?.doubleValue ?? 0, needs, chosen: Self.int(row["chosen"]))
            let expected = (row["shares"]?.arrayValue ?? []).map { $0.doubleValue ?? 0 }
            #expect(expected.count == shares.count)
            #expect(zip(expected, shares).allSatisfy { abs($0 - $1) < 0.0006 }, "\(shares)")
        }
    }

    // ---- terminal-window, "mainKeys" ----

    @Test
    func eachPageInPlaceOfATerminalHasItsPairs() {
        for row in SpecCases.json("terminal-window")["mainKeys"]?.arrayValue ?? [] {
            let pairs: [KeyPair]
            switch row["page"]?.stringValue {
            case "resume": pairs = [MainKeys.resume]
            case "noClaude": pairs = MainKeys.notStarted(.noClaude)
            case "failed": pairs = MainKeys.notStarted(.failed)
            case "folderGone": pairs = MainKeys.notStarted(.folderGone)
            default: pairs = MainKeys.stop(StopQuestion.of(.quit))
            }
            let expected = (row["pairs"]?.arrayValue ?? []).map { ($0.arrayValue ?? []).map { $0.stringValue ?? "" } }
            #expect(expected == pairs.map { [$0.holds ? "Space" : $0.key, $0.verb, $0.tone.rawValue] })
        }
    }

    // ---- terminal-window, "startWords" ----

    @Test
    func eachReasonNotToStartHasItsWords() {
        Strings.$spoken.withValue(.english) {
            for row in SpecCases.json("terminal-window")["startWords"]?.arrayValue ?? [] {
                let problem = StartProblem(rawValue: row["problem"]?.stringValue ?? "")
                #expect(problem != nil)
                let words = problem.map { StartWords.of($0, shell: row["shell"]?.boolValue ?? false, folder: "/work/game", program: "Codex") }
                #expect(words?.title == row["title"]?.stringValue)
                #expect(words?.text == row["text"]?.stringValue)
            }
        }
    }

    /// A session that could not start is a problem in the list too: it does not sleep.
    @Test
    func aSessionThatDidNotStartHasTheSignOfAStop() {
        let sessions = TerminalSessions.empty.add(id: "a", environment: "Aiko", folder: "/work", name: "asks", now: 100)
        let row = SessionRows.of(sessions, "Aiko", live: { _ in LiveTerminal.notStarted }).first?.rows.first
        #expect(row.flatMap(SessionRows.sign) == .stopped)
        #expect(row.map(SessionRows.says) == Strings.terminalRowNotStarted)
    }

    // ---- checklist-keys ----

    @Test
    func everyStateOfAStepHasItsSign() {
        for row in Self.checklist["signs"]?.arrayValue ?? [] {
            let states: [String: ItemState] = ["Locked": .locked, "Open": .open, "Done": .done, "Skipped": .skipped]
            let state = states[row["state"]?.stringValue ?? ""]
            #expect(state != nil)
            #expect(state.flatMap(ChecklistKeys.signOf)?.rawValue == row["sign"]?.stringValue)
        }
    }

    @Test
    func everyStepHasOneKeyThatLeadsOn() {
        func pairs(_ node: JsonNode?) -> [KeyPair] {
            (node?.arrayValue ?? []).map { pair in
                KeyPair(pair.arrayValue?[0].stringValue ?? "", "", tone: KeyTone(rawValue: pair.arrayValue?[1].stringValue ?? "") ?? .normal)
            }
        }
        func seen(_ line: [KeyPair]) -> [String] {
            line.map { "\($0.key.replacingOccurrences(of: "Cmd+", with: "Ctrl+")) \($0.tone.rawValue)" }
        }

        for row in Self.checklist["line"]?.arrayValue ?? [] {
            #expect(seen(pairs(row["line"])) == seen(ChecklistKeys.line(pairs(row["answers"]))))
        }
    }

    @Test
    func theLineOfAFieldHasOnlyTheKeysThatActThere() {
        for row in Self.checklist["field"]?.arrayValue ?? [] {
            let line = (row["line"]?.arrayValue ?? []).map { KeyPair($0.stringValue ?? "", "") }
            let shown = ChecklistKeys.inField(line, empty: row["empty"]?.boolValue ?? false).map(\.key)
            #expect(shown == (row["shown"]?.arrayValue ?? []).map { $0.stringValue ?? "" })
        }
    }

    @Test
    func theWordsOfTheChecklistAreTheCases() {
        for row in Self.checklist["start"]?.arrayValue ?? [] {
            #expect(ChecklistKeys.start(office: row["office"]?.boolValue ?? false).verb == row["verb"]?.stringValue)
        }

        for row in Self.checklist["notes"]?.arrayValue ?? [] {
            let item = ChecklistItem.allCases.first { "\($0)".lowercased() == row["item"]?.stringValue?.lowercased() }
            #expect(item.map(ChecklistKeys.stepNote) == row["note"]?.stringValue)
        }

        for row in Self.checklist["verbs"]?.arrayValue ?? [] {
            #expect(ChecklistKeys.verb(row["words"]?.stringValue ?? "") == row["verb"]?.stringValue)
        }
    }

    @Test
    func theStepOfTheAccountsNamesWhoCanWaitAndWhoIsConnected() {
        func agents(_ node: JsonNode?) -> [AgentDescription] {
            (node?.arrayValue ?? []).compactMap { AgentCatalog.find($0.stringValue ?? "") }
        }

        let rows = Self.checklist["accounts"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let claude = row["claude"]?.boolValue ?? false
            #expect(
                ChecklistKeys.accountsNote(claudeSignedIn: claude, later: agents(row["later"])) == row["note"]?.stringValue)
            #expect(
                ChecklistKeys.accountsStatus(claudeSignedIn: claude, connected: agents(row["connected"]))
                    == row["status"]?.stringValue)
        }
    }

    // ---- the words and folders with no case file ----

    @Test(arguments: [
        (StringLanguage.russian, ["декабрь", "дек", "6 декабря", "16:20", "2 из 3", "отмечено 2 из 3"]),
        (StringLanguage.english, ["December", "Dec", "December 6", "4:20 PM", "2 of 3", "2 of 3 ticked"]),
    ])
    func datesAndProgressAreWrittenInTheLanguageOfTheWindow(_ language: StringLanguage, _ words: [String]) {
        Strings.$spoken.withValue(language) {
            #expect(DateWords.month(12) == words[0])
            #expect(DateWords.month("2026-12") == words[0])
            #expect(DateWords.month("later") == nil)
            #expect(DateWords.shortMonth(12) == words[1])
            #expect(DateWords.dayMonth(DateOnly(2026, 12, 6)) == words[2])
            #expect(DateWords.time(OfficeMoment(2026, 12, 6, 16, 20)) == words[3])
            let items = [true, false, true]
            #expect(ProgressWords.of(items) { $0 } == words[4])
            #expect(ProgressWords.ticked(items) { $0 } == words[5])
        }
    }

    @Test(arguments: [
        (#"D:\work"#, #"D:\work"#, true, false), (#"D:\work"#, #"D:\work\app"#, true, true),
        (#"D:\work\"#, "d:/WORK/app/src", true, true), (#"D:\work"#, #"D:\workshop"#, false, false), ("", #"D:\work"#, false, false),
        ("/Users/me/aiko/", "/users/me/aiko", true, false),
    ])
    func aFolderHoldsItselfAndWhatIsInside(_ folder: String, _ path: String, _ contains: Bool, _ below: Bool) {
        #expect(FolderPaths.contains(folder, path) == contains)
        #expect(FolderPaths.below(folder, path) == below)
    }

    private static func counts(_ row: JsonNode) -> SessionCounts {
        SessionCounts(
            working: int(row["working"]), waiting: int(row["waiting"]), done: int(row["done"]), stopped: int(row["stopped"]), firstWaiting: nil)
    }

    private static func int(_ node: JsonNode?) -> Int { Int(node?.int64Value ?? -1) }
}
