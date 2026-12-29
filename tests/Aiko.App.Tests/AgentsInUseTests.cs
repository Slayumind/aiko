using System.IO;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// Only an agent the person works with now makes Aiko tired (D-675): a session of it runs in the window, or
/// Claude Code works somewhere else and its hooks say so. Who counts is the rule of AgentLimit.Works; here the
/// parts of the shell have to bring the facts together and say when they change.
public sealed class AgentsInUseTests
{
    private const string Codex = "codex";

    [Fact]
    public void An_agent_with_no_session_here_is_not_in_use() => Window.Run(() =>
    {
        var watch = new AgentLimitsWatch(Dispatcher.CurrentDispatcher) { RunsHere = (_, _) => false, WorksOutside = _ => false };
        Assert.Equal([], InUse(watch, persona: true));

        watch.RunsHere = (environment, agent) => environment == "Main" && agent == Codex;
        Assert.Equal([Codex], InUse(watch, persona: true));

        watch.WorksOutside = _ => true;
        Assert.Equal([AgentCatalog.ClaudeId, Codex], InUse(watch, persona: true));
    });

    /// Without a persona no hook tells of the sessions outside, so nobody can say that Claude Code rests.
    [Fact]
    public void Without_a_persona_Claude_Code_always_counts() => Window.Run(() =>
    {
        var watch = new AgentLimitsWatch(Dispatcher.CurrentDispatcher) { RunsHere = (_, _) => false, WorksOutside = _ => false };
        Assert.Equal([AgentCatalog.ClaudeId], InUse(watch, persona: false));
    });

    [Fact]
    public void A_session_outside_counts_from_its_first_word_to_its_end() => Window.Run(() =>
    {
        using var home = new TestHome();
        using var player = new TrayMoodPlayer(Dispatcher.CurrentDispatcher);
        var environment = Environment(persona: true);
        var due = 0;
        player.LimitsDue += () => due++;
        player.Follow(new([environment]));
        Assert.False(player.WorksOutside(environment));

        Directory.CreateDirectory(ThisComputer.Folders.ActivityFolder);
        var name = SnapshotName.For(environment.ConfigDirectories[0]);
        var here = Path.Combine(ThisComputer.Folders.ActivityFolder, ActivityRecord.FileName(name, "here"));
        var outside = Path.Combine(ThisComputer.Folders.ActivityFolder, ActivityRecord.FileName(name, "outside"));

        File.WriteAllText(here, new ActivityRecord(name, SessionActivity.Working, DateTimeOffset.Now).ToJson());
        File.WriteAllText(outside, new ActivityRecord(name, SessionActivity.Working, DateTimeOffset.Now) { Outside = true }.ToJson());
        Until(() => due == 1);
        Assert.True(player.WorksOutside(environment));

        File.Delete(outside);
        Until(() => due == 2);
        Assert.False(player.WorksOutside(environment));
    });

    /// The bridge puts a new file over the old one after every turn: the session goes on and did not end.
    [Fact]
    public void A_new_file_over_the_old_one_is_not_the_end_of_the_session() => Window.Run(() =>
    {
        using var home = new TestHome();
        using var player = new TrayMoodPlayer(Dispatcher.CurrentDispatcher);
        var environment = Environment(persona: true);
        var name = SnapshotName.For(environment.ConfigDirectories[0]);
        Directory.CreateDirectory(ThisComputer.Folders.ActivityFolder);
        var path = Path.Combine(ThisComputer.Folders.ActivityFolder, ActivityRecord.FileName(name, "outside"));
        void Says(SessionActivity activity) =>
            AtomicFile.Replace(path, new ActivityRecord(name, activity, DateTimeOffset.Now) { Outside = true }.ToJson());

        Says(SessionActivity.Working);
        var due = 0;
        var faces = 0;
        player.LimitsDue += () => due++;
        player.FaceChanged += _ => faces++;
        player.Follow(new([environment]));

        for (var turn = 1; turn <= 5; turn++)
        {
            Says(turn % 2 == 0 ? SessionActivity.Done : SessionActivity.Waiting);
            Until(() => faces >= turn);
        }

        Assert.Equal(0, due);
        Assert.True(player.WorksOutside(environment));
    });

    /// A session that never said its end is not believed for longer than a day.
    [Fact]
    public void A_session_left_a_day_ago_does_not_count() => Window.Run(() =>
    {
        using var home = new TestHome();
        var environment = Environment(persona: true);
        var name = SnapshotName.For(environment.ConfigDirectories[0]);
        Directory.CreateDirectory(ThisComputer.Folders.ActivityFolder);
        File.WriteAllText(
            Path.Combine(ThisComputer.Folders.ActivityFolder, ActivityRecord.FileName(name, "old")),
            new ActivityRecord(name, SessionActivity.OutOfLimit, DateTimeOffset.Now.AddHours(-25)) { Outside = true }.ToJson());

        using var player = new TrayMoodPlayer(Dispatcher.CurrentDispatcher);
        player.Follow(new([environment]));
        Assert.False(player.WorksOutside(environment));
    });

    private static void Until(Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(5);
        while (!done() && DateTime.UtcNow < until)
        {
            Thread.Sleep(20);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }

        Assert.True(done());
    }

    private static string[] InUse(AgentLimitsWatch watch, bool persona) =>
        [.. watch.All(Environment(persona), null).Where(limit => limit.InUse).Select(limit => limit.Agent)];

    private static AikoEnvironment Environment(bool persona) =>
        new("Main", [@"C:\made-up\.claude"]) { Persona = persona, AgentFolders = new Dictionary<string, string> { [Codex] = @"C:\made-up\.codex" } };
}
