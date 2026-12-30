import Foundation
import Testing

@testable import AikoKit

/// Voice input read from spec/cases, the same tables the xUnit tests read.
struct VoiceCaseTests {
    @Test
    func everyPressAndCueLeadsWhereTheTableSays() {
        for row in SpecCases.json("voice-input")["next"]?.arrayValue ?? [] {
            guard let from = Self.state(row["from"]), let to = Self.state(row["to"]),
                  let cue = row["cue"]?.stringValue.flatMap(VoiceCue.init(rawValue:)),
                  let ready = row["ready"]?.stringValue.flatMap(VoiceReadiness.init(rawValue:)) else {
                Issue.record("unreadable row in voice-input")
                continue
            }

            #expect(VoiceInput.next(from, cue, ready) == to, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func everyPhaseShowsTheLineAndButtonOfTheTable() {
        for row in SpecCases.json("voice-input")["lines"]?.arrayValue ?? [] {
            guard let phase = row["phase"]?.stringValue.flatMap(VoicePhase.init(rawValue:)),
                  let engine = row["engine"]?.stringValue.flatMap(VoiceEngine.init(rawValue:)),
                  let word = row["word"]?.stringValue.flatMap(VoiceWord.init(rawValue:)),
                  let button = row["button"]?.stringValue.flatMap(VoiceButton.init(rawValue:)) else {
                Issue.record("unreadable row in voice-input")
                continue
            }

            let expected = VoiceLine(
                word,
                row["time"]?.stringValue,
                row["where"]?.stringValue.flatMap(VoiceEngine.init(rawValue:)),
                row["cancel"]?.boolValue ?? false,
                button,
                row["wave"]?.boolValue ?? false)
            let line = VoiceInput.line(VoiceState(phase, .none), listened: row["seconds"]?.doubleValue ?? 0, engine: engine)

            #expect(line == expected)
        }
    }

    @Test
    func aRefusalOfOpenAIReadsAsTheTableSays() {
        for row in SpecCases.json("voice-input")["cloudCue"]?.arrayValue ?? [] {
            guard let cue = row["cue"]?.stringValue.flatMap(VoiceCue.init(rawValue:)) else {
                Issue.record("unreadable row in voice-input")
                continue
            }

            let status = row["status"]?.int64Value.map { Int($0) }
            #expect(VoiceInput.cloudCue(code: row["code"]?.stringValue, status: status) == cue, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func onlyEscAndALostMicDropTheWords() {
        for row in SpecCases.json("voice-input")["keepsText"]?.arrayValue ?? [] {
            guard let cue = row["cue"]?.stringValue.flatMap(VoiceCue.init(rawValue:)) else {
                Issue.record("unreadable row in voice-input")
                continue
            }

            #expect(VoiceInput.keepsText(cue) == (row["keeps"]?.boolValue ?? false), "\(cue)")
        }
    }

    @Test
    func theClockCountsMinutesAndSeconds() {
        for row in SpecCases.json("voice-input")["clock"]?.arrayValue ?? [] {
            #expect(VoiceInput.clock(row["seconds"]?.doubleValue ?? 0) == row["text"]?.stringValue)
        }
    }

    @Test
    func dictatedWordsGoWhereTheCaretStood() {
        for row in SpecCases.json("dictation")["placed"]?.arrayValue ?? [] {
            let name = row["name"]?.stringValue ?? ""
            let parts = DictationText.around(row["field"]?.stringValue ?? "", caret: Int(row["caret"]?.int64Value ?? 0))
            let placed = DictationText.placed(before: parts.before, words: row["words"]?.stringValue ?? "", after: parts.after)
            #expect(placed.text == row["text"]?.stringValue, "\(name)")
            #expect(placed.caret == Int(row["resultCaret"]?.int64Value ?? -1), "\(name): caret")
        }
    }

    @Test
    func confirmedWordsGrowAndNeverChange() {
        for row in SpecCases.json("dictation")["phrases"]?.arrayValue ?? [] {
            let phrases = DictationText.phrases(done: row["done"]?.stringValue ?? "", reading: row["reading"]?.stringValue ?? "")
            #expect(phrases.confirmedText == row["confirmed"]?.stringValue)
            #expect(phrases.tailText == row["tail"]?.stringValue)
        }

        for run in SpecCases.json("dictation")["runs"]?.arrayValue ?? [] {
            let name = run["name"]?.stringValue ?? ""
            let passes = (run["passes"]?.arrayValue ?? []).compactMap(\.stringValue)
            let steps = run["steps"]?.arrayValue ?? []
            #expect(passes.count == steps.count, "\(name)")

            var text = DictationText.empty
            for (index, pass) in passes.enumerated() where index < steps.count {
                // What was confirmed stays as it was: the next pass only adds after it.
                let before = text.confirmedText
                text = text.pass(pass)
                #expect(text.confirmedText.hasPrefix(before), "\(name), pass \(index + 1) changed confirmed words")
                #expect(text.confirmedText == steps[index]["confirmed"]?.stringValue, "\(name), pass \(index + 1)")
                #expect(text.tailText == steps[index]["tail"]?.stringValue, "\(name), pass \(index + 1)")
            }

            if let final = run["final"]?.stringValue {
                text = text.final(final)
                #expect(text.tailText == "")
            }

            #expect(text.text == run["text"]?.stringValue, "\(name)")
        }
    }

    @Test
    func theHintNamesTheFolderBranchAndFiles() {
        let cases = SpecCases.json("voice-hint")
        for row in cases["hints"]?.arrayValue ?? [] {
            let hint = VoiceHint.build(
                folder: row["folder"]?.stringValue,
                branch: row["branch"]?.stringValue,
                files: (row["files"]?.arrayValue ?? []).compactMap(\.stringValue),
                language: row["language"]?.stringValue,
                maxLength: Int(row["max"]?.int64Value ?? 0))

            #expect(hint == row["hint"]?.stringValue, "\(row["name"]?.stringValue ?? "")")
        }

        for row in cases["keywords"]?.arrayValue ?? [] {
            #expect(VoiceHint.keywords(row["hint"]?.stringValue ?? "") == (row["keywords"]?.arrayValue ?? []).compactMap(\.stringValue),
                    "\(row["name"]?.stringValue ?? "")")
        }

        for row in cases["echoes"]?.arrayValue ?? [] {
            #expect(VoiceHint.isEcho(row["phrase"]?.stringValue ?? "", hint: row["hint"]?.stringValue ?? "") == row["echo"]?.boolValue,
                    "\(row["name"]?.stringValue ?? "")")
        }

        for row in cases["unechoed"]?.arrayValue ?? [] {
            let name = row["name"]?.stringValue ?? ""
            let result = VoiceHint.withoutEcho(row["phrase"]?.stringValue ?? "", hint: row["hint"]?.stringValue ?? "")
            #expect(result.text == row["text"]?.stringValue, "\(name)")
            #expect(Int64(result.dropped.count) == row["dropped"]?.int64Value, "\(name)")
            #expect(result.dropped.first.map { Int64($0.inHint) } == row["inHint"]?.int64Value, "\(name)")
        }

        for row in cases["branches"]?.arrayValue ?? [] {
            #expect(VoiceHint.branch(row["head"]?.stringValue) == row["branch"]?.stringValue)
        }

        for row in cases["gitFolders"]?.arrayValue ?? [] {
            #expect(VoiceHint.gitFolder(row["file"]?.stringValue) == row["folder"]?.stringValue)
        }

        for row in cases["languages"]?.arrayValue ?? [] {
            guard let setting = row["setting"]?.stringValue.flatMap(AikoLanguage.init(rawValue:)) else {
                Issue.record("unreadable row in voice-hint")
                continue
            }

            #expect(VoiceHint.language(setting, systemLanguage: row["system"]?.stringValue ?? "") == row["language"]?.stringValue)
        }
    }

