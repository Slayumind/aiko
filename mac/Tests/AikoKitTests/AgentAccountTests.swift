import Foundation
import Testing

@testable import AikoKit

/// The account of Codex in an environment: where the program is, which folder keeps the sign-in and
/// what the settings say, by the rows of spec/cases/agent-account. The twin of AgentAccountTests.cs.
struct AgentAccountTests {
    static let cases = SpecCases.json("agent-account")
    static let windowsHome = #"C:\Users\me"#
    static let codexVersions = #"C:\Users\me\AppData\Local\OpenAI\Codex\bin"#

    static func codex() throws -> AgentDescription { try #require(AgentCatalog.find("codex")) }

    static func rows(_ name: String) -> [JsonNode] { cases[name]?.arrayValue ?? [] }

    static func words(_ node: JsonNode?) -> [String] { (node?.arrayValue ?? []).compactMap(\.stringValue) }

    static func at(_ name: String?) -> String { windowsHome + #"\"# + (name ?? "") }

    @Test
    func theProgramIsFoundOnPathAndInItsUsualPlaces() throws {
        let account = try #require(try Self.codex().account)
        #expect(!Self.rows("programs").isEmpty)
        for row in Self.rows("programs") {
            let windows = row["platform"]?.stringValue == "windows"
            let files = Self.words(row["files"])
            let found = AgentAccounts.findProgram(
                windows ? .windows : .macOS, account, freshPath: row["path"]?.stringValue ?? "",
                userProfile: windows ? Self.windowsHome : "/Users/me", localData: Self.windowsHome + #"\AppData\Local"#,
                exists: { files.contains($0) },
                newestFirst: { $0 == Self.codexVersions ? Self.words(row["versions"]) : [] })

            #expect(found == row["found"]?.stringValue, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func everyEnvironmentHasAFolderOfItsOwn() throws {
        let codex = try Self.codex()
        #expect(!Self.rows("folders").isEmpty)
        for row in Self.rows("folders") {
            var environments: [AikoEnvironment] = []
            for one in row["environments"]?.arrayValue ?? [] {
                var environment = AikoEnvironment(one["name"]?.stringValue ?? "", [Self.at(one["folder"]?.stringValue)])
                if let kept = one["kept"]?.stringValue {
                    environment.agentFolders[codex.id] = Self.at(kept)
                }
                environments.append(environment)
            }
            let environment = try #require(environments.first { $0.name == row["of"]?.stringValue })

            let folder = AgentAccounts.folderFor(
                .windows, codex, EnvironmentSettings(environments), environment, userProfile: Self.windowsHome)

            #expect(folder == Self.at(row["gets"]?.stringValue), "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func everyStageHasItsWordsAndItsPair() throws {
        let codex = try Self.codex()
        #expect(Self.rows("lines").count == AccountStage.allCases.count)
        try Strings.$spoken.withValue(.english) {
            for row in Self.rows("lines") {
                let stage = try #require(AccountStage(rawValue: row["stage"]?.stringValue ?? ""))
                let line = AccountLine.of(stage, codex)

                #expect(line.state == row["state"]?.stringValue)
                #expect(line.hint == row["hint"]?.stringValue)
                #expect(line.action.rawValue == row["action"]?.stringValue)
                #expect(line.pair?.key == row["key"]?.stringValue)
                #expect(line.named?.key == row["key"]?.stringValue)
                #expect(line.named?.verb == row["named"]?.stringValue)
            }
        }
    }

    @Test
    func connectingKeepsTheFolderThroughTheFileAndChangesNothingElse() throws {
        let codex = try Self.codex()
        let before = EnvironmentSettings([AikoEnvironment("Home", ["/h/.claude"]), AikoEnvironment("Work", ["/h/.claude-work"])])

        let after = EnvironmentEdits.connect(before, "Work", codex.id, "/h/.codex-work")
        let read = EnvironmentSettings.fromJson(after.toJson())

        #expect(!before.toJson().contains("agents"))
        #expect(read.environments[0].agents == ["claude"])
        #expect(read.environments[1].agents == ["claude", "codex"])
        #expect(read.environments[1].agentFolders["codex"] == "/h/.codex-work")
        #expect(EnvironmentEdits.connect(before, "Nobody", codex.id, "/x") == before)
    }

    @Test
    func newConversationsStartWithTheChosenAgentWhileItsAccountIsThere() {
        let two = EnvironmentSettings([AikoEnvironment("Work", ["/h/.claude-work"])])
        let connected = EnvironmentEdits.connect(two, "Work", "codex", "/h/.codex-work")
        let chosen = EnvironmentEdits.setDefaultAgent(connected, "Work", "codex")

        #expect(two.environments[0].defaultAgent == "claude")
        #expect(EnvironmentSettings.fromJson(chosen.toJson()).environments[0].defaultAgent == "codex")
        #expect(EnvironmentEdits.setDefaultAgent(two, "Work", "codex").environments[0].defaultAgent == "claude")
        #expect(!EnvironmentEdits.setDefaultAgent(chosen, "Work", "claude").toJson().contains("defaultAgent"))
    }

    /// The setup once made an environment anew field by field, and a field it did not name was lost.
    @Test
    func goingThroughTheSetupAgainKeepsTheAccountsAndTheOffice() {
        var before = AikoEnvironment("Work", ["/h/.claude-work"], directMode: true, persona: true, officeFolder: "/h/office")
        before.agentFolders["codex"] = "/h/.codex-work"
        before.chosenAgent = "codex"

        let after = EnvironmentEdits.fromSetup(
            before, name: "Job", folder: "/h/.claude-work", command: "job", projects: ["/p"], meetsAiko: false)
        let new = EnvironmentEdits.fromSetup(nil, name: "New", folder: "/n", command: nil, projects: [], meetsAiko: true)

        #expect(after.name == "Job")
        #expect(after.command == "job")
        #expect(after.defaultAgent == "codex")
        #expect(after.officeFolder == "/h/office")
        #expect(after.directMode)
        #expect(after.persona)
        #expect(after.projectFolders == ["/p"])
        #expect(new.persona)
    }

    /// The first run connects an agent before the environment is written (AIKO-721).
    @Test
    func anAccountConnectedInTheSetupIsKeptBesideTheOnesThatWereThere() {
        var before = AikoEnvironment("Work", ["/h/.claude-work"])
        before.agentFolders = ["codex": "/h/.codex-old", "other": "/h/.other"]

        let after = EnvironmentEdits.fromSetup(
            before, name: "Work", folder: "/h/.claude-work", command: nil, projects: [], meetsAiko: false,
            connected: ["codex": "/h/.codex-work"])
        let same = EnvironmentEdits.fromSetup(
            before, name: "Work", folder: "/h/.claude-work", command: nil, projects: [], meetsAiko: false)

        #expect(after.agentFolders == ["codex": "/h/.codex-work", "other": "/h/.other"])
        #expect(same.agentFolders == before.agentFolders)
    }

    @Test
    func escOfTheKeysLineCancelsWhileThereIsSomethingToCancel() {
        #expect(SettingsKeys.line(asking: nil, canCancel: true) == [KeyPairs.cancel])
        #expect(SettingsKeys.line(asking: "x", canCancel: true).count == 2)
    }

    /// A folder of an agent a later Aiko knows is kept, not dropped, when this one writes the file.
    @Test
    func anAgentThisVersionDoesNotKnowStaysInTheFileAndIsNotOffered() {
        let read = EnvironmentSettings.fromJson(
            #"{ "environments": [ { "name": "Work", "configDirectories": ["/c"], "agents": { "somebody": "/s" } } ] }"#)

        #expect(read.environments[0].agents == ["claude"])
        #expect(read.toJson().contains("somebody"))
    }
}
