using System.IO;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// Brings every Claude Code folder in line with the persona switches (D-201, D-234).
///
/// What a folder should have is decided in Aiko.Core.PluginPlan; this class reads the files,
/// writes the marketplace and runs claude.exe. All of it happens on one background queue, one
/// folder after another: two claude processes writing the same settings.json would lose a change.
static class PluginSync
{
    private static AikoFolders Folders => ThisComputer.Folders;

    private static readonly object Gate = new();

    private static Task Pending = Task.CompletedTask;

    /// Checks every folder and changes only what differs. Reading three small files per folder is
    /// all it costs when nothing is to be done, so it is safe to call at startup.
    public static void Request(string why) => Enqueue(() => Reconcile(why, updatePersona: false));

    /// The persona text changed, for example the temperament: installed persona plugins take the
    /// new text for the next session.
    public static void PersonaChanged() => Enqueue(() => Reconcile("persona changed", updatePersona: true));

    /// For an environment that is going: its keys already left settings.json, and this takes out
    /// what Claude Code keeps in its own plugin files.
    public static void Remove(IReadOnlyCollection<string> folders, string why) =>
        Enqueue(() => RemoveFrom(folders, why, DateTimeOffset.MaxValue));

    /// For the uninstaller, which cannot wait long: stops at the deadline, whatever is left.
    public static void RemoveNow(IReadOnlyCollection<string> folders, DateTimeOffset deadline) =>
        RemoveFrom(folders, "uninstall", deadline);

    private static void Enqueue(Action work)
    {
        lock (Gate)
        {
            Pending = Pending.ContinueWith(_ =>
            {
                try
                {
                    work();
                }
                catch (Exception e)
                {
                    Log.Write($"plugins: sync failed with {e.GetType().Name}");
                }
            }, TaskScheduler.Default);
        }
    }

    private static void Reconcile(string why, bool updatePersona)
    {
        var environments = SettingsStore.LoadEnvironments();
        AgentPluginSync.Reconcile(environments);

        var folders = environments.Environments
            .SelectMany(e => e.ConfigDirectories.Select(folder => (Folder: folder, Environment: e, Desired: PluginPlan.Desired(e, SkillShelf.Skills))))
            .Select(p => (p.Folder, p.Environment, p.Desired, State: ReadState(p.Folder)))
            .ToList();

        // The permission for the memory tools goes with Aiko: on where she is on, off where she is
        // off. Where the rule is already right this only reads the file.
        // The permission for the Office tools goes with the Office of the environment, and a
        // second environment does not read the CLAUDE.md of the first (D-543).
        foreach (var folder in folders)
        {
            ClaudeSettingsFile.SetMemoryPermission(folder.Folder, folder.Environment.Persona);
            ClaudeSettingsFile.SetOfficePermission(folder.Folder, folder.Environment.OfficeFolder is not null);
            ClaudeSettingsFile.SetClaudeMdExclude(folder.Folder);
        }

        // With nothing wanted anywhere and nothing of ours installed, Aiko writes nothing at all.
        if (folders.All(f => f.Desired.Count == 0 && f.State.Installed.Count == 0 && f.State.Enabled.Count == 0))
        {
            return;
        }

        // A new command in the marketplace, for example after moving from a build folder to the
        // installed app, is not run again until it is accepted: an update with -y accepts it.
        if (!TryWriteMarketplace(out var marketplaceChanged, out var skillsChanged))
        {
            return;
        }

        updatePersona |= marketplaceChanged;

        var plans = folders
            .Select(p => (p.Folder, p.Desired, p.State, Hash: PersonaHash(p.Folder, p.Environment), OfficeHash: OfficeHash(p.Folder, p.Environment), RulesHash: RulesHash()))
            .Select(p => (p.Folder, p.State, p.Hash, p.OfficeHash, p.RulesHash, Steps: StepsFor(
                p.Desired,
                p.State,
                updatePersona || IsStale(PersonaPluginOutput.SyncedFile(Folders, p.Folder), p.Hash),
                marketplaceChanged || IsStale(OfficePlugin.SyncedFile(Folders, p.Folder), p.OfficeHash),
                marketplaceChanged || IsStale(RulesPlugin.SyncedFile(Folders, p.Folder), p.RulesHash),
                skillsChanged)))
            .Where(p => p.Steps.Count > 0)
            .ToList();

        if (plans.Count == 0)
        {
            return;
        }

        if (ClaudeLauncher.FindClaude() is not { } claude)
        {
            Log.Write("plugins: claude.exe not found, nothing changed");
            return;
        }

        var cli = new ClaudeCli(claude);
        foreach (var (folder, state, hash, officeHash, rulesHash, steps) in plans)
        {
            // The log keeps only the name of that folder (LogText): a trace of what moved it.
            if (state.MarketplaceFolder is { } elsewhere && steps.Any(step => step.Kind == PluginStepKind.AddMarketplace))
            {
                Log.Write($"plugins: the marketplace of {Path.GetFileName(folder)} stood in another place: '{elsewhere}'");
            }

            var results = PluginReconciler.Apply(cli, folder, steps);
            NoteSynced(PersonaPluginOutput.SyncedFile(Folders, folder), PersonaPlugin.Name, hash, results);
            NoteSynced(OfficePlugin.SyncedFile(Folders, folder), OfficePlugin.Name, officeHash, results);
            NoteSynced(RulesPlugin.SyncedFile(Folders, folder), RulesPlugin.Name, rulesHash, results);
            LogResults(why, folder, results);
        }
    }