    @Test
    func theModelAndTheKeyFollowTheTable() {
        let cases = SpecCases.json("voice-model")
        let local = (cases["local"]?.arrayValue ?? []).map { row in
            SpeechModel(
                id: row["id"]?.stringValue ?? "", title: row["title"]?.stringValue ?? "", fileName: row["file"]?.stringValue ?? "",
                url: row["url"]?.stringValue, bytes: row["bytes"]?.int64Value ?? 0, sha256: row["sha256"]?.stringValue ?? "")
        }
        #expect(local == VoiceModel.local)
        for row in cases["chosen"]?.arrayValue ?? [] {
            #expect(VoiceModel.chosen(row["setting"]?.stringValue).id == row["id"]?.stringValue)
        }

        #expect(cases["cloudModel"]?.stringValue == VoiceModel.cloudModel)
        #expect((cases["cloudLanguages"]?.arrayValue ?? []).compactMap(\.stringValue) == VoiceModel.cloudLanguages)

        for row in cases["megabytes"]?.arrayValue ?? [] {
            #expect(VoiceModel.megabytes(row["bytes"]?.int64Value ?? 0) == row["megabytes"]?.int64Value)
        }

        for row in cases["readiness"]?.arrayValue ?? [] {
            guard let engine = row["engine"]?.stringValue.flatMap(VoiceEngine.init(rawValue:)),
                  let ready = row["ready"]?.stringValue.flatMap(VoiceReadiness.init(rawValue:)) else {
                Issue.record("unreadable row in voice-model")
                continue
            }

            let model = VoiceModel.chosen(row["model"]?.stringValue)
            #expect(VoiceModel.readiness(
                engine, model: model, modelBytes: row["modelBytes"]?.int64Value, keyStored: row["keyStored"]?.boolValue ?? false) == ready)
        }

        for row in cases["keys"]?.arrayValue ?? [] {
            let key = VoiceModel.cleanKey(row["pasted"]?.stringValue)
            #expect(key == row["key"]?.stringValue)
            #expect(key.map(VoiceModel.maskKey) == row["mask"]?.stringValue)
        }
    }

    /// Both builds take the model inside Aiko by this list, so the core must name the same file.
    @Test
    func theModelInsideAikoIsTheFileTheBuildsFetch() throws {
        let list = SpecCases.repository().appendingPathComponent("native/tinyasr/release.sha256")
        let release = try String(contentsOf: list, encoding: .utf8).split(whereSeparator: \.isNewline).map(String.init)
        for model in VoiceModel.local where model.inside {
            #expect(release.contains("\(model.sha256)  \(model.fileName)"))
        }
        #expect(VoiceModel.default.inside)
    }

    @Test
    func anEventOfTheHookNamesAFileForTheHint() {
        for row in SpecCases.json("voice-hint")["touches"]?.arrayValue ?? [] {
            guard let kind = row["event"]?["kind"]?.stringValue.flatMap(TerminalEventKind.init(rawValue:)) else {
                Issue.record("unreadable row in voice-hint")
                continue
            }

            let touch = FileTouch.from(TerminalEvent(kind: kind, detail: row["event"]?["detail"]?.stringValue ?? "", at: 0))
            let wanted = row["touch"]?["path"]?.stringValue.map {
                FileTouch(kind: row["touch"]?["kind"]?.stringValue == "edit" ? .edit : .read, path: $0)
            }
            #expect(touch == wanted, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func aSessionKeepsItsNewestFilesUntilItIsClosed() {
        var files = SessionFiles()
        for number in 1...70 {
            files.add("one", TerminalEvent(kind: .reading, detail: "File\(number).cs", at: 0))
        }
        files.add("two", TerminalEvent(kind: .editing, detail: "Lantern.cs", at: 0))
        files.add("two", TerminalEvent(kind: .running, detail: "dotnet test", at: 0))

        #expect(files.of("one").first == "File70.cs")
        #expect(files.of("one").count == 60)
        #expect(files.of("two") == ["Lantern.cs"])
        files.forget("two")
        #expect(files.of("two").isEmpty)
    }

    @Test
    func aDictatedMessageIsToldAboutWhileItsMarkIsFresh() {
        let cases = SpecCases.json("dictated-mark")
        let now = Date(timeIntervalSince1970: Double(cases["now"]?.int64Value ?? 0) / 1000)
        #expect(Double(cases["keptMinutes"]?.int64Value ?? 0) * 60 == DictatedMark.kept)
        #expect(cases["written"]?.stringValue == DictatedMark.toJson(now))
        for row in cases["rows"]?.arrayValue ?? [] {
            let said = DictatedMark.said(row["file"]?.stringValue, now)
            #expect(said == (row["said"]?.boolValue == true ? DictatedMark.context : nil), "\(row["name"]?.stringValue ?? "")")
        }
    }

    /// The files of a conversation for the hint, from spec/cases/voice-hint.
    @Test
    func theHintTakesTheFilesAConversationReadOrChanged() {
        for row in SpecCases.json("voice-hint")["files"]?.arrayValue ?? [] {
            var items: [FileTouch] = []
            for step in row["steps"]?.arrayValue ?? [] {
                let kind: TouchKind = switch step["kind"]?.stringValue {
                case "read": .read
                case "edit": .edit
                default: .other
                }
                items.append(FileTouch(
                    kind: kind, path: step["subject"]?.stringValue ?? "", hidden: step["hidden"]?.boolValue ?? false))
            }
            let files = (row["files"]?.arrayValue ?? []).compactMap(\.stringValue)
            #expect(VoiceHint.files(items) == files, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func aRecordingFinishesByItselfAtTheLongest() {
        let cases = SpecCases.json("voice-input")
        #expect(Int(VoiceInput.longest) == Int(cases["longest"]?.int64Value ?? 0))
        let rows = cases["tooLong"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            guard let phase = row["phase"]?.stringValue.flatMap(VoicePhase.init(rawValue:)) else {
                Issue.record("unreadable row in tooLong")
                continue
            }
            #expect(VoiceInput.tooLong(VoiceState(phase, .none), listened: row["seconds"]?.doubleValue ?? 0)
                == row["ends"]?.boolValue)
        }
    }

    private static func state(_ node: JsonNode?) -> VoiceState? {
        guard let pair = node?.arrayValue, pair.count == 2,
              let phase = pair[0].stringValue.flatMap(VoicePhase.init(rawValue:)),
              let notice = pair[1].stringValue.flatMap(VoiceNotice.init(rawValue:)) else { return nil }
        return VoiceState(phase, notice)
    }
}
