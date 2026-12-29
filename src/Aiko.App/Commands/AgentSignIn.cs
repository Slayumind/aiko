using System.Diagnostics;
using System.IO;
using Aiko.Core;

namespace Aiko.App;

/// The sign-in of an agent beside Claude Code, done by its own program in the folder of one
/// environment. Aiko starts the program and reads only its exit code: what the program prints and
/// what it keeps in the folder are never read or logged (D-649).
static class AgentSignIn
{
    /// A program in the place of every agent beside Claude Code. Only Aiko.Checks sets it, to start a session
    /// of Codex on a computer without one.
    internal static string? StandIn { get; set; }

    /// Looked up at every start: the app of Codex moves its program with each version.
    public static string? Find(AgentDescription agent) =>
        StandIn ?? (agent.Account is { } account
            ? AgentAccounts.FindProgram(
                ThisComputer.Platform, account, ClaudeLauncher.FreshPath(), ThisComputer.Home,
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ClaudeLauncher.SafeExists, NewestFirst)
            : null);

    /// Whether the folder is signed in, as the program says.
    public static Task<bool> IsSignedIn(AgentDescription agent, string folder) =>
        Directory.Exists(folder) ? RunAsync(agent, folder, agent.Account!.Status, CancellationToken.None) : Task.FromResult(false);

    /// Opens the sign-in page in the browser and waits until the person is done there. False when
    /// the program gave up or was cancelled.
    public static Task<bool> SignIn(AgentDescription agent, string folder, CancellationToken cancel)
    {
        Directory.CreateDirectory(folder);
        return RunAsync(agent, folder, agent.Account!.SignIn, cancel);
    }

    /// Runs the program in the folder of an account; true when it ended well.
    internal static async Task<bool> RunAsync(AgentDescription agent, string folder, IReadOnlyList<string> arguments, CancellationToken cancel)
    {
        if (Find(agent) is not { } program)
        {
            return false;
        }

        var start = new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = ThisComputer.Home,
        };
        start.Environment[agent.ConfigVariable] = folder;

        try
        {
            using var process = Process.Start(start)!;

            // Read and dropped: a full pipe would stop the program.
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            try
            {
                await process.WaitForExitAsync(cancel).ConfigureAwait(false);
                return process.ExitCode == 0;
            }
            catch (OperationCanceledException)
            {
                // Only the program itself: the browser it opened belongs to the person.
                process.Kill();
                return false;
            }
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Write($"sign-in: {agent.Id} did not run ({e.GetType().Name})");
            return false;
        }
    }

    private static IReadOnlyList<string> NewestFirst(string place)
    {
        try
        {
            return [.. new DirectoryInfo(place).EnumerateDirectories().OrderByDescending(folder => folder.LastWriteTimeUtc).Select(folder => folder.FullName)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
