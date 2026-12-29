using System.Text.Json;
using Aiko.Core.Series;

namespace Aiko.Core.Tests;

/// The settings in the language of the series (D-558): the chibi that changes its face, by the
/// rows of spec/cases/face-shuffle, and the pairs of the pages and their keys line.
public class SettingsSeriesTests
{
    private static JsonElement Cases => SpecCases.Json("face-shuffle");

    [Fact]
    public void The_moods_are_the_moods_of_the_cases()
    {
        var moods = Cases.GetProperty("moods").EnumerateArray().Select(m => Enum.Parse<AikoMood>(m.GetString()!));
        Assert.Equal(moods, FaceShuffle.Moods);
        Assert.Equal(Cases.GetProperty("fadeMs").GetInt32(), (int)FaceShuffle.Fade.TotalMilliseconds);
    }

    [Fact]
    public void Every_roll_picks_the_mood_of_the_cases()
    {
        foreach (var row in Cases.GetProperty("next").EnumerateArray())
        {
            var now = Enum.Parse<AikoMood>(row[0].GetString()!);
            var next = FaceShuffle.Next(now, row[1].GetDouble());
            Assert.True(next.ToString() == row[2].GetString(), row.GetRawText());
        }
    }

    [Fact]
    public void The_face_always_changes()
    {
        foreach (var mood in FaceShuffle.Moods)
        {
            for (var roll = 0.0; roll <= 1; roll += 0.05)
            {
                Assert.NotEqual(mood, FaceShuffle.Next(mood, roll));
            }
        }
    }

    [Fact]
    public void The_keys_line_closes_the_settings_or_answers_the_question()
    {
        var closed = Assert.Single(SettingsKeys.Line(null));
        Assert.Equal("Esc", closed.Key);
        Assert.Equal(KeyTone.Normal, closed.Tone);

        var asking = SettingsKeys.Line(Strings.SettingsKeyStartOver);
        Assert.Equal(2, asking.Count);
        Assert.True(asking[0].Holds);
        Assert.Equal(KeyTone.Danger, asking[0].Tone);
        Assert.Equal(Strings.SettingsKeyStartOver, asking[0].Verb);
        Assert.Equal(KeyPairs.Cancel, asking[1]);
    }

    [Fact]
    public void Everything_that_deletes_or_resets_is_red()
    {
        KeyPair[] red =
        [
            SettingsKeys.StartOver, SettingsKeys.RemoveAiko, SettingsKeys.RemoveEnvironment, SettingsKeys.Unbind,
            SettingsKeys.EraseMemory, SettingsKeys.Model(downloading: false, ready: true), SettingsKeys.OpenAiKey(stored: true),
        ];
        Assert.All(red, pair => Assert.Equal(KeyTone.Danger, pair.Tone));

        KeyPair[] plain =
        [
            SettingsKeys.Quit, SettingsKeys.CopyDiagnostics, SettingsKeys.AddFolder, SettingsKeys.AddFact,
            SettingsKeys.Model(downloading: true, ready: false), SettingsKeys.Model(downloading: false, ready: false),
            SettingsKeys.OpenAiKey(stored: false),
        ];
        Assert.All(plain, pair => Assert.NotEqual(KeyTone.Danger, pair.Tone));
    }

    /// The owner, 24.12: K and M only save or download, a delete is Del as everywhere (D-660).
    [Fact]
    public void The_key_and_the_model_of_the_voice_go_with_Del()
    {
        Assert.Equal("Del", SettingsKeys.Model(downloading: false, ready: true).Key);
        Assert.Equal("Del", SettingsKeys.OpenAiKey(stored: true).Key);

        Assert.Equal("M", SettingsKeys.Model(downloading: false, ready: false).Key);
        Assert.Equal("M", SettingsKeys.Model(downloading: true, ready: false).Key);
        Assert.Equal("K", SettingsKeys.OpenAiKey(stored: false).Key);
    }

    [Fact]
    public void A_fact_is_saved_by_Enter_and_only_when_it_can_be()
    {
        Assert.Equal("Enter", SettingsKeys.SaveFact(can: true).Key);
        Assert.Equal(KeyTone.Normal, SettingsKeys.SaveFact(can: true).Tone);
        Assert.Equal(KeyTone.Closed, SettingsKeys.SaveFact(can: false).Tone);
    }
    [Theory]
    [InlineData(UpdateAction.Check, KeyTone.Normal)]
    [InlineData(UpdateAction.Install, KeyTone.Ready)]
    [InlineData(UpdateAction.Restart, KeyTone.Ready)]
    [InlineData(UpdateAction.OpenDownloadPage, KeyTone.Normal)]
    public void The_update_key_is_the_next_step(UpdateAction action, KeyTone tone)
    {
        var pair = SettingsKeys.Update(action, "9.9.9");
        Assert.NotNull(pair);
        Assert.Equal("U", pair.Key);
        Assert.Equal(tone, pair.Tone);
    }

    [Fact]
    public void A_busy_update_line_has_no_key() => Assert.Null(SettingsKeys.Update(UpdateAction.None, "9.9.9"));

    [Fact]
    public void Restore_and_reset_stay_closed_until_they_can_work()
    {
        Assert.Equal(KeyTone.Closed, SettingsKeys.Restore(picked: false).Tone);
        Assert.Equal(KeyTone.Normal, SettingsKeys.Restore(picked: true).Tone);
        Assert.Equal(KeyTone.Closed, SettingsKeys.ResetId(sending: false).Tone);
        Assert.Equal(KeyTone.Normal, SettingsKeys.ResetId(sending: true).Tone);
    }

    [Fact]
    public void A_caption_starts_with_a_capital() =>
        Assert.Equal("Start over", SettingsKeys.Caption("start over"));
}
