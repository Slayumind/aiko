using System.IO;
using Aiko.Core;

namespace Aiko.App;

/// What Aiko puts right once at every start, before or after the shell is on screen. None of it
/// draws anything: it repairs what an update or a reinstall left stale.
static class StartupChores
{
    /// Our own line goes stale on its own: reinstalling moves the bridge, and installing Git
    /// changes the shell the line has to be written for. A stale line runs nothing and says
    /// nothing about it, so it is put right at startup.
    ///
    /// Only lines that are already ours are touched. Somebody who answered "not now" in the wizard
    /// keeps that answer, and a settings file with no line of ours in it is not ours to write to.
    public static void RepairOurStatusLines()
    {
        if (BridgePath.Current() is not { } bridge)
        {
            return;
        }

        foreach (var environment in SettingsStore.LoadEnvironments().Environments)
        {
            foreach (var folder in environment.ConfigDirectories)
            {
                if (ClaudeSettingsFile.RepairBridge(folder, bridge).Changed)
                {
                    Log.Write($"our status line was stale in {Path.GetFileName(folder)} and was put right");
                }
            }
        }
    }

    /// What an update of Aiko brings with it and Claude Code does not pick up by itself.
    public static void RefreshPluginsAndCommands()
    {
        // An update can bring a new persona text or move the marketplace. When the persona is
        // off everywhere this reads a few files and does nothing else.
        PluginSync.Request("startup");

        // An update brings a new shim. The copy in PATH is refreshed, and only when the person
        // set commands up: the folder never appears on its own.
        if (CommandFolder.IsSetUp)
        {
            CommandFolder.Sync(SettingsStore.LoadEnvironments());
        }
    }

    /// An environment with its Office on has its folder (D-496, D-601). A file from before the
    /// question about the Office gets its answer here from what its Offices hold; then the folders
    /// are made, and the copy of the day is taken. Nothing is made without the answer yes.
    public static void PrepareOffices()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var (migrated, answered) = Aiko.Core.Office.OfficeConsent.Migrate(SettingsStore.LoadEnvironments(), HoldsWork);
        var (ensured, changed) = Aiko.Core.Office.OfficeFolders.Ensure(migrated, ThisComputer.Platform, home);
        if (answered || changed)
        {
            ensured = SettingsStore.SaveEnvironments(ensured);
            if (answered)
            {
                Log.Write($"office: the answer for an older file is {(ensured.OfficeWanted == true ? "yes, its Office holds work" : "open, its Office was empty")}");
                PluginSync.Request("office answered");
            }
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        foreach (var environment in ensured.Environments.Where(e => e.OfficeFolder is not null))
        {
            try
            {
                Directory.CreateDirectory(environment.OfficeFolder!);
                OfficeDisk.Backup(environment.OfficeFolder!, today);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"the Office folder of {environment.Name} could not be prepared: {e.GetType().Name}");
            }
        }
    }

    /// Whether an Office folder holds decks or cards: the work a person would lose without it.
    private static bool HoldsWork(string folder)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                return false;
            }

            // A spoiled file may hold work too: it is kept.
            var office = OfficeDisk.Read(folder, DateOnly.FromDateTime(DateTime.Now), out var spoiled).Office;
            return spoiled is not null || office.Decks.Count > 0 || office.Cards.Count > 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // An Office that cannot be read now may hold work: it is kept.
            Log.Write($"office: a folder could not be read for the answer: {e.GetType().Name}");
            return true;
        }
    }

    /// A session that never sent SessionEnd leaves its file behind (D-206). A day later it goes.
    public static void ClearStaleActivity()
    {
        var folder = ThisComputer.Folders.ActivityFolder;
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in new DirectoryInfo(folder).EnumerateFiles())
        {
            if (ActivityRecord.IsStale(file.LastWriteTimeUtc, DateTimeOffset.UtcNow))
            {
                try
                {
                    file.Delete();
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
