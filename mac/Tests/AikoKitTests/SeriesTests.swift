import Foundation
import Testing

@testable import AikoKit

/// The shared parts of the screens of the series, by the rows of spec/cases/series: the state
/// signs, the steps of brightness, the divisions of a flat bar and the hold that confirms. The twin
/// of SeriesTests.cs.
struct SeriesTests {
    private static var cases: JsonObject { SpecCases.json("series") }

    @Test
    func everySignHasTheTextToneAndCountOfTheCases() {
        let rows = Self.cases["signs"]?.arrayValue ?? []

        #expect(rows.count == StateSign.allCases.count)
        for row in rows {
            let sign = StateSign(rawValue: row["sign"]?.stringValue ?? "")
            #expect(sign.map(StateSigns.text) == row["text"]?.stringValue)
            #expect(sign.map(StateSigns.inRow) == row["row"]?.stringValue)
            #expect(sign.map(StateSigns.tone)?.rawValue == row["tone"]?.stringValue)
            #expect(sign.map(StateSigns.needsYou) == row["counted"]?.boolValue)
            #expect(!(sign.map(StateSigns.word) ?? "").isEmpty)
        }
    }

    /// No two states look alike (D-571): one character each, never the same, so «[x]» is only done.
    @Test
    func everySignIsOneCharacterOfItsOwn() {
        let texts = StateSign.allCases.map(StateSigns.text)

        #expect(texts.allSatisfy { $0.count == 1 })
        #expect(Set(texts).count == texts.count)
    }

