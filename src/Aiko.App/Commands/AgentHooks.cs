using System.Diagnostics;
using System.IO;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// Asks an agent whether the person let the hooks of Aiko run (HooksReview). Its server starts for one
/// question, with no window and no request to a model, and takes a fifth of a second.
static class AgentHooks
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// False also when the agent did not answer: then the person is asked, as before.
    public static async Task<bool> Trusted(AgentDescription agent, string account, string folder, IReadOnlyList<string> hooks)
    {
        if (agent.HooksServer.Count == 0 || hooks.Count == 0 || AgentSignIn.Find(agent) is not { } program)
        {
            return false;
        }

        var start = new ProcessStartInfo(program, [.. hooks, .. agent.HooksServer])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new System.Text.UTF8Encoding(false),
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            WorkingDirectory = ThisComputer.Home,
        };
        start.Environment[agent.ConfigVariable] = account;

        using var late = new CancellationTokenSource(Patience);
        try
        {
            using var process = Process.Start(start)!;
            try
            {
                // Read and dropped: a full pipe would stop the program.
                process.BeginErrorReadLine();
                foreach (var line in HooksReview.Lines(folder))
                {
                    await process.StandardInput.WriteLineAsync(line.AsMemory(), late.Token).ConfigureAwait(false);
                }

                await process.StandardInput.FlushAsync(late.Token).ConfigureAwait(false);
                while (await process.StandardOutput.ReadLineAsync(late.Token).ConfigureAwait(false) is { } answer)
                {
                    if (HooksReview.Trusted(answer) is { } trusted)
                    {
                        return trusted;
                    }
                }
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or OperationCanceledException)
        {
            Log.Write($"hooks: {agent.Id} did not answer ({e.GetType().Name})");
        }

        return false;
    }
}
