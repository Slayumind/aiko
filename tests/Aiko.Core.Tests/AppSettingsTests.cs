using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

public class AppSettingsTests
{
    [Fact]
    public void By_default_Aiko_starts_with_Windows_and_speaks_its_language()
    {
        var settings = AppSettings.Default;

        Assert.True(settings.RunAtStartup);
        Assert.Equal(AikoLanguage.System, settings.Language);
    }

    [Fact]
    public void Update_checks_are_off_until_the_user_agrees()
    {
        Assert.False(AppSettings.Default.CheckUpdates);
    }

    [Fact]
    public void Statistics_are_off_and_unasked_until_the_user_answers()
    {
        Assert.False(AppSettings.Default.SendStats);
        Assert.False(AppSettings.Default.PrivacyAsked);
    }

    /// Somebody on 0.2.0 agreed to a switch that sent three things. 0.2.1 sends six, so the old
    /// yes does not carry over: the file reads as unasked and the question is put again.
    [Fact]
    public void A_file_from_0_2_0_counts_as_never_asked()
    {
        var old = """
            {
              "schemaVersion": 2,
              "place": "Tray",
              "runAtStartup": true,
              "checkUpdates": true,
              "meetAikoShown": true
            }
            """;

        var settings = AppSettings.FromJson(old);

        Assert.True(settings.CheckUpdates);
        Assert.False(settings.SendStats);
        Assert.False(settings.PrivacyAsked);
    }

    /// Found on a live install: a settings.json made by 0.1 still said schema 1 after 0.2.1 had
    /// written new fields into it. The number is meant to tell a future migration what shape the
    /// file is in, and a number that never moves cannot do that.
    [Fact]
    public void Saving_stamps_the_file_with_the_schema_that_wrote_it()
    {
        var old = AppSettings.FromJson("""
            { "schemaVersion": 1, "place": "Tray", "runAtStartup": true }
            """);

        Assert.Equal(1, old.SchemaVersion);
        Assert.Contains($"\"schemaVersion\": {AppSettings.CurrentSchema}", old.ToJson());
        Assert.Equal(AppSettings.CurrentSchema, AppSettings.FromJson(old.ToJson()).SchemaVersion);
    }

    [Fact]
    public void Settings_survive_a_trip_through_the_file()
    {
        var settings = new AppSettings
        {
            RunAtStartup = false,
            CheckUpdates = true,
            SendStats = true,
            PrivacyAsked = true,
            Language = AikoLanguage.Russian,
            VoiceInput = true,
            VoiceEngine = VoiceEngine.OpenAI,
            VoiceLocalModel = VoiceModel.TinyAsr.Id,
            VoiceLanguage = AikoLanguage.English,
            TerminalShown = true,
            OpenTerminalAtStartup = true,
        };

        var back = AppSettings.FromJson(settings.ToJson());

        Assert.Equal(settings, back);
    }