    @Test
    func everySessionRowGetsTheSignOfTheCases() {
        let states: [RowState] = [.working, .waiting, .done, .read, .asleep, .stopped]
        for row in Self.cases["rows"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let state = states.first { String(describing: $0) == parts[0].stringValue }
            #expect(state.flatMap(StateSigns.of)?.rawValue == parts[1].stringValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    /// A card or a release with an open session shows what the session does, seen or not (D-578).
    @Test
    func everyOpenSessionGetsTheSignOfTheCases() {
        let rows = Self.cases["session"]?.arrayValue ?? []

        #expect(!rows.isEmpty)
        for row in rows {
            let parts = row.arrayValue ?? []
            let activity = parts[0].stringValue.flatMap { TerminalActivity(rawValue: $0.lowercased()) }
            #expect(StateSigns.ofSession(activity).rawValue == parts[1].stringValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    /// The signs that need the person stand in one order everywhere (D-584).
    @Test
    func everySetOfSignsStandsInTheOrderOfTheCases() {
        let rows = Self.cases["importance"]?.arrayValue ?? []

        #expect(!rows.isEmpty)
        for row in rows {
            let parts = (row.arrayValue ?? []).map { ($0.arrayValue ?? []).compactMap(\.stringValue) }
            let signs = parts[0].compactMap(StateSign.init(rawValue:))
            #expect(StateSigns.byImportance(signs).map(\.rawValue) == parts[1])
        }
    }

    @Test
    func everyCardAndReleaseTakesTheSignOfTheCases() {
        let rows = Self.cases["work"]?.arrayValue ?? []

        #expect(!rows.isEmpty)
        for row in rows {
            let parts = row.arrayValue ?? []
            let session = parts[2].stringValue.flatMap(StateSign.init(rawValue:))
            let sign = StateSigns.ofWork(done: parts[0].boolValue ?? false, blocked: parts[1].boolValue ?? false, session: session)
            #expect(sign.rawValue == parts[3].stringValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func everyProgressTakesTheStepOfTheCases() {
        for row in Self.cases["steps"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(StepBars.level(parts[0].doubleValue ?? -1) == Int(parts[1].int64Value ?? -1), "\(row.toJsonString(escaping: .relaxed))")
        }

        for row in Self.cases["counted"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let level = StepBars.level(done: Int(parts[0].int64Value ?? 0), total: Int(parts[1].int64Value ?? 0))
            #expect(level == Int(parts[2].int64Value ?? -1), "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test(arguments: [(0, 0), (1, 25), (2, 50), (3, 75), (4, 100)])
    func aStepIsAQuarter(level: Int, percent: Int) {
        #expect(StepBars.percent(level) == percent)
    }

    @Test
    func everyColumnIsDividedAsTheCases() {
        for row in Self.cases["bars"]?.arrayValue ?? [] {
            let items = (row["items"]?.arrayValue ?? []).map { item -> BarItem in
                let parts = item.arrayValue ?? []
                return BarItem(parts[0].stringValue ?? "", parts[1].doubleValue ?? 0)
            }
            let blocks = StepBars.layout(items, free: Int(row["free"]?.int64Value ?? 0))

            let expected = (row["blocks"]?.arrayValue ?? []).map { block -> String in
                let parts = block.arrayValue ?? []
                return "\(parts[0].stringValue ?? "free") \(parts[1].int64Value ?? 0) \(parts[2].int64Value ?? 0)"
            }
            #expect(blocks.map { "\($0.group ?? "free") \($0.width) \($0.level)" } == expected, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func thirtyItemsAreThirtyDivisionsOfOneItemEach() {
        let items = (0..<30).map { BarItem($0 % 2 == 0 ? "A" : "B", 1) }

        let blocks = StepBars.layout(items)

        #expect(blocks.count == 30)
        #expect(blocks.enumerated().allSatisfy { $0.element.items == [$0.offset] && $0.element.width == 1 })
    }

    @Test
    func everyHoldEndsAsTheCases() {
        for row in Self.cases["hold"]?.arrayValue ?? [] {
            let start = Date(timeIntervalSince1970: 0)
            var now = start
            let hold = HoldToConfirm { now }
            for step in row["events"]?.arrayValue ?? [] {
                let parts = step.arrayValue ?? []
                now = start.addingTimeInterval(parts[1].doubleValue ?? 0)
                switch parts[0].stringValue {
                case "press": hold.press()
                case "release": hold.release()
                default: hold.tick()
                }
            }

            let name = row["name"]?.stringValue ?? ""
            #expect(abs(hold.progress - (row["progress"]?.doubleValue ?? -1)) < 1e-9, "\(name): \(hold.progress)")
            #expect(hold.confirmed == row["confirmed"]?.boolValue, "\(name)")
        }
    }

    @Test
    func theKeyOfAConfirmedHoldIsSpentAsTheCases() {
        let rows = Self.cases["spent"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            var hold = SpentHold()
            var taken: [Bool] = []
            for step in row["events"]?.arrayValue ?? [] {
                let parts = step.arrayValue ?? []
                switch parts[0].stringValue {
                case "confirm":
                    hold.confirm(keyDown: parts[1].boolValue == true)
                    taken.append(false)
                case "up":
                    hold.up()
                    taken.append(false)
                default:
                    taken.append(hold.down(isRepeat: parts[0].stringValue == "repeat"))
                }
            }

            #expect(taken == (row["taken"]?.arrayValue ?? []).map { $0.boolValue == true }, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func aHoldConfirmsOnce() {
        var now = Date(timeIntervalSince1970: 0)
        let hold = HoldToConfirm { now }
        hold.press()
        now = now.addingTimeInterval(HoldToConfirm.length)

        #expect(hold.tick())
        #expect(!hold.tick())
        #expect(!hold.holding)
    }

    @Test
    func aClosedPairSaysHowMuchIsLeftAndAHeldOneIsRed() {
        let closed = KeyPairs.closed("D", "done", left: 4)
        let held = KeyPairs.holdToDelete

        #expect(closed.tone == .closed)
        #expect(closed.verb.contains("4"))
        #expect(closed.verb.hasPrefix("done"))
        #expect(held.tone == .danger)
        #expect(held.holds)
        #expect(held.key.hasPrefix("Space"))
        #expect(KeyPairs.delete.tone == .danger)
        #expect(!KeyPairs.delete.holds)
    }
}
