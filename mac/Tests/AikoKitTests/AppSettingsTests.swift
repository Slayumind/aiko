import Testing

@testable import AikoKit

struct AppSettingsTests {
    @Test
    func byDefaultAikoStartsWithTheSystemAndSpeaksItsLanguage() {
        let settings = AppSettings.default

        #expect(settings.runAtStartup)
        #expect(settings.language == .system)
    }

    @Test
    func updateChecksAreOffUntilTheUserAgrees() {
        #expect(!AppSettings.default.checkUpdates)
    }

    @Test
    func statisticsAreOffAndUnaskedUntilTheUserAnswers() {
        #expect(!AppSettings.default.sendStats)
        #expect(!AppSettings.default.privacyAsked)
    }

    /// Somebody on 0.2.0 agreed to a switch that sent three things. 0.2.1 sends six, so the old
    /// yes does not carry over: the file reads as unasked and the question is put again.
    @Test
    func aFileFrom020CountsAsNeverAsked() {
        let old = """
            {
              "schemaVersion": 2,
              "place": "Tray",
              "runAtStartup": true,
              "checkUpdates": true,
              "meetAikoShown": true
            }
            """

        let settings = AppSettings.fromJson(old)

        #expect(settings.checkUpdates)
        #expect(!settings.sendStats)
        #expect(!settings.privacyAsked)
    }

