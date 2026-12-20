using System.IO;
using Aiko.Core;

namespace Aiko.App;

/// The environments while the settings window is open.
///
/// There is no Save button (D-179): every change comes through Commit, which writes the file and
/// puts the change into effect outside Aiko right away. What a change means for the list is decided
/// in Aiko.Core.EnvironmentEdits; this class only does the writing.
public sealed class EnvironmentsEditor
{
    private static HashSet<string> PersonaSwitches(EnvironmentSettings settings) =>
        settings.Environments.Where(e => e.Persona).SelectMany(e => e.ConfigDirectories).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static HashSet<string> OfficeSwitches(EnvironmentSettings settings) =>
        settings.Environments.Where(e => e.OfficeFolder is not null).SelectMany(e => e.ConfigDirectories).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static string Home => ThisComputer.Home;

    public EnvironmentSettings Current { get; private set; } = SettingsScene.EnvironmentsFile is { } made
        ? EnvironmentSettings.FromJson(File.ReadAllText(made))
        : SettingsStore.LoadEnvironments();

    /// Raised after every change that was saved.
    public event Action? Changed;

    /// Installed commands are known to terminals and scripts, so a rename leaves them alone (D-180).
    public bool CommandsInstalled => CommandFolder.IsSetUp;

    /// The line in the log names the change, never the environment: names are the person's own words.
    public void Commit(EnvironmentSettings next, string what)
    {
        if (ReferenceEquals(next, Current))
        {
            return;
        }

        var before = Current;
        Current = next;

        // A snapshot draws made-up environments: they are never written over the person's own.
        if (SettingsScene.EnvironmentsFile is not null)
        {
            Changed?.Invoke();
            return;
        }

        // What is written has the Office folder of a new environment: keep that, so its page
        // shows the Office block at once.
        next = SettingsStore.SaveEnvironments(next);
        Current = next;

        if (CommandFolder.IsSetUp && !Commands(before).SetEquals(Commands(next)))
        {
            CommandFolder.Sync(next);
        }

        if (!HasBindings(before) && HasBindings(next))
        {
            AddReminderHooks(next);
        }

        if (!PersonaSwitches(before).SetEquals(PersonaSwitches(next)))
        {
            PluginSync.Request("persona switched");
        }
        else if (!OfficeSwitches(before).SetEquals(OfficeSwitches(next)))
        {
            // The Office plugin and the permission of its tools follow the Office folder (D-601).
            PluginSync.Request("office switched");
        }
        else if (before.Environments.Sum(e => e.AgentFolders.Count) != next.Environments.Sum(e => e.AgentFolders.Count))
        {
            PluginSync.Request("an agent connected");
        }

        Log.Write($"settings: {what}");
        Changed?.Invoke();
    }

    /// Takes Aiko's line out of the environment's folder first, then the environment out of the
    /// list. Returns whether the folder went to the Recycle Bin.
    public bool Remove(string environment, bool toRecycleBin)
    {
        if (Current.Environments.FirstOrDefault(e => e.Name == environment) is not { } removed
            || !EnvironmentEdits.CanRemove(Current, environment, Home))
        {
            return false;
        }

        foreach (var folder in removed.ConfigDirectories)
        {
            ClaudeSettingsFile.RemoveAiko(folder);
        }

        Commit(EnvironmentEdits.Remove(Current, environment, Home), "removed an environment");

        // A folder in the Recycle Bin took its plugins with it. Only a folder that stayed gets
        // claude.exe, so it never writes into a folder that is being moved.
        var recycled = toRecycleBin && removed.ConfigDirectories.All(RecycleBin.Send);
        if (!recycled)
        {
            PluginSync.Remove(removed.ConfigDirectories, "removed an environment");
        }

        return recycled;
    }

    /// Reads the file again after the checklist wrote it.
    public void Reload()
    {
        Current = SettingsStore.LoadEnvironments();
        Changed?.Invoke();
    }

    /// Takes back everything Aiko set up for the environments and forgets them. The accounts stay in
    /// their folders.
    public void StartOver(bool recycleSecond)
    {
        var before = Current;
        foreach (var folder in before.Environments.SelectMany(e => e.ConfigDirectories))
        {
            ClaudeSettingsFile.RemoveAiko(folder);
        }

        EnvironmentSetup.Undo();
        Current = SettingsStore.SaveEnvironments(EnvironmentSettings.Empty);
        Log.Write("settings: started over");

        var recycled = recycleSecond && before.Second(Home) is { } second ? second.ConfigDirectories : [];
        foreach (var folder in recycled)
        {
            RecycleBin.Send(folder);
        }

        // The persona file stays: the temperament and the skills are kept for next time.
        PluginSync.Remove(
            before.Environments.SelectMany(e => e.ConfigDirectories).Except(recycled, StringComparer.OrdinalIgnoreCase).ToList(),
            "started over");

        Changed?.Invoke();
    }

    private static HashSet<string> Commands(EnvironmentSettings settings) =>
        settings.Environments.Select(e => e.Command).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool HasBindings(EnvironmentSettings settings) =>
        settings.Environments.Any(e => e.ProjectFolders.Count > 0);

    /// The reminder goes only where the person already let Aiko write its line: a folder they said
    /// "not now" to is not ours to change.
    private static void AddReminderHooks(EnvironmentSettings settings)
    {
        if (BridgePath.Current() is not { } bridge)
        {
            return;
        }

        foreach (var folder in settings.Environments.SelectMany(e => e.ConfigDirectories).Where(ClaudeSettingsFile.HasOurLine))
        {
            ClaudeSettingsFile.AddSessionHook(folder, bridge);
        }
    }
}
