using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Guard;
using Aiko.Core.Office;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// The pictures of the window for the page of Aiko: --snapshot-site out.png &lt;plan | agents | guard |
/// spend&gt; &lt;folder&gt;. The folder has the made-up Offices office-personal and office-work, and scene.json with the
/// sessions; --try-site draws the same on the Mac. AIKO_TRY_LANGUAGE picks the language.
///
/// The window is the real one. Only the words of the conversation are drawn here: a terminal of Windows
/// is a window of its own, and a picture of WPF does not hold it.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class SiteSnapshot
{
    private const string Chosen = "a1";

    private sealed record Row(string Id, string Name, RowState State, int Minutes);

    private sealed record Group(string Folder, Row[] Rows);

    private sealed record Scene(string[] Environments, int[] Limits, Group[] Groups, string Release, string[][][] Talk);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public static void Write(string path, string view, string folder)
    {
        _ = AppLook.Install(new Application());
        if (Environment.GetEnvironmentVariable("AIKO_TRY_LANGUAGE") == "English")
        {
            // The numbers follow the system, and the picture is for a reader of English.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        }

        var scene = JsonSerializer.Deserialize<Scene>(File.ReadAllText(Path.Combine(folder, "scene.json")), Json)!;
        Snapshot.Write(view is "agents" or "guard" ? Agents(scene, view == "guard") : Office(scene, view, folder), path);
    }

    private static TerminalPanel Panel() => new() { Width = 1000, Height = 620 };

    private static TabView[] Tabs(Scene scene)
    {
        var rows = scene.Groups.SelectMany(group => group.Rows).ToList();
        int Of(RowState state) => rows.Count(row => row.State == state);
        var counts = new SessionCounts(Of(RowState.Working), Of(RowState.Waiting), Of(RowState.Done), Of(RowState.Stopped), null);
        return
        [
            new(scene.Environments[0], true, counts, Limit(scene.Limits[0])),
            new(scene.Environments[1], false, SessionCounts.None, Limit(scene.Limits[1])),
        ];
    }

    private static LimitBadge Limit(int percent) =>
        new(LimitKind.FiveHour, percent, CardState.ToneFor(percent, DataFreshness.Live)) { ResetsAt = DateTimeOffset.Now.AddMinutes(70) };

    private static RowGroup[] Groups(Scene scene)
    {
        var now = DateTimeOffset.Now.ToUnixTimeSeconds();
        return
        [
            .. scene.Groups.Select(group => new RowGroup(@"C:\projects\" + group.Folder, group.Folder,
                [.. group.Rows.Select(row => new SessionRow(row.Id, row.Name, row.State, "", now - (row.Minutes * 60)) { Since = now - (row.Minutes * 60), Agent = "claude" })])),
        ];
    }

    private static TerminalPanel Agents(Scene scene, bool guard)
    {
        var panel = Panel();
        if (guard)
        {
            // The session whose command is asked about waits for the answer.
            var first = scene.Groups.First(group => group.Rows.Length > 0);
            first.Rows[0] = first.Rows[0] with { State = RowState.Waiting, Minutes = 1 };
        }

        var groups = Groups(scene);
        var deck = new OfficeDeck { Code = "LAN", Name = scene.Release, Icon = "gamepad", Color = "violet" };
        panel.Show(new TerminalView(Tabs(scene), null, groups, scene.Environments[0], Chosen, groups.SelectMany(group => group.Rows).First(row => row.Id == Chosen).Name,
            MainView.Terminal, null, null, DateTimeOffset.Now)
        {
            Persona = true,
            OfficeLine = new OfficeLineView(new SessionLine("LAN", 1, null, scene.Release, 3, 5), deck),
        });
        panel.ShowTerminalFramesForSnapshot(editor: false, Talk(scene));
        if (guard)
        {
            var asked = DateTimeOffset.Now.AddMinutes(-1).ToUnixTimeMilliseconds();
            panel.ShowGuardForSnapshot(
                new GuardAsk(Chosen, GuardKind.Push, "git push origin main", "C:/projects/lantern", asked),
                GuardWords.Where(scene.Environments[0], "C:/projects/lantern", "main"));
        }

        return panel;
    }

    private static TextBlock Talk(Scene scene)
    {
        var text = new TextBlock { FontFamily = (FontFamily)Application.Current.FindResource("Mono"), FontSize = 12, LineHeight = 17, Margin = new Thickness(6, 8, 6, 0) };
        foreach (var line in scene.Talk)
        {
            foreach (var piece in line)
            {
                text.Inlines.Add(new Run(piece[1]) { Foreground = Tone(piece[0]) });
            }

            text.Inlines.Add(new LineBreak());
        }

        return text;
    }

    private static Brush Tone(string tone) => tone switch
    {
        "claude" => new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x57)),
        "voice" => Tokens.Brush("VoiceInk"),
        "green" => Tokens.Brush("Positive"),
        "quiet" => Tokens.Brush("Muted"),
        _ => Tokens.Brush("Ink"),
    };

    private static TerminalPanel Office(Scene scene, string view, string folder)
    {
        var page = view == "spend" ? OfficePage.Dashboard : OfficePage.Plan;
        OfficeSnapshot.OpenDoors();
        OfficeDashboardView.TrySpend = view == "spend";
        var now = DateTimeOffset.Now;
        var limits = scene.Environments.Zip(scene.Limits).ToDictionary(
            pair => pair.First,
            pair => new LimitSnapshot(pair.First, LimitSource.StatusLine, now, [new LimitWindow(LimitKind.FiveHour, pair.Second, now.AddMinutes(70.5))]));
        var tabs = Tabs(scene);
        var office = OfficeSnapshot.Scene(Path.Combine(folder, "office-personal"), Path.Combine(folder, "office-work"), page, null,
            new OfficeLive(name => [new AgentLimit(AgentCatalog.ClaudeId, limits[name])], () => tabs[0].Sessions), (scene.Environments[0], scene.Environments[1]));
        var panel = Panel();
        panel.Show(new TerminalView(tabs, page, Groups(scene), scene.Environments[0], null, null, MainView.NoSessions, null, null, now)
        {
            Persona = true,
            OfficeLens = office.Lens,
        });
        panel.ShowOffice(office);
        return panel;
    }
}
