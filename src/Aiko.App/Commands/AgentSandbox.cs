using System.Collections.Concurrent;
using Aiko.Core;

namespace Aiko.App;

/// Whether the sandbox of an agent that needs no administrator works on this computer: the agent
/// runs an empty command in it (AgentDescription.SandboxTry). Named where it is missing, it would
/// keep the agent from starting, so a start names it only after a good trial.
static class AgentSandbox
{
    /// A trial takes a quarter of a second; a start of a session never waits longer than this.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    /// The good trials of this run of Aiko. A new version of the program is tried anew, and so is
    /// another folder: a company may forbid the sandbox for its account.
    private static readonly ConcurrentDictionary<(string Program, string Folder), bool> Good = new();

    public static bool Works(AgentDescription agent, string folder)
    {
        if (agent.SandboxTry.Count == 0 || AgentSignIn.Find(agent) is not { } program)
        {
            return false;
        }

        if (Good.ContainsKey((program, folder)))
        {
            return true;
        }

        using var late = new CancellationTokenSource(Patience);
        var works = AgentSignIn.RunAsync(agent, folder, agent.SandboxTry, late.Token).GetAwaiter().GetResult();
        Log.Write($"sandbox: {agent.Id} {(works ? "works" : "is not there")}");
        if (works)
        {
            Good[(program, folder)] = true;
        }

        return works;
    }
}