    [Fact]
    public void Choices_are_written_as_words()
    {
        var json = new AppSettings { VoiceEngine = VoiceEngine.OpenAI, Language = AikoLanguage.English }.ToJson();

        Assert.Contains("\"OpenAI\"", json);
        Assert.Contains("\"English\"", json);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json at all")]
    [InlineData("{ \"language\": ")]
    public void A_broken_file_reads_as_the_defaults(string json)
    {
        Assert.Equal(AppSettings.Default, AppSettings.FromJson(json));
    }

    [Fact]
    public void Fields_we_do_not_know_are_ignored()
    {
        var json = "{ \"language\": \"Russian\", \"somethingFromALaterVersion\": 42 }";

        var settings = AppSettings.FromJson(json);

        Assert.Equal(AikoLanguage.Russian, settings.Language);
        Assert.True(settings.RunAtStartup);
    }

    [Fact]
    public void A_choice_we_do_not_know_reads_as_the_defaults()
    {
        // A newer Aiko may write a language this one has never heard of. Better the whole file falls
        // back than the app starts with half of it applied.
        var settings = AppSettings.FromJson("{ \"language\": \"Klingon\", \"runAtStartup\": false }");

        Assert.Equal(AppSettings.Default, settings);
    }

    /// Up to 0.8 Aiko could sit in an island at the edge of the screen (D-674). Whoever had it there gets
    /// the tray after the update, keeps every other choice, and the next save takes the island out of the
    /// file. A word nobody knows any more must not send the whole file back to the defaults.
    [Theory]
    [InlineData("Right")]
    [InlineData("Top")]
    public void A_file_with_the_island_keeps_every_other_choice(string edge)
    {
        var old = $$"""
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
              "island": { "edge": "{{edge}}", "along": 0.25 },
              "meetAikoShown": true,
              "voiceInput": true,
              "voiceEngine": "OpenAI",
              "terminalShown": true,
              "openTerminalAtStartup": true,
              "windowZoom": 130,
              "notifySound": false
            }
            """;

        var settings = AppSettings.FromJson(old);

        Assert.Equal(new AppSettings
        {
            RunAtStartup = false,
            CheckUpdates = true,
            SendStats = true,
            PrivacyAsked = true,
            MemoryShown = true,
            Language = AikoLanguage.Russian,
            MeetAikoShown = true,
            VoiceInput = true,
            VoiceEngine = VoiceEngine.OpenAI,
            TerminalShown = true,
            OpenTerminalAtStartup = true,
            WindowZoom = 130,
            NotifySound = false,
        }, settings);
        Assert.DoesNotContain("island", settings.ToJson(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"place\"", settings.ToJson());
    }

    [Fact]
    public void Meet_Aiko_has_not_been_shown_in_a_file_from_0_1()
    {
        var settings = AppSettings.FromJson("{ \"schemaVersion\": 1, \"place\": \"Tray\" }");

        Assert.False(settings.MeetAikoShown);
    }

    [Fact]
    public void Meet_Aiko_shown_survives_a_trip_through_the_file()
    {
        var back = AppSettings.FromJson((AppSettings.Default with { MeetAikoShown = true }).ToJson());

        Assert.True(back.MeetAikoShown);
        Assert.Equal(AppSettings.CurrentSchema, back.SchemaVersion);
    }

    [Fact]
    public void A_speech_model_of_a_later_version_keeps_the_rest_of_the_settings()
    {
        var settings = AppSettings.FromJson("""{ "voiceInput": true, "voiceLocalModel": "a-later-one", "windowZoom": 125 }""");

        Assert.True(settings.VoiceInput);
        Assert.Equal(125, settings.WindowZoom);
        Assert.Equal(VoiceModel.Whisper, VoiceModel.Chosen(settings.VoiceLocalModel));
        Assert.Equal(VoiceModel.Whisper.Id, AppSettings.FromJson("""{ "voiceInput": true }""").VoiceLocalModel);
    }

    /// It needs a 465 MB download or a key, so nobody gets it without turning it on (D-313).
    [Fact]
    public void Voice_input_is_off_and_local_until_turned_on()
    {
        var settings = AppSettings.FromJson("{ \"schemaVersion\": 3, \"place\": \"Tray\" }");

        Assert.False(settings.VoiceInput);
        Assert.Equal(VoiceEngine.Local, settings.VoiceEngine);
        Assert.Contains("\"voiceEngine\": \"Local\"", AppSettings.Default.ToJson());
        Assert.Equal(AikoLanguage.System, settings.VoiceLanguage);
        Assert.Contains("\"voiceLanguage\": \"System\"", AppSettings.Default.ToJson());
    }

    /// The terminal window opens by itself once, and a start with Windows opens only the tray
    /// until the person asks for the terminal (D-350).
    [Fact]
    public void The_terminal_is_not_shown_yet_and_a_start_with_Windows_opens_only_the_tray()
    {
        var settings = AppSettings.FromJson("{ \"schemaVersion\": 3, \"place\": \"Tray\" }");

        Assert.False(settings.TerminalShown);
        Assert.False(settings.OpenTerminalAtStartup);
        Assert.Contains("\"openTerminalAtStartup\": false", AppSettings.Default.ToJson());
    }
}