    private static void RemoveFrom(IReadOnlyCollection<string> folders, string why, DateTimeOffset deadline)
    {
        var withPlugins = folders
            .Where(Directory.Exists)
            .Select(folder => (Folder: folder, Steps: PluginPlan.Removal(ReadState(folder))))
            .Where(p => p.Steps.Count > 0)
            .ToList();

        if (withPlugins.Count == 0)
        {
            return;
        }

        if (ClaudeLauncher.FindClaude() is not { } claude)
        {
            Log.Write($"plugins: {why}: claude.exe not found, the plugins stay turned off");
            return;
        }

        var cli = new ClaudeCli(claude);
        foreach (var (folder, steps) in withPlugins)
        {
            var results = PluginReconciler.Apply(cli, folder, steps, TimeProvider.System, deadline);

            // The command writes an empty enabledPlugins back into the file Aiko just cleaned.
            ClaudeSettingsFile.TidyAfterPluginRemoval(folder);
            LogResults(why, folder, results);
        }
    }

    /// The hash of the persona plugin this folder should have now, or null when the bridge is not
    /// found: then nothing is compared and nothing is noted.
    private static string? PersonaHash(string folder, AikoEnvironment environment) =>
        environment.Persona && BridgePath.Current() is { } bridge
            ? PersonaPlugin.ContentHash(PersonaPlugin.Files(SettingsStore.LoadPersona().Temperament, bridge))
            : null;

    /// The hash of the Office plugin, or null where the environment has no Office or the bridge is
    /// not found.
    private static string? OfficeHash(string folder, AikoEnvironment environment) =>
        environment.OfficeFolder is not null && BridgePath.Current() is { } bridge
            ? PersonaPlugin.ContentHash(OfficePlugin.Files(bridge, folder))
            : null;

    /// The hash of the rules plugin, the same for every environment; null when the bridge is not found.
    private static string? RulesHash() =>
        BridgePath.Current() is { } bridge ? PersonaPlugin.ContentHash(RulesPlugin.Files(bridge)) : null;

    private static bool IsStale(string syncedFile, string? hash) =>
        hash is not null && PersonaPluginOutput.NeedsUpdate(ReadIfThere(syncedFile), hash);

