using System.Text.Json;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// When a session sounds, and the counts and the sign of the tray and the taskbar button, from
/// spec/cases/notices (D-409).
public class NoticesTests
{
    [Fact]
    public void Every_sound_case_sounds_the_same_way()
    {
        foreach (var row in SpecCases.Json("notices").GetProperty("sounds").EnumerateArray())
        {
            TerminalActivity? before = row.GetProperty("before").ValueKind == JsonValueKind.Null
                ? null
                : Enum.Parse<TerminalActivity>(row.GetProperty("before").GetString()!);
            var now = Enum.Parse<TerminalActivity>(row.GetProperty("now").GetString()!);
            var sound = !(row.TryGetProperty("soundOff", out var off) && off.GetBoolean());

            var wanted = row.GetProperty("sound");
            Assert.True(
                (wanted.ValueKind == JsonValueKind.Null ? null : wanted.GetString()) == Notices.SoundOf(before, now, sound, row.GetProperty("inFocus").GetBoolean(), row.GetProperty("open").GetBoolean())?.ToString(),
                row.GetRawText());
        }
    }

    [Fact]
    public void Of_many_sounds_at_once_the_most_important_plays()
    {
        foreach (var row in SpecCases.Json("notices").GetProperty("loudest").EnumerateArray())
        {
            var signs = row[0].EnumerateArray().Select(s => s.ValueKind == JsonValueKind.Null ? (Aiko.Core.Series.StateSign?)null : Enum.Parse<Aiko.Core.Series.StateSign>(s.GetString()!));
            Assert.True((row[1].ValueKind == JsonValueKind.Null ? null : row[1].GetString()) == Notices.Loudest(signs)?.ToString(), row.GetRawText());
        }
    }

    [Fact]
    public void Every_count_case_counts_and_signs_the_same_way()
    {
        foreach (var row in SpecCases.Json("notices").GetProperty("counts").EnumerateArray())
        {
            var terminals = row.GetProperty("activities").EnumerateArray()
                .Select((item, index) => ($"{index}", Enum.Parse<TerminalActivity>(item.GetString()!)))
                .ToList();
            var first = row.GetProperty("firstWaiting");

            var counts = SessionCounts.Of(terminals);

            Assert.Equal(
                new SessionCounts(
                    row.GetProperty("working").GetInt32(),
                    row.GetProperty("waiting").GetInt32(),
                    row.GetProperty("done").GetInt32(),
                    row.GetProperty("stopped").GetInt32(),
                    first.ValueKind == JsonValueKind.Null ? null : $"{first.GetInt32()}"),
                counts);
            Assert.Equal(Enum.Parse<BadgeKind>(row.GetProperty("badge").GetString()!), counts.Badge.Kind);
            Assert.Equal(row.GetProperty("text").GetString(), counts.Badge.Text);
        }
    }

    [Fact]
    public void Every_stop_case_is_news_the_same_way()
    {
        foreach (var row in SpecCases.Json("notices").GetProperty("stops").EnumerateArray())
        {
            Assert.Equal(
                row.GetProperty("news").GetBoolean(),
                SessionCounts.StoppedIsNews(row.GetProperty("stoppedAt").GetInt64(), row.GetProperty("seenAt").GetInt64()));
        }
    }

    [Fact]
    public void No_session_leaves_nothing_to_show()
    {
        Assert.True(SessionCounts.None.IsEmpty);
        Assert.Equal(SessionBadge.None, SessionCounts.None.Badge);
    }

    [Fact]
    public void The_sound_is_on_in_a_new_settings_file()
    {
        Assert.True(AppSettings.FromJson("{}").NotifySound);
    }

    /// Every sign that sounds has the file of its colour, and the file is in the app (D-584).
    [Fact]
    public void Every_sign_that_sounds_has_its_file_in_the_app()
    {
        var sounds = Path.Combine(SpecCases.Repository(), "src", "Aiko.App", "Assets", "Sounds");
        foreach (var activity in new[] { TerminalActivity.Waiting, TerminalActivity.Done, TerminalActivity.Exited })
        {
            var sign = Notices.SoundOf(TerminalActivity.Working, activity, sound: true, inFocus: false, open: false)!.Value;
            var file = Notices.FileOf(Aiko.Core.Series.StateSigns.Tone(sign));
            Assert.NotNull(file);
            Assert.True(File.Exists(Path.Combine(sounds, file!)), file);
        }

        Assert.Equal(3, new[] { Aiko.Core.Series.SignTone.Positive, Aiko.Core.Series.SignTone.Caution, Aiko.Core.Series.SignTone.Critical }.Select(Notices.FileOf).Distinct().Count());
    }

    /// Tabs and the island draw the marks the most important first: / ? ~, then * works (D-584,
    /// D-587).
    [Fact]
    public void Marks_go_red_then_yellow_then_green_then_working()
    {
        Assert.Equal(
            [Aiko.Core.Series.StateSign.Stopped, Aiko.Core.Series.StateSign.AsksYou, Aiko.Core.Series.StateSign.YourTurn, Aiko.Core.Series.StateSign.Working],
            new SessionCounts(1, 1, 1, 1, null).Marks.Select(mark => mark.Sign));
    }

    [Fact]
    public void While_somebody_waits_the_number_takes_the_tray_icon()
    {
        foreach (var row in SpecCases.Json("notices").GetProperty("tray").GetProperty("rows").EnumerateArray())
        {
            var badge = new SessionBadge(Enum.Parse<BadgeKind>(row[0].GetString()!), row[1].GetInt32());
            Assert.Equal(row[2].GetString(), badge.Text);
            Assert.Equal(row[3].GetBoolean(), badge.FillsIcon);
        }
    }
}
