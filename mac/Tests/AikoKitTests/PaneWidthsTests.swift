import Foundation
import Testing

@testable import AikoKit

/// The width of a side panel (D-560), by the rows of spec/cases/pane-widths: the width shown, where
/// a drag ends, the pair of Cmd+B in the keys line and the widths in terminal.json. The twin of
/// PaneWidthsTests.cs.
struct PaneWidthsTests {
    private static var cases: JsonObject { SpecCases.json("pane-widths") }

    private static func pane(_ name: String?) -> Pane? {
        Pane.allCases.first { String(describing: $0).lowercased() == name?.lowercased() }
    }

    @Test
    func theLimitsAreTheOnesOfTheCases() {
        #expect(PaneWidths.min == Self.cases["min"]?.doubleValue)
        #expect(PaneWidths.maxShare == Self.cases["maxShare"]?.doubleValue)
        #expect(PaneWidths.foldBelow == Self.cases["foldBelow"]?.doubleValue)
        let defaults = Self.cases["defaults"]?.arrayValue ?? []
        #expect(defaults.count == Pane.allCases.count)
        for row in defaults {
            let parts = row.arrayValue ?? []
            let pane = Self.pane(parts[0].stringValue) ?? .sessions
            #expect(PaneWidths.key(pane) == parts[1].stringValue)
            #expect(PaneWidths.defaultWidth(pane) == parts[2].doubleValue)
        }
    }

    @Test
    func everyPanelShowsTheWidthOfTheCases() {
        for row in Self.cases["shown"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let pane = Self.pane(parts[0].stringValue) ?? .sessions
            let shown = PaneWidths.shown(pane, saved: parts[1].doubleValue, window: parts[2].doubleValue ?? 0)
            #expect(shown == parts[3].doubleValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func everyDragEndsAsTheCasesSay() {
        for row in Self.cases["dropped"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let drop = PaneWidths.dropped(parts[0].doubleValue ?? 0, window: parts[1].doubleValue ?? 0)
            #expect(drop == PaneDrop(folded: parts[2].boolValue == true, width: parts[3].doubleValue ?? -1), "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func cmdBStandsWhereTheCasesSay() {
        for row in Self.cases["toggle"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let keys = (parts[0].arrayValue ?? []).map { KeyPair($0.stringValue ?? "", "") }
            let line = PaneWidths.withToggle(keys, folded: parts[1].boolValue == true)
            let expected = parts[2].arrayValue ?? []
            #expect(line.count == expected.count, "\(row.toJsonString(escaping: .relaxed))")
            for (pair, want) in zip(line, expected) {
                let wanted = want.arrayValue ?? []
                if let verb = wanted[1].stringValue {
                    #expect(pair.key == "Cmd+B")
                    #expect(pair.verb == (verb == "Fold" ? Strings.keysFold : Strings.keysUnfold))
                } else {
                    #expect(pair.key.replacingOccurrences(of: "Cmd+", with: "Ctrl+") == wanted[0].stringValue)
                }
            }
        }
    }

    @Test
    func theFileKeepsTheWidthsOfTheCases() {
        for row in Self.cases["file"]?.arrayValue ?? [] {
            let sessions = TerminalSessions.fromJson(row["json"]?.stringValue)
            var expected: [String: Double] = [:]
            for member in row["panes"]?.objectValue?.members ?? [] {
                expected[member.key] = member.value.doubleValue
            }
            #expect(sessions.panes == expected, "\(row["name"]?.stringValue ?? "")")
            // The trip through the file keeps them.
            #expect(TerminalSessions.fromJson(sessions.toJson()).panes == sessions.panes)
        }
    }

    @Test
    func aDraggedWidthIsKeptWholeAndABadOneChangesNothing() {
        let sessions = TerminalSessions.empty.withPane(.dashboard, 360.5)
        #expect(sessions.paneWidth(.dashboard) == 361)
        #expect(sessions.paneWidth(.plan) == nil)
        #expect(sessions.withPane(.plan, .nan) == sessions)
        #expect(sessions.withPane(.plan, 0) == sessions)
    }
}
