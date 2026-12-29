using System.IO;
using Aiko.Core;

namespace Aiko.Shared;

/// What the core needs to know about this Windows computer: how Windows names programs and lists
/// folders, and where Aiko's folders are. The core describes the rules; the app and the bridge fill
/// them in from this one file.
static class ThisComputer
{
    public static readonly PlatformConventions Platform = PlatformConventions.Windows;

    /// The home folder of the person.
    public static string Home { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// %APPDATA%, where other programs keep things Aiko looks at, such as the pins of the taskbar.
    public static string Roaming { get; private set; } = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    public static AikoFolders Folders { get; private set; } = AikoFolders.Windows(
        Roaming,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// Puts every place of the person under one folder, for the tests and the checks of the window:
    /// from here on Aiko reads and writes there, and the real files stay as they are. The programs
    /// started from here get the same home: Claude Code asked for its plain .claude folder looks it up
    /// there, and would find the real one. Nothing in the product calls it.
    internal static void MoveTo(string root)
    {
        Home = root;
        Environment.SetEnvironmentVariable("USERPROFILE", root);
        Roaming = Path.Combine(root, "AppData", "Roaming");
        MoveFolders(root);
    }

    /// Only the files Aiko keeps for itself go under the folder. The home stays, so the accounts and
    /// the projects of the person are still found.
    internal static void MoveFolders(string root) =>
        Folders = AikoFolders.Windows(Path.Combine(root, "AppData", "Roaming"), Path.Combine(root, "AppData", "Local"));

    public static readonly WindowsSystemFolders SystemFolders = new(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.Windows));
}
