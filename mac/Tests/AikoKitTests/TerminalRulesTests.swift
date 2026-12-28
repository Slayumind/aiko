import Foundation
import Testing

@testable import AikoKit

/// The rules of the terminal window that came to the Mac before the window itself (D-425), from the
/// same case files as the Windows tests: notices, title-tabs, window-zoom, count-query, terminal-keys. The twins
/// of NoticesTests, WindowZoomTests, CountQueryTests, TerminalKeysTests, EnvironmentInitialTests and
/// CountFormTests.
struct TerminalRulesTests {
    private static func activity(_ name: String?) -> TerminalActivity? {
        name.flatMap { TerminalActivity(rawValue: $0.prefix(1).lowercased() + $0.dropFirst()) }
    }

    // ---- window-signal ----

    private static func rowState(_ name: String) -> RowState {
        switch name {
        case "working": .working
        case "waiting": .waiting
        case "done": .done
        case "read": .read
        case "asleep": .asleep
        default: .stopped
        }
    }

    private static func tone(_ name: String) -> LimitTone {
        switch name {
        case "normal": .normal
        case "caution": .caution
        case "critical": .critical
        default: .unknown
        }
    }

    private static func signal(_ name: String) -> WindowSignal {
        switch name {
        case "working": .working
        case "stopped": .stopped
        case "waiting": .waiting
        default: .quiet
        }
    }

    @Test
    func everyWindowSignalCaseGivesTheSameSignal() {
        for row in SpecCases.json("window-signal")["signals"]?.arrayValue ?? [] {
            let sessions = (row["sessions"]?.arrayValue ?? []).compactMap(\.stringValue).map(Self.rowState)
            #expect(WindowSignals.of(sessions) == Self.signal(row["signal"]?.stringValue ?? ""))
        }
    }