    /// Found on a live install: a settings.json made by 0.1 still said schema 1 after 0.2.1 had
    /// written new fields into it. The number is meant to tell a future migration what shape the
    /// file is in, and a number that never moves cannot do that.
    @Test
    func savingStampsTheFileWithTheSchemaThatWroteIt() {
        let old = AppSettings.fromJson(#"{ "schemaVersion": 1, "place": "Tray", "runAtStartup": true }"#)

        #expect(old.schemaVersion == 1)
        #expect(old.toJson().contains("\"schemaVersion\": \(AppSettings.currentSchema)"))
        #expect(AppSettings.fromJson(old.toJson()).schemaVersion == AppSettings.currentSchema)
    }

    @Test
    func settingsSurviveATripThroughTheFile() {
        var settings = AppSettings()
        settings.runAtStartup = false
        settings.checkUpdates = true
        settings.sendStats = true
        settings.privacyAsked = true
        settings.language = .russian
        settings.voiceInput = true
        settings.voiceEngine = .openAI
        settings.voiceLocalModel = VoiceModel.tinyAsr.id
        settings.voiceLanguage = .english
        settings.terminalShown = true
        settings.openTerminalAtStartup = true

        #expect(AppSettings.fromJson(settings.toJson()) == settings)
    }

    @Test
    func choicesAreWrittenAsWords() {
        var settings = AppSettings()
        settings.voiceEngine = .openAI
        settings.language = .english

        let json = settings.toJson()

        #expect(json.contains("\"OpenAI\""))
        #expect(json.contains("\"English\""))
    }

    @Test(arguments: ["", "   ", "not json at all", #"{ "language": "#])
    func aBrokenFileReadsAsTheDefaults(json: String) {
        #expect(AppSettings.fromJson(json) == .default)
    }

    @Test
    func fieldsWeDoNotKnowAreIgnored() {
        let settings = AppSettings.fromJson(#"{ "language": "Russian", "somethingFromALaterVersion": 42 }"#)

        #expect(settings.language == .russian)
        #expect(settings.runAtStartup)
    }

    @Test
    func aChoiceWeDoNotKnowReadsAsTheDefaults() {
        // A newer Aiko may write a language this one has never heard of. Better the whole file falls
        // back than the app starts with half of it applied.
        #expect(AppSettings.fromJson(#"{ "language": "Klingon", "runAtStartup": false }"#) == .default)
    }

    /// Up to 0.8 Aiko could sit in an island at the edge of the screen (D-674). Whoever had it there gets
    /// the menu bar icon after the update, keeps every other choice, and the next save takes the island
    /// out of the file. A word nobody knows any more must not send the whole file back to the defaults.
    @Test(arguments: ["Right", "Top"])
    func aFileWithTheIslandKeepsEveryOtherChoice(edge: String) {
        let settings = AppSettings.fromJson("""
            {
              "schemaVersion": 3,
              "place": "Island",
              "runAtStartup": false,
              "checkUpdates": true,
              "sendStats": true,
              "privacyAsked": true,
              "memoryShown": true,
              "language": "Russian",
              "hideIslandInFullScreen": false,
              "island": { "edge": "\(edge)", "along": 0.25 },
              "meetAikoShown": true,
              "voiceInput": true,
              "voiceEngine": "OpenAI",
              "terminalShown": true,
              "openTerminalAtStartup": true,
              "windowZoom": 130,
              "notifySound": false
            }
            """)

        var expected = AppSettings()
        expected.runAtStartup = false
        expected.checkUpdates = true
        expected.sendStats = true
        expected.privacyAsked = true
        expected.memoryShown = true
        expected.language = .russian
        expected.meetAikoShown = true
        expected.voiceInput = true
        expected.voiceEngine = .openAI
        expected.terminalShown = true
        expected.openTerminalAtStartup = true
        expected.windowZoom = 130
        expected.notifySound = false
        #expect(settings == expected)
        #expect(!settings.toJson().lowercased().contains("island"))
        #expect(!settings.toJson().contains("\"place\""))
    }

    @Test
    func meetAikoHasNotBeenShownInAFileFrom01() {
        let settings = AppSettings.fromJson(#"{ "schemaVersion": 1, "place": "Tray" }"#)

        #expect(!settings.meetAikoShown)
    }

    @Test
    func meetAikoShownSurvivesATripThroughTheFile() {
        var shown = AppSettings.default
        shown.meetAikoShown = true

        let back = AppSettings.fromJson(shown.toJson())

        #expect(back.meetAikoShown)
        #expect(back.schemaVersion == AppSettings.currentSchema)
    }

    @Test
    func aSpeechModelOfALaterVersionKeepsTheRestOfTheSettings() {
        let settings = AppSettings.fromJson(#"{ "voiceInput": true, "voiceLocalModel": "a-later-one", "windowZoom": 125 }"#)

        #expect(settings.voiceInput)
        #expect(settings.windowZoom == 125)
        #expect(VoiceModel.chosen(settings.voiceLocalModel) == VoiceModel.whisper)
        #expect(AppSettings.fromJson(#"{ "voiceInput": true }"#).voiceLocalModel == VoiceModel.whisper.id)
    }

    /// It needs a 465 MB download or a key, so nobody gets it without turning it on (D-313).
    @Test
    func voiceInputIsOffAndLocalUntilTurnedOn() {
        let settings = AppSettings.fromJson(#"{ "schemaVersion": 3, "place": "Tray" }"#)

        #expect(settings.voiceInput == false)
        #expect(settings.voiceEngine == .local)
        #expect(AppSettings.default.toJson().contains(#""voiceEngine": "Local""#))
        #expect(settings.voiceLanguage == .system)
        #expect(AppSettings.default.toJson().contains(#""voiceLanguage": "System""#))
    }

    /// The terminal window opens by itself once, and a start with the system opens only the menu
    /// bar until the person asks for the terminal (D-350).
    @Test
    func theTerminalIsNotShownYetAndAStartWithTheSystemOpensOnlyTheMenuBar() {
        let settings = AppSettings.fromJson(#"{ "schemaVersion": 3, "place": "Tray" }"#)

        #expect(!settings.terminalShown)
        #expect(!settings.openTerminalAtStartup)
        #expect(AppSettings.default.toJson().contains(#""openTerminalAtStartup": false"#))
    }

    /// The twins of WindowZoomTests and NoticesTests on Windows: the zoom and the sound of "waits".
    @Test
    func aNewSettingsFileHasTheDefaultZoomAndTheSound() {
        #expect(AppSettings.default.windowZoom == 115)
        #expect(AppSettings.fromJson("{}").windowZoom == 115)
        #expect(AppSettings.fromJson("{}").notifySound)
    }

    @Test
    func theZoomGoesThroughTheSettingsFile() {
        var settings = AppSettings.default
        settings.windowZoom = 130
        #expect(AppSettings.fromJson(settings.toJson()).windowZoom == 130)
    }
}
