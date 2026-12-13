using System.IO;

namespace Aiko.Checks;

/// The bridge a check may start: built from the sources of the real one, it keeps its files in the
/// home of the check (Aiko.Checks.Bridge).
static class CheckBridge
{
    /// The home of the check. A session of the terminal starts without the AIKO_ variables of the one
    /// around it (ClaudeLaunchPlan), so the name does not begin with them.
    public const string HomeVariable = "CHECK_HOME_OF_AIKO";

    /// Null when it is not built.
    public static string? Find()
    {
        for (var folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            var built = Path.Combine(folder, "src", "Aiko.Checks.Bridge", "bin");
            if (Directory.Exists(built))
            {
                return new DirectoryInfo(built).EnumerateFiles("Aiko.Checks.Bridge.exe", SearchOption.AllDirectories)
                    .OrderByDescending(file => file.LastWriteTimeUtc)
                    .FirstOrDefault()?.FullName;
            }
        }

        return null;
    }
}
