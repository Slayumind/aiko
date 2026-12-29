using System.IO;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// Gives the skills of Aiko to the agents beside Claude Code, in the folder of each environment.
/// The agent installs them itself; Aiko fills a marketplace of plain folders and notes the versions
/// each folder took, so nothing runs when nothing changed. It runs on the queue of PluginSync.
static class AgentPluginSync
{
    private static string Market => Path.Combine(ThisComputer.Folders.LocalFolder, "agent-marketplace");

    public static void Reconcile(EnvironmentSettings settings)
    {
        var homes = settings.Environments
            .SelectMany(environment => environment.AgentFolders.Select(home => (Environment: environment, Agent: AgentCatalog.Find(home.Key), Folder: home.Value)))
            .Where(home => home.Agent?.Plugins is not null && Directory.Exists(home.Folder))
            .ToList();
        if (homes.Count == 0)
        {
            return;
        }

        var skills = SkillShelf.CopyMarked(Path.Combine(Market, SkillPlugin.FolderName, SkillCatalog.PluginName));
        WriteMarket();
        foreach (var (environment, agent, folder) in homes)
        {
            Bring(agent!, folder, AgentShelf.Wanted(environment, skills));

            // Tried here, off the window, so the first session does not wait for it.
            AgentSandbox.Works(agent!, folder);
        }
    }

    private static void Bring(AgentDescription agent, string folder, IReadOnlyDictionary<string, string> wanted)
    {
        var note = Path.Combine(Market, "taken-" + SnapshotName.For(folder) + ".txt");
        var commands = AgentShelf.Commands(agent.Plugins!, Market, AgentShelf.ReadNote(File.Exists(note) ? File.ReadAllText(note) : null), wanted);
        if (commands.Count == 0)
        {
            return;
        }

        foreach (var command in commands)
        {
            if (!AgentSignIn.RunAsync(agent, folder, command, CancellationToken.None).GetAwaiter().GetResult())
            {
                // No note: the next start of Aiko tries again.
                Log.Write($"plugins: {agent.Id} did not take its skills");
                return;
            }
        }

        AtomicFile.Replace(note, AgentShelf.Note(wanted));
        Log.Write($"plugins: {agent.Id} has {wanted.Count} plugins");
    }

    private static void WriteMarket()
    {
        Write(Path.Combine(Market, ".claude-plugin", "marketplace.json"), AgentShelf.Marketplace());
        foreach (var (path, text) in AgentShelf.OfficeFiles())
        {
            Write(Path.Combine(Market, SkillPlugin.FolderName, OfficePlugin.Name, path), text);
        }
    }

    private static void Write(string path, string text)
    {
        // By the bytes: read as text, the mark of UTF-8 would be gone.
        var bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
        if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            AtomicFile.Replace(path, bytes);
        }
    }
}
