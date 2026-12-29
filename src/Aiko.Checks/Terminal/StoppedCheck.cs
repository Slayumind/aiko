using System.IO;
using System.Windows;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// --try-stopped report.txt: Continue on a stopped Claude Code starts it again with the conversation
/// it can come back to. The twin of StoppedCheck.swift for the part that decides: the real window
/// builds the command line of a started session in a fresh account folder, first with nothing saved,
/// then with the file of the conversation. Nothing starts, nothing goes to the model; the folder is
/// removed at the end. Without Claude Code on this computer the check says SKIP. Before that, a session
/// whose folder is gone: the very first drawing says so in the strip and in the list. And a session of Codex,
/// with a small program of Windows in its place: its limit counts from the start of the session to its close.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class StoppedCheck
{
    public static int Run(string reportPath)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok, string detail = "")
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? $" ({detail})" : "")}");
        }

        var work = CheckFolder.Fresh("stopped-check");
        var account = Path.Combine(work, ".claude");
        Directory.CreateDirectory(account);

        const string environment = "Check";
        var id = Guid.NewGuid().ToString();
        var settings = new EnvironmentSettings([new AikoEnvironment(environment, [account])]);
        TerminalSessions Started(TerminalSessions before, string session, string folder) => before
            .Add(session, environment, folder, "agent", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), SessionKind.Agent)
            .MarkStarted(session)
            .Opened(session);
        var sessions = Started(TerminalSessions.Empty, id, work);

        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += (_, _) =>
        {
            try
            {
                var host = new TerminalHost(settings, sessions, _ => null, keepsNothing: true);

                var gone = Guid.NewGuid().ToString();
                var lost = new TerminalHost(settings, Started(TerminalSessions.Empty, gone, Path.Combine(work, "gone")), _ => null, keepsNothing: true).ViewForCheck();
                var row = lost.Groups.SelectMany(group => group.Rows).Single(row => row.Id == gone);
                Check("a folder that is gone: the first drawing says why", lost is { Problem: StartProblem.FolderGone, Terminal: null, Stopped: false });
                Check("a folder that is gone: the row is a problem, not a sleep", row.State == RowState.Stopped && SessionRows.Says(row) == Strings.TerminalRowNotStarted, $"{row.State}, {SessionRows.Says(row)}");

                CodexCounts(work, account, Check);

                if (ClaudeLauncher.FindClaude() is null)
                {
                    report.Add("SKIP Claude Code is not installed");
                    return;
                }

                // Claude Code ended before the first message: nothing is saved, so Continue starts a
                // new conversation with the same id. --resume would end at once with "No conversation found".
                var empty = host.LaunchLineForCheck(id) ?? "";
                Check("nothing saved: Continue starts a new conversation", empty.Contains($"--session-id {id}", StringComparison.Ordinal), Flags(empty));
                Check("nothing saved: Continue does not resume", !empty.Contains("--resume", StringComparison.Ordinal), Flags(empty));

                // The account folder with other conversations is still no conversation of this session.
                Directory.CreateDirectory(Path.Combine(account, "projects", "-other"));
                File.WriteAllText(Path.Combine(account, "projects", "-other", $"{Guid.NewGuid()}.jsonl"), "{}\n");
                var others = host.LaunchLineForCheck(id) ?? "";
                Check("conversations of others: Continue starts a new conversation", !others.Contains("--resume", StringComparison.Ordinal), Flags(others));

                // Once the file of the conversation is there, Continue comes back to it.
                var folder = Path.Combine(account, "projects", "-check-folder");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, $"{id}.jsonl"), "{}\n");
                var saved = host.LaunchLineForCheck(id) ?? "";
                Check("saved: Continue resumes the conversation", saved.Contains($"--resume {id}", StringComparison.Ordinal), Flags(saved));
            }
            catch (Exception e)
            {
                Check("the check ran to the end", false, e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                File.WriteAllLines(reportPath, report);
                try
                {
                    Directory.Delete(work, recursive: true);
                }
                catch (IOException)
                {
                    // A folder left in the temporary folder holds nothing of the person.
                }

                application.Shutdown(failed ? 1 : 0);
            }
        };
        return application.Run();
    }

    /// The limit of an agent counts while a session of it is open (D-675), and the window says when that changes.
    private static void CodexCounts(string work, string account, Action<string, bool, string> check)
    {
        const string codex = "codex";
        AgentSignIn.StandIn = Path.Combine(Environment.SystemDirectory, "where.exe");
        var environment = new AikoEnvironment("Check", [account]) { AgentFolders = new Dictionary<string, string> { [codex] = Path.Combine(work, ".codex") } };
        var id = Guid.NewGuid().ToString();
        var sessions = TerminalSessions.Empty
            .Add(id, environment.Name, work, "agent", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), SessionKind.Agent, codex)
            .Opened(id);
        var limits = new AgentLimitsWatch(Application.Current.Dispatcher);
        bool InUse() => limits.All(environment, null).Single(limit => limit.Agent == codex).InUse;

        var host = new TerminalHost(new EnvironmentSettings([environment]), sessions, _ => null, keepsNothing: true, agentLimits: limits);
        var said = 0;
        host.AgentsInUseChanged += () => said++;
        check("a session of Codex not started yet: its limit does not count", !InUse(), "");
        // Started as for a drawing; the window is not shown, so a change of the list makes it look.
        host.ViewForCheck();
        host.RenameForCheck(id, "renamed");
        check("a session of Codex runs: its limit counts, and the window says so", InUse() && said == 1, $"said {said}");
        host.CloseForCheck(id);
        check("the last session of Codex is closed: its limit does not count any more", !InUse() && said == 2, $"said {said}");
    }

    /// The flags of a command line and the word after each, for the report: no paths.
    private static string Flags(string line) =>
        string.Join(" ", line.Split(' ').Where(word => word.StartsWith("--", StringComparison.Ordinal)));
}