    @Test
    func everyCaseFindsTheSameStepOfTheLimit() {
        let steps: [String: LimitStep] = ["plain": .plain, "near": .near, "close": .close, "reached": .reached]
        for row in SpecCases.json("window-signal")["steps"]?.arrayValue ?? [] {
            let tone = Self.tone(row["tone"]?.stringValue ?? "")
            let percent = row["percent"]?.int64Value.map { Int($0) }
            #expect(
                WindowSignals.step(tone, percent: percent, office: row["office"]?.boolValue ?? false)
                    == steps[row["step"]?.stringValue ?? ""],
                "\(row["name"]?.stringValue ?? "")")
        }
    }

    // ---- notices ----

    @Test
    func everySoundCaseSoundsTheSameWay() {
        for row in SpecCases.json("notices")["sounds"]?.arrayValue ?? [] {
            let sound = !(row["soundOff"]?.boolValue ?? false)
            let sign = Notices.soundOf(
                Self.activity(row["before"]?.stringValue),
                Self.activity(row["now"]?.stringValue)!,
                sound: sound,
                inFocus: row["inFocus"]?.boolValue ?? false,
                open: row["open"]?.boolValue ?? false)
            #expect(sign?.rawValue == row["sound"]?.stringValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func ofManySoundsAtOnceTheMostImportantPlays() {
        for row in SpecCases.json("notices")["loudest"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let signs = (parts[0].arrayValue ?? []).map { $0.stringValue.flatMap(StateSign.init(rawValue:)) }
            #expect(Notices.loudest(signs)?.rawValue == parts[1].stringValue)
        }
    }

    /// Chips and the island draw the marks the most important first: / ? ~, then * works (D-584,
    /// D-587).
    @Test
    func marksGoRedThenYellowThenGreenThenWorking() {
        let all = SessionCounts(working: 1, waiting: 1, done: 1, stopped: 1, firstWaiting: nil)
        #expect(all.marks.map(\.sign) == [.stopped, .asksYou, .yourTurn, .working])
    }

    @Test
    func everyCountCaseCountsAndSignsTheSameWay() {
        for row in SpecCases.json("notices")["counts"]?.arrayValue ?? [] {
            let terminals = (row["activities"]?.arrayValue ?? []).enumerated().map { index, item in
                (id: "\(index)", activity: Self.activity(item.stringValue)!)
            }
            let counts = SessionCounts.of(terminals)
            let first = row["firstWaiting"]?.int64Value.map { "\($0)" }

            #expect(counts == SessionCounts(
                working: Int(row["working"]?.int64Value ?? -1),
                waiting: Int(row["waiting"]?.int64Value ?? -1),
                done: Int(row["done"]?.int64Value ?? -1),
                stopped: Int(row["stopped"]?.int64Value ?? -1),
                firstWaiting: first))
            #expect(counts.badge.kind.rawValue == row["badge"]?.stringValue?.lowercased())
            #expect(counts.badge.text == row["text"]?.stringValue)
        }
    }

    @Test
    func everyStopCaseIsNewsTheSameWay() {
        for row in SpecCases.json("notices")["stops"]?.arrayValue ?? [] {
            #expect(SessionCounts.stoppedIsNews(
                stoppedAt: row["stoppedAt"]?.int64Value ?? 0, seenAt: row["seenAt"]?.int64Value ?? 0)
                == row["news"]?.boolValue)
        }
    }

    @Test
    func noSessionLeavesNothingToShow() {
        #expect(SessionCounts.none.isEmpty)
        #expect(SessionCounts.none.badge == .none)
    }

    // ---- window-zoom ----

    @Test
    func theStepsAndTheDefaultAreTheCases() {
        let cases = SpecCases.json("window-zoom")
        #expect(WindowZoom.steps == (cases["steps"]?.arrayValue ?? []).compactMap { $0.int64Value.map(Int.init) })
        #expect(WindowZoom.read(0) == Int(cases["default"]?.int64Value ?? 0))
    }

    @Test
    func everyZoomCaseGivesTheSameStepAndFont() {
        let cases = SpecCases.json("window-zoom")
        for row in cases["moves"]?.arrayValue ?? [] {
            let from = Int(row["from"]?.int64Value ?? 0)
            #expect(WindowZoom.larger(from) == Int(row["larger"]?.int64Value ?? 0))
            #expect(WindowZoom.smaller(from) == Int(row["smaller"]?.int64Value ?? 0))
        }

        for row in cases["read"]?.arrayValue ?? [] {
            #expect(WindowZoom.read(Int(row["stored"]?.int64Value ?? 0)) == Int(row["zoom"]?.int64Value ?? 0))
        }

        for row in cases["terminalPoints"]?.arrayValue ?? [] {
            #expect(WindowZoom.terminalPoints(Int(row["zoom"]?.int64Value ?? 0)) == Int(row["points"]?.int64Value ?? 0))
        }
    }

    // ---- count-query ----

    @Test
    func theQueryCarriesOnlyWhatPrivacyLists() {
        for row in SpecCases.json("count-query")["rows"]?.arrayValue ?? [] {
            let query = CountQuery.query(
                version: row["version"]?.stringValue ?? "",
                system: row["system"]?.stringValue ?? "",
                day: row["day"]?.stringValue,
                persona: row["persona"]?.boolValue ?? false,
                firstOfWeek: row["week"]?.boolValue ?? false,
                firstOfMonth: row["month"]?.boolValue ?? false)
            #expect(query == row["query"]?.stringValue)
        }
    }

    @Test
    func thePrivacyPageSaysWhatGoesWithTheTwoSwitchesAsTheyAre() {
        let rows = SpecCases.json("count-query")["sentNow"]?.arrayValue ?? []
        #expect(rows.count == 4)
        for row in rows {
            let line = CountQuery.sentNow(
                updates: row["updates"]?.boolValue ?? false, stats: row["stats"]?.boolValue ?? false)
            #expect(line == row["line"]?.stringValue.map { Strings.get($0) })
        }
    }

    // ---- terminal-keys ----

    @Test
    func everyKeyOfTheTableDoesWhatTheRowSays() {
        for row in SpecCases.json("terminal-keys")["keys"]?.arrayValue ?? [] {
            let state = row["state"]
            func flag(_ name: String) -> Bool { state?[name]?.boolValue ?? false }

            let action = TerminalKeys.action(
                row["key"]?.stringValue ?? "",
                shift: row["shift"]?.boolValue ?? false,
                TerminalKeyState(
                    settingsOpen: flag("settingsOpen"),
                    claudeSession: flag("claudeSession"),
                    inTerminal: flag("inTerminal"),
                    hasSelection: flag("hasSelection"),
                    inOffice: flag("inOffice"),
                    fullScreen: flag("fullScreen")))
            let expected = row["action"]?.stringValue ?? ""
            #expect(action.rawValue == expected.prefix(1).lowercased() + expected.dropFirst(), "\(row["key"]?.stringValue ?? "")")
        }
    }

    @Test
    func everyPlainKeyOfTheTableDoesWhatTheRowSays() {
        for row in SpecCases.json("terminal-keys")["plain"]?.arrayValue ?? [] {
            let state = row["state"]
            func flag(_ name: String) -> Bool { state?[name]?.boolValue ?? false }

            let action = TerminalKeys.plain(
                row["key"]?.stringValue ?? "",
                TerminalKeyState(
                    settingsOpen: flag("settingsOpen"),
                    claudeSession: flag("claudeSession"),
                    inTerminal: flag("inTerminal"),
                    hasSelection: flag("hasSelection"),
                    agentsKey: flag("agentsKey"),
                    fullScreen: flag("fullScreen")))
            let expected = row["action"]?.stringValue ?? ""
            #expect(action.rawValue == expected.prefix(1).lowercased() + expected.dropFirst(), "\(row["key"]?.stringValue ?? "")")
        }
    }

    // ---- the letter of an environment and the form of a word ----

    @Test(arguments: [("Aiko", "A"), ("work · Kodiaks", "W"), ("  личное", "Л"), ("2nd", "2"), ("· ·", ""), ("", "")])
    func anEnvironmentShowsItsFirstLetter(_ name: String, _ letter: String) {
        #expect(EnvironmentInitial.of(name) == letter)
    }

    @Test(arguments: [
        (Int64(1), CountForm.one), (21, .one), (101, .one), (2, .few), (24, .few), (5, .many),
        (11, .many), (12, .many), (14, .many), (111, .many), (212, .many), (0, .many),
    ])
    func theLastDigitsChooseTheForm(_ count: Int64, _ form: CountForm) {
        #expect(CountForm.of(count) == form)
    }

    // ---- shell-ask ----

    @Test
    func everyShellAskCaseReadsTheSameWay() {
        let cases = SpecCases.json("shell-ask")
        for row in cases["requests"]?.arrayValue ?? [] {
            #expect(ShellAsk.isRequest(row["text"]?.stringValue ?? "") == row["request"]?.boolValue, "\(row["text"]?.stringValue ?? "")")
        }

        for row in cases["commands"]?.arrayValue ?? [] {
            #expect(ShellAsk.commandIn(row["answer"]?.stringValue ?? "") == row["command"]?.stringValue)
        }

        for row in cases["wraps"]?.arrayValue ?? [] {
            #expect(ShellAsk.wrap(row["text"]?.stringValue ?? "", width: Int(row["width"]?.int64Value ?? 0))
                == (row["lines"]?.arrayValue ?? []).compactMap(\.stringValue))
        }

        for row in cases["links"]?.arrayValue ?? [] {
            #expect(ShellLink.at(row["line"]?.stringValue ?? "", column: Int(row["column"]?.int64Value ?? 0))
                == row["link"]?.stringValue, "\(row["line"]?.stringValue ?? "")")
        }

        for row in cases["folderNames"]?.arrayValue ?? [] {
            #expect(ShellAsk.folderName(row["folder"]?.stringValue ?? "") == row["name"]?.stringValue)
        }
    }

    @Test
    func anExplanationTakesTheEndOfALongOutput() {
        let output = String(repeating: "a", count: ShellAsk.mostOutput) + "THE ERROR"
        let question = ShellAsk.explain(shell: "zsh", command: "make", exitCode: 2, output: output, language: "Russian")

        #expect(question.contains("THE ERROR"))
        #expect(question.contains("Exit code: 2"))
        #expect(question.contains("zsh on macOS"))
        #expect(question.contains("In Russian"))
    }

    @Test
    func aSuggestionAsksWithoutTheMarkOfARequest() {
        let question = ShellAsk.suggest(shell: "zsh", folder: "/Users/me/work", request: "# find big files")

        #expect(question.contains("that does this: find big files"))
        #expect(question.contains("(work)"))
        #expect(!question.contains("Users"))
    }

    // ---- release-notes ----

    @Test
    func everyNotesCaseGivesTheSameTitlesInBothLanguages() {
        let cases = SpecCases.json("release-notes")
        #expect(ReleaseNotes.mostTitles == Int(cases["most"]?.int64Value ?? 0))

        func strings(_ node: JsonNode?) -> [String] { (node?.arrayValue ?? []).compactMap(\.stringValue) }
        for row in cases["titles"]?.arrayValue ?? [] {
            let notes = row["notes"]?.stringValue ?? ""
            #expect(ReleaseNotes.titles(notes, russian: false) == strings(row["english"]))
            #expect(ReleaseNotes.titles(notes, russian: true) == strings(row["russian"]))
        }

        for row in cases["json"]?.arrayValue ?? [] {
            #expect(ReleaseNotes.fromGitHubJson(row["answer"]?.stringValue ?? "", russian: row["russian"]?.boolValue ?? false)
                == strings(row["titles"]))
        }
    }

    @Test
    func whileSomebodyWaitsTheNumberTakesTheTrayIcon() {
        for row in SpecCases.json("notices")["tray"]?["rows"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let kind = BadgeKind(rawValue: (parts[0].stringValue ?? "").lowercased()) ?? .none
            let badge = SessionBadge(kind: kind, count: Int(parts[1].int64Value ?? 0))
            #expect(badge.text == parts[2].stringValue)
            #expect(badge.fillsIcon == parts[3].boolValue)
        }
    }
}