    /// Noted only after Claude Code took the plugin: a failed install or update is tried again.
    private static void NoteSynced(string path, string plugin, string? hash, IReadOnlyList<(PluginStep Step, CliResult Result)> results)
    {
        var id = AikoMarketplace.PluginId(plugin);
        var taken = results.Any(r => r.Result.Succeeded && r.Step.Target == id
            && r.Step.Kind is PluginStepKind.Install or PluginStepKind.Update);
        if (hash is null || !taken)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            AtomicFile.Replace(path, hash);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Not noted: the next sync updates the plugin once more, which costs a few seconds.
        }
    }

    private static void LogResults(string why, string folder, IReadOnlyList<(PluginStep Step, CliResult Result)> results)
    {
        var failed = results.Where(r => !r.Result.Succeeded).ToList();
        Log.Write($"plugins: {why}: {Path.GetFileName(folder)}: {string.Join(", ", results.Select(r => r.Step.Kind))}, {failed.Count} failed"
            + (failed.Count > 0 ? " (" + string.Join(", ", failed.Select(r => $"{r.Step.Kind} exit {r.Result.ExitCode}{(r.Result.TimedOut ? " timeout" : "")}")) + ")" : ""));
    }

    private static IReadOnlyList<PluginStep> StepsFor(IReadOnlySet<string> desired, PluginState state, bool updatePersona, bool updateOffice, bool updateRules, bool skillsChanged)
    {
        var steps = PluginPlan.Steps(desired, state, Folders.MarketplaceFolder).ToList();
        var persona = AikoMarketplace.PluginId(PersonaPlugin.Name);
        if (updatePersona && desired.Contains(persona) && state.Installed.Contains(persona))
        {
            steps.Add(new PluginStep(PluginStepKind.Update, persona));
        }

        var office = AikoMarketplace.PluginId(OfficePlugin.Name);
        if (updateOffice && desired.Contains(office) && state.Installed.Contains(office))
        {
            steps.Add(new PluginStep(PluginStepKind.Update, office));
        }

        var rules = AikoMarketplace.PluginId(RulesPlugin.Name);
        if (updateRules && desired.Contains(rules) && state.Installed.Contains(rules))
        {
            steps.Add(new PluginStep(PluginStepKind.Update, rules));
        }

        // The skills plugin got other files with a new Aiko: installed copies take the new version.
        var skills = AikoMarketplace.PluginId(SkillCatalog.PluginName);
        if (skillsChanged && desired.Contains(skills) && state.Installed.Contains(skills))
        {
            steps.Add(new PluginStep(PluginStepKind.Update, skills));
        }

        return steps;
    }

    private static PluginState ReadState(string folder) =>
        PluginState.Read(
            ReadIfThere(Path.Combine(folder, "settings.json")),
            ReadIfThere(Path.Combine(folder, "plugins", "installed_plugins.json")),
            ReadIfThere(Path.Combine(folder, "plugins", "known_marketplaces.json")));

    /// Written only when the text differs, so the marketplace folder is not touched for nothing.
    private static bool TryWriteMarketplace(out bool changed, out bool skillsChanged)
    {
        changed = false;
        skillsChanged = false;
        if (BridgePath.Current() is not { } bridge
            || AikoMarketplace.PersonaCommand(ThisComputer.Platform, bridge, Folders) is not { } command)
        {
            Log.Write("plugins: no command Claude Code would accept for the bridge path, nothing changed");
            return false;
        }

        try
        {
            skillsChanged = SkillShelf.CopyTo(Folders.MarketplaceFolder);

            var path = Folders.MarketplaceFile;
            var json = AikoMarketplace.Json(command, SkillShelf.Shipped, AikoMarketplace.OfficeCommand(ThisComputer.Platform, bridge, Folders), AikoMarketplace.RulesCommand(ThisComputer.Platform, bridge, Folders));
            var before = ReadIfThere(path);
            if (before != json)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                AtomicFile.Replace(path, json);
                changed = before is not null;
            }

            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write($"plugins: marketplace could not be written ({e.GetType().Name})");
            return false;
        }
    }

    private static string? ReadIfThere(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
