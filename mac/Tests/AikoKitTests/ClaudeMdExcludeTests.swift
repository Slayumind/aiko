import Testing

@testable import AikoKit

/// The line Aiko keeps in claudeMdExcludes of a second environment (D-543), from
/// spec/cases/claude-md-exclude. The twin of ClaudeMdExcludeTests.cs.
struct ClaudeMdExcludeTests {
    @Test
    func everyCaseWantsTheSameLine() {
        let rows = SpecCases.json("claude-md-exclude")["wanted"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let folder = row["folder"]?.stringValue ?? ""
            let home = row["home"]?.stringValue ?? ""
            let own = row["ownFile"]?.boolValue ?? false
            #expect(
                ClaudeMdExclude.wanted(folder, userProfile: home, ownFile: own) == row["entry"]?.stringValue,
                "\(folder) in \(home), own file \(own)")
        }
    }

    @Test
    func everyCasePatchesTheListTheSameWay() {
        let patch = SettingsJsonPatch(.windows)
        let rows = SpecCases.json("claude-md-exclude")["patch"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let settings = row["settings"]?.stringValue ?? ""
            let entry = row["entry"]?.stringValue
            let patched = patch.setClaudeMdExclude(settings, entry: entry)
            #expect((patched != nil) == (row["changed"]?.boolValue ?? false), "\(settings) with \(entry ?? "nil")")

            let root = JsonNode.parse(patched ?? settings)?.objectValue
            let list = root?[ClaudeMdExclude.key]?.arrayValue?.map { $0.stringValue }
            let expect = row["expect"]?.arrayValue?.map { $0.stringValue }
            #expect(list == expect, "\(settings) with \(entry ?? "nil")")
        }
    }

    @Test
    func theLineCountsAsOursAndGoesWithAiko() {
        let withLine = #"{ "claudeMdExcludes": ["C:/Users/a/.claude/CLAUDE.md"] }"#
        let patch = SettingsJsonPatch(.windows)
        #expect(patch.hasAnyAikoEntries(withLine))

        let folder = #"C:\Users\a\.claude-work"#
        let files = FakeFiles()
            .with(ClaudeSettingsEditor.pathIn(folder), withLine)
            .with(ClaudeSettingsEditor.backupPathIn(folder), "{}")
        let outcome = ClaudeSettingsEditor(files: files, patch: patch).remove(folder)

        #expect(outcome.changed)
        let root = JsonNode.parse(files.read(ClaudeSettingsEditor.pathIn(folder)))?.objectValue
        #expect(root?[ClaudeMdExclude.key] == nil)
    }
}
