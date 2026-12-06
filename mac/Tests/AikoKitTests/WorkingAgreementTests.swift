import Foundation
import Testing

@testable import AikoKit

/// The working agreement: a hook of the persona plugin at the start of a session, with the text
/// as a resource of AikoKit. The twin of WorkingAgreementTests.cs.
struct WorkingAgreementTests {
    static let bridge = #"C:\Users\Саша Иванов\AppData\Local\Slayumind.Aiko\current\Aiko.Bridge.exe"#

    private func args(_ hook: JsonNode?) -> [String] {
        hook?["args"]?.arrayValue?.compactMap(\.stringValue) ?? []
    }

    @Test
    func thePersonaPluginGivesTheAgreementAtTheStartOfASession() throws {
        let file = try #require(PersonaPlugin.files(.normal, Self.bridge).first { $0.path == "hooks/hooks.json" })
        let start = JsonNode.parse(file.content)?["hooks"]?["SessionStart"]?.arrayValue?.first?["hooks"]?.arrayValue ?? []
        let agreement = start.filter { args($0) == [WorkingAgreement.argument] }

        #expect(agreement.count == 1)
        let hook = try #require(agreement.first)
        #expect(hook["type"]?.stringValue == "command")
        #expect(hook["command"]?.stringValue == Self.bridge)
        #expect(hook["async"] == nil)
        #expect(BridgeMode.forArguments(args(hook)) == .workingAgreement)
    }

    @Test(arguments: [
        (["agreement"], BridgeMode.workingAgreement),
        (["agreement", "ignored"], BridgeMode.workingAgreement),
        (["agreements"], BridgeMode.statusLine),
        (["memory", "agreement"], BridgeMode.statusLine),
    ])
    func theBridgeArgumentMapsToTheAgreementJob(arguments: [String], mode: BridgeMode) {
        #expect(BridgeMode.forArguments(arguments) == mode)
    }

    @Test
    func theOutputIsASessionStartHookAnswerWithTheWholeText() throws {
        let output = try #require(JsonNode.parse(try #require(WorkingAgreement.hookOutput()))?["hookSpecificOutput"])

        #expect(output["hookEventName"]?.stringValue == "SessionStart")
        #expect(output["additionalContext"]?.stringValue == WorkingAgreement.text)
        #expect(WorkingAgreement.text.hasPrefix("# Working agreement (Aiko)\n"))
        #expect(!WorkingAgreement.text.contains("\r"))
    }

    /// Claude Code cuts a longer hook output, and the model would read only a preview. It counts
    /// UTF-16 units.
    @Test
    func theTextFitsUnderTheHookLimit() {
        #expect(WorkingAgreement.text.utf16.count < MemoryBridge.hookLimit)
    }

    @Test
    func theTextIsTheFileInTheRepository() throws {
        let url = SpecCases.repository()
            .appendingPathComponent("src").appendingPathComponent("Aiko.Core").appendingPathComponent("WorkingAgreement.md")
        var file = try String(contentsOf: url, encoding: .utf8).replacingOccurrences(of: "\r\n", with: "\n")
        while file.hasSuffix("\n") {
            file.removeLast()
        }

        #expect(WorkingAgreement.text == file)
    }

    /// SwiftPM cannot read files outside mac/, so both cores keep a copy. They must not drift.
    @Test(arguments: [
        "WorkingAgreement.md",
        "Office/OfficeSkill/SKILL.md",
        "Office/OfficeSkill/references/frameworks.md",
        "Office/OfficeSkill/references/weekly-review.md",
    ])
    func theMacCopyIsByteForByteTheWindowsOne(path: String) throws {
        let root = SpecCases.repository()
        let windows = try Data(contentsOf: root.appendingPathComponent("src/Aiko.Core/" + path))
        let mac = try Data(contentsOf: root.appendingPathComponent("mac/Sources/AikoKit/" + path))

        #expect(mac == windows, "\(path)")
    }
}
