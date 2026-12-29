import Testing

@testable import AikoKit

struct EnvironmentSettingsTests {
    static let twoEnvironments = """
        {
          "ringEnvironment": "Personal",
          "environments": [
            { "name": "Personal", "configDirectories": ["C:\\\\Users\\\\slayu\\\\.claude-personal"], "directMode": false },
            { "name": "Work", "configDirectories": ["C:\\\\Users\\\\slayu\\\\.claude"], "directMode": true }
          ]
        }
        """

    @Test
    func readsEnvironmentsWithTheirFoldersAndDirectMode() {
        let settings = EnvironmentSettings.fromJson(Self.twoEnvironments)

        #expect(settings.environments.count == 2)
        #expect(settings.environments[0].name == "Personal")
        #expect(!settings.environments[0].directMode)
        #expect(settings.environments[1].directMode)
        #expect(settings.environments[1].configDirectories == [#"C:\Users\slayu\.claude"#])
    }

    /// Older versions kept the environment of the ring in the file. The rings are gone (D-673), and so is the
    /// field after the next save.
    @Test
    func theEnvironmentOfTheRingInAnOlderFileIsLeftOut() {
        #expect(!EnvironmentSettings.fromJson(Self.twoEnvironments).toJson().lowercased().contains("ring"))
    }

    @Test
    func environmentsWithoutANameOrAFolderAreDropped() {
        let settings = EnvironmentSettings.fromJson(
            """
            {
              "environments": [
                { "name": "", "configDirectories": ["C:\\\\x"] },
                { "name": "No folders", "configDirectories": [] },
                { "name": "Good", "configDirectories": ["C:\\\\x"] }
              ]
            }
            """)

        #expect(settings.environments.count == 1)
        #expect(settings.environments[0].name == "Good")
    }

    @Test
    func whatIsWrittenCanBeReadBack() {
        let settings = EnvironmentSettings.fromJson(Self.twoEnvironments)

        let again = EnvironmentSettings.fromJson(settings.toJson())

        #expect(again.environments.count == 2)
        #expect(again.environments.first { $0.name == "Work" }?.directMode == true)
    }

    @Test(arguments: ["", "not json", "{}", #"{ "environments": [] }"#])
    func anythingUnusableMeansNoEnvironmentsYet(json: String) {
        let settings = EnvironmentSettings.fromJson(json)

        #expect(!settings.hasEnvironments)
    }

    @Test
    func aFileFromBeforeThePersonaReadsWithThePersonaOff() {
        let settings = EnvironmentSettings.fromJson(Self.twoEnvironments)

        #expect(settings.environments.allSatisfy { !$0.persona })
    }

    @Test
    func thePersonaFlagSurvivesATripThroughTheFile() {
        var settings = EnvironmentSettings.fromJson(Self.twoEnvironments)
        settings.environments[0].persona = true

        let json = settings.toJson()
        let back = EnvironmentSettings.fromJson(json)

        #expect(back.environments[0].persona)
        #expect(!back.environments[1].persona)
        #expect(json.contains("\"schemaVersion\": \(EnvironmentSettings.currentSchema)"))
    }
}
