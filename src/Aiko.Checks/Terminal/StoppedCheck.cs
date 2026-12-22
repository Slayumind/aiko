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
/// removed at the end. Without Claude Code on this computer the check says SKIP.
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

        if (ClaudeLauncher.FindClaude() is null)
        {
            File.WriteAllLines(reportPath, ["SKIP Claude Code is not installed"]);
            return 0;
        }

        var work = CheckFolder.Fresh("stopped-check");
        var account = Path.Combine(work, ".claude");
        Directory.CreateDirectory(account);

        const string environment = "Check";
        var id = Guid.NewGuid().ToString();
        var settings = new EnvironmentSettings([new AikoEnvironment(environment, [account])]);
        var sessions = TerminalSessions.Empty
            .Add(id, environment, work, "agent", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), SessionKind.Agent)
            .MarkStarted(id)
            .Opened(id);

        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += (_, _) =>
        {
            try
            {
                var host = new TerminalHost(settings, sessions, _ => null, () => (null, null), keepsNothing: true);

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

    /// The flags of a command line and the word after each, for the report: no paths.
    private static string Flags(string line) =>
        string.Join(" ", line.Split(' ').Where(word => word.StartsWith("--", StringComparison.Ordinal)));
}
