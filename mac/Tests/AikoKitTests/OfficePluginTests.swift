import Foundation
import Testing

@testable import AikoKit

/// The aiko-office plugin: the server and the hook it brings, where it is installed, its permission
/// rule, and how the bridge finds the Office of a session. The twin of OfficePluginTests.
struct OfficePluginTests {
    static let bridge = #"C:\Users\Саша Иванов\AppData\Local\Slayumind.Aiko\current\Aiko.Bridge.exe"#

    static let home = #"C:\Users\someone\.claude"#

    static let work = #"C:\Users\someone\.claude-work"#

    static let now = OfficeMoment(2026, 11, 23, 10, 0, offsetMinutes: 60)

    static let skill = ["skills/office/SKILL.md", "skills/office/references/frameworks.md", "skills/office/references/weekly-review.md"]

    static func files() -> [String: String] {
        Dictionary(uniqueKeysWithValues: OfficePlugin.files(bridge, home).map { ($0.path, $0.content) })
    }

    static func args(_ node: JsonNode?) -> [String] {
        (node?["args"]?.arrayValue ?? []).compactMap(\.stringValue)
    }

    // ---- the plugin files ----

    /// The office skill comes with the tools, whole: its front matter names it, and every file it
    /// points to is in the plugin. The copy in the resources of AikoKit is byte for byte the one
    /// Windows builds in from src/Aiko.Core/Office/OfficeSkill, line ends aside.
    @Test
    func thePluginBringsTheOfficeSkillWithItsReferences() throws {
        let files = Self.files()
        let skill = files["skills/office/SKILL.md"] ?? ""

        #expect(skill.hasPrefix("---\nname: office\ndescription: "))
        let references = try NSRegularExpression(pattern: #"(references/[\w-]+\.md)"#)
            .matches(in: skill, range: NSRange(location: 0, length: skill.utf16.count))
            .map { (skill as NSString).substring(with: $0.range(at: 1)) }
        #expect(!references.isEmpty)
        for reference in references {
            #expect(files["skills/office/" + reference] != nil, "\(reference)")
        }

        let folder = SpecCases.repository()
            .appendingPathComponent("src").appendingPathComponent("Aiko.Core")
            .appendingPathComponent("Office").appendingPathComponent("OfficeSkill")
        for path in Self.skill {
            let windows = try String(contentsOf: folder.appendingPathComponent(String(path.dropFirst("skills/office/".count))), encoding: .utf8)
            #expect(files[path] == windows.replacingOccurrences(of: "\r\n", with: "\n"), "\(path)")
        }
    }

    @Test
    func thePluginBringsTheServerAndTheHookAtSessionStart() {
        let files = Self.files()

        #expect(OfficePlugin.files(Self.bridge, Self.home).map(\.path) == [".claude-plugin/plugin.json", ".mcp.json", "hooks/hooks.json"] + Self.skill)

        let server = JsonNode.parse(files[".mcp.json"])?["mcpServers"]?["office"]
        #expect(server?["command"]?.stringValue == Self.bridge)
        #expect(OfficeBridge.modeFor(Self.args(server)) == .serve)

        // The folder of the environment rides in the arguments: Claude Code may not pass
        // CLAUDE_CONFIG_DIR on to a server of a plugin.
        #expect(OfficeBridge.configDirectoryFrom(Self.args(server)) == Self.home)
        #expect(OfficeBridge.configDirectoryFrom([OfficeBridge.serveArgument]) == nil)

        let hooks = JsonNode.parse(files["hooks/hooks.json"])?["hooks"]
        #expect(hooks?.objectValue?.keys == ["SessionStart"])
        let starts = hooks?["SessionStart"]?.arrayValue?.first?["hooks"]?.arrayValue ?? []
        #expect(starts.count == 1)
        #expect(OfficeBridge.modeFor(Self.args(starts.first)) == .sessionStart)
        #expect(OfficeBridge.configDirectoryFrom(Self.args(starts.first)) == Self.home)
        #expect(starts.first?.objectValue?.contains("async") == false)

        #expect(JsonNode.parse(files[".claude-plugin/plugin.json"])?["name"]?.stringValue == "aiko-office")
    }

    @Test
    func thePluginFolderSitsBesideThePersonaVersionsUnderANameThatIsNoHash() {
        let folders = AikoFolders.windows(#"C:\Users\someone\AppData\Roaming"#, #"C:\Users\someone\AppData\Local"#)

        let folder = OfficePlugin.versionFolder(folders, Self.home, "0123456789ab")

        #expect(folder == folders.platform.join(PersonaPluginOutput.environmentFolder(folders, Self.home), "office", "0123456789ab"))
        let old = (name: "office", written: Self.now.adding(days: -9).date)
        #expect(PersonaPluginOutput.staleFolders([old], currentHash: "ffffffffffff", now: Self.now.date).isEmpty)
    }

    @Test
    func theBridgeKnowsThePluginRequestAndTheTwoOfficeJobs() {
        #expect(BridgeMode.forArguments(["plugin", "aiko-office"]) == .officePlugin)
        #expect(BridgeMode.forArguments(["--office-serve"]) == .office(.serve))
        #expect(BridgeMode.forArguments(["--office-start"]) == .office(.sessionStart))
        #expect(BridgeMode.forArguments(["plugin", "aiko-persona"]) == .personaPlugin)
    }

    // ---- where it goes ----

    @Test
    func anEnvironmentWithAnOfficeWantsThePluginWithThePersonaOffToo() {
        var off = AikoEnvironment("home", [Self.home])
        off.officeFolder = #"C:\Users\someone\Aiko\office-home"#
        var on = off
        on.persona = true

        #expect(PluginPlan.desired(off, skills: ["copy"]) == ["aiko-office@aiko", "aiko-rules@aiko"])
        #expect(PluginPlan.desired(on, skills: ["copy"]).contains("aiko-office@aiko"))
        #expect(!PluginPlan.isRetired("aiko-office@aiko"))
    }

    @Test
    func theMarketplaceOffersTheOfficePluginFromTheBridge() {
        let folders = AikoFolders.windows(#"C:\Users\someone\AppData\Roaming"#, #"C:\Users\someone\AppData\Local"#)
        let bridge = folders.platform.join(folders.installedAppFolder, "Aiko.Bridge.exe")

        let command = AikoMarketplace.officeCommand(.windows, bridge, folders)
        let plugins = JsonNode.parse(AikoMarketplace.json("\"x.exe\" plugin aiko-persona", officeCommand: command))?["plugins"]?.arrayValue ?? []

        #expect(command == #""%LOCALAPPDATA%\Slayumind.Aiko\current\Aiko.Bridge.exe" plugin aiko-office"#)
        #expect(plugins.compactMap { $0["name"]?.stringValue } == ["aiko-persona", "aiko-office"])
        #expect(plugins.count == 2 && plugins[1]["source"]?["command"]?.stringValue == command)
    }

    @Test
    func thePermissionRuleCoversTheOfficeServerAndGoesWithTheOtherRules() {
        let patch = SettingsJsonPatch(.windows)
        #expect(OfficePlugin.permission == "mcp__plugin_aiko-office_office")

        let memory = patch.setMemoryPermission("{}", allowed: true) ?? ""
        let both = patch.setOfficePermission(memory, allowed: true) ?? ""
        #expect(!memory.isEmpty && !both.isEmpty)
        #expect(patch.setOfficePermission(both, allowed: true) == nil)
        #expect(patch.hasOfficePermission(both))
        #expect(patch.hasMemoryPermission(both))

        let officeOnly = patch.setMemoryPermission(both, allowed: false) ?? ""
        #expect(patch.hasAnyAikoEntries(officeOnly))
        let none = patch.setOfficePermission(officeOnly, allowed: false) ?? ""
        #expect(!none.isEmpty)
        #expect(!patch.hasAnyAikoEntries(none))
    }

    @Test
    func removingAikoTakesTheOfficeRuleOutToo() {
        let files = FakeFiles()
        let patch = SettingsJsonPatch(.windows)
        let editor = ClaudeSettingsEditor(files: files, patch: patch)
        _ = editor.setOfficePermission(Self.home, allowed: true)

        _ = editor.remove(Self.home)

        let path = ClaudeSettingsEditor.pathIn(Self.home)
        #expect(!(files.has(path) && patch.hasOfficePermission(files.read(path))))
    }

    // ---- the environment of a session ----

    /// The window and the agent tools count "both environments" from one list (D-491): every other
    /// environment with an Office, and not one that shares the folder of this Office.
    @Test
    func theOtherOfficesLeaveOutThisOneAndASharedFolder() {
        let home = AikoEnvironment("home", [Self.home], officeFolder: #"C:\o\home"#)
        let settings = EnvironmentSettings([
            home,
            AikoEnvironment("work", [Self.work], officeFolder: #"C:\o\work\"#),
            AikoEnvironment("copy", [#"C:\Users\me\.claude-copy"#], officeFolder: #"c:\O\Home"#),
            AikoEnvironment("bare", [#"C:\Users\me\.claude-bare"#]),
        ])

        #expect(OfficeFolders.others(settings, home).map(\.name) == ["work"])
        #expect(OfficeFolders.others(settings, settings.environments[1]).map(\.name) == ["home", "copy"])
    }

    @Test
    func theBridgeFindsTheEnvironmentByItsFolderAndTheOtherOffices() {
        let settings = EnvironmentSettings([
            AikoEnvironment("home", [Self.home], officeFolder: #"C:\o\home"#),
            AikoEnvironment("work", [Self.work], officeFolder: #"C:\o\work"#),
            AikoEnvironment("side", [#"C:\Users\me\.claude-side"#], officeFolder: #"C:\o\side"#),
        ])

        let found = OfficeBridge.locate(settings, Self.work + #"\"#)

        #expect(found?.here.name == "work")
        #expect(found?.others.map(\.name) == ["home", "side"])
        #expect(OfficeBridge.locate(settings, #"C:\elsewhere\.claude"#) == nil)
        #expect(OfficeBridge.locate(EnvironmentSettings([AikoEnvironment("home", [Self.home])]), Self.home) == nil)
    }

    @Test(arguments: [("3f2a-77", "3f2a-77"), ("", nil), (nil, nil), ("../../etc", nil)] as [(String?, String?)])
    func onlyASessionIdOfAikosFormIsTaken(_ variable: String?, _ expected: String?) {
        #expect(OfficeBridge.sessionId(variable) == expected)
    }

    // ---- the start of a session ----

    @Test
    func theStartNamesTheFocusOfTheDeckOfThisFolder() {
        var office = OfficeServerTests.sample()
        office = OfficeCards.move(office, 2, .today, OfficeServerTests.now).office
        office = OfficeCards.move(office, 1, .week, OfficeServerTests.now).office

        let text = OfficeBridge.startText(
            office, OfficeStart("home", folder: OfficeBridge.folderIn(#"{"cwd":"C:\\Users\\someone\\projects\\aiko\\src"}"#)))

        #expect(!text.contains("do we work from the Office"))
        #expect(text.contains("This folder is the deck AIKO · Aiko. Its cards for today: AIKO-2 Second. If the owner names no task, offer these."))
        #expect(text.contains("ownerAsked: true"))
        #expect(text.contains("Only the owner ships a release."))
    }

    @Test
    func theStartAsksWhatToTakeWhenTheFocusIsEmptyOrTheFolderHasNoDeck() {
        let office = OfficeServerTests.sample()

        #expect(OfficeBridge.startText(office, OfficeStart("home", folder: #"C:\Users\someone\projects\aiko"#)).contains("Nothing in it is for today"))
        #expect(OfficeBridge.startText(office, OfficeStart("home", folder: #"C:\Temp"#)).contains("This folder belongs to no deck."))
    }

    @Test
    func theStartIsASessionStartHookOutput() {
        let output = JsonNode.parse(OfficeBridge.startOutput(.empty, OfficeStart("home")))?["hookSpecificOutput"]

        #expect(output?["hookEventName"]?.stringValue == "SessionStart")
        #expect(output?["additionalContext"]?.stringValue?.hasPrefix("Aiko Office:") == true)
    }
}
