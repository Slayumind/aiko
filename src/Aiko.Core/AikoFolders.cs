namespace Aiko.Core;

/// Where Aiko keeps its files on this computer.
///
/// The app, the bridge and the shim all read and write the same folders, and each of them used to
/// build the paths on its own. A name changed in one copy would split them quietly: the bridge
/// writing snapshots where the tray never looks. So the layout lives here, and each program only
/// says which system it runs on and where the user's two base folders are.
///
/// The names under the base folders are the same on both systems, so the Windows tray and the Mac
/// tray read the same file of the same environment (D-250). Only the bases differ:
/// %APPDATA% and %LOCALAPPDATA% on Windows, ~/Library/Application Support and ~/Library/Caches on
/// macOS.
public sealed record AikoFolders(PlatformConventions Platform, string SettingsBase, string LocalBase)
{
    public const string AppFolderName = "Aiko";

    /// Velopack keeps the installed app in this folder under the local base across updates, so a
    /// command that points into it never has to change. A changed command stops Claude Code from
    /// running it until the person accepts it again.
    public const string InstallFolderName = "Slayumind.Aiko";

    public static AikoFolders Windows(string appData, string localAppData) =>
        new(PlatformConventions.Windows, appData, localAppData);

    /// The person's choices go to Application Support, which Time Machine backs up, and what Aiko
    /// makes for itself to Caches, which macOS may empty (D-250).
    public static AikoFolders MacOS(string applicationSupport, string caches) =>
        new(PlatformConventions.MacOS, applicationSupport, caches);

    /// The person's choices: settings, environments, persona. Not a cache.
    public string SettingsFolder => Platform.Join(SettingsBase, AppFolderName);

    /// What Aiko makes for itself: snapshots, commands, plugins, the log.
    public string LocalFolder => Platform.Join(LocalBase, AppFolderName);

    public string SettingsFile => Platform.Join(SettingsFolder, "settings.json");

    public string EnvironmentsFile => Platform.Join(SettingsFolder, "environments.json");

    /// Its own file: the bridge reads the persona to build the plugin, and the shim does not need it.
    public string PersonaFile => Platform.Join(SettingsFolder, "persona.json");

    /// What Aiko remembers about the person. It sits with the choices and not in the cache: it is
    /// theirs, it is backed up with them, and macOS must not empty it.
    public string MemoryFile => Platform.Join(SettingsFolder, "memory.json");

    /// The sessions of the terminal: their names, folders and conversation ids. No text of a
    /// conversation is ever written there.
    public string TerminalFile => Platform.Join(SettingsFolder, "terminal.json");

    public string InstallIdFile => Platform.Join(SettingsFolder, "install-id");

    public string ReportedPeriodsFile => Platform.Join(SettingsFolder, "reported.json");

    /// The limit snapshots the bridge writes, one file per config folder.
    public string SnapshotsFolder => Platform.Join(LocalFolder, "environments");

    public string SnapshotFile(string snapshotName) => Platform.Join(SnapshotsFolder, snapshotName + ".json");

    /// A folder of its own, because the tray reads every file in the snapshots folder as a limit snapshot.
    public string ActivityFolder => Platform.Join(LocalFolder, "activity");

    /// The last hook event of each session of the terminal, and the settings with that hook.
    public string TerminalEventsFolder => Platform.Join(LocalFolder, "terminal");

    /// The questions of the hook before a command that cannot be undone, and the answers (D-594).
    public string PermissionsFolder => Platform.Join(LocalFolder, "permissions");

    /// Which long-term facts each session has got (MemoryGiven). A cache: losing it costs a repeated line.
    public string MemoryGivenFile => Platform.Join(LocalFolder, "memory-given.json");

    /// What each session already heard of its limit (LimitVoice), one file per environment.
    public string LimitVoiceFile(string name) => Platform.Join(LocalFolder, "limit-voice", name + ".json");

    /// The settings every session of the terminal starts with (TerminalHooks).
    public string TerminalHooksFile => Platform.Join(LocalFolder, "terminal-hooks.json");

    /// The pictures pasted into the editor of one session. The folder goes when the session is closed.
    public string PicturesFolder(string sessionId) => Platform.Join(LocalFolder, "pictures", sessionId);

    /// The pictures Aiko puts on its pin on the taskbar. Windows only.
    public string PinPicturesFolder => Platform.Join(LocalFolder, "pin");

    /// The last answers of the usage API.
    public string DirectCacheFolder => Platform.Join(LocalFolder, "direct");

    /// The folder in PATH with the shim and the launch commands.
    public string CommandsFolder => Platform.Join(LocalFolder, "bin");

    public string MarketplaceFolder => Platform.Join(LocalFolder, "marketplace");

    public string MarketplaceFile => AikoMarketplace.FileIn(Platform, MarketplaceFolder);

    /// The persona plugins the bridge builds, one folder per config folder inside.
    public string PersonaPluginsFolder => Platform.Join(LocalFolder, "plugins");

    public string LogFile => Platform.Join(LocalFolder, "log.txt");

    /// The speech models that are not inside Aiko, each downloaded when it is first chosen (D-313). They can
    /// be downloaded again, so they sit with what Aiko makes for itself.
    public string VoiceModelsFolder => Platform.Join(LocalFolder, "models");

    public string VoiceModelFile(Terminal.SpeechModel model) => Platform.Join(VoiceModelsFolder, model.FileName);

    /// The marks that the last message of a session was dictated (DictatedMark), one file per session.
    public string DictatedFolder => Platform.Join(LocalFolder, "dictated");

    /// The installed app itself, as Velopack lays it out. Windows only: on macOS the app is a
    /// bundle in /Applications and nothing under the base folders points at it.
    public string InstalledAppFolder => Platform.Join(LocalBase, InstallFolderName, "current");
}
