namespace Aiko.Core;

/// The line Aiko keeps in claudeMdExcludes of every environment but the first (D-543). Claude Code
/// reads CLAUDE.md in every folder above a session, and in the home folder it finds the file of
/// environment 1. A session of another environment then reads it as project instructions: twice,
/// when the environment has the same text of its own, or mixed with its own rules when the text
/// differs.
public static class ClaudeMdExclude
{
    /// The setting of Claude Code: glob patterns or absolute paths of CLAUDE.md files it skips.
    public const string Key = "claudeMdExcludes";

    public const string FileName = "CLAUDE.md";

    /// The end of every line of ours, whatever the home folder.
    private const string OurEnd = "/" + ClaudeConfigFolder.DefaultFolderName + "/" + FileName;

    /// The line for a config folder, or null when it needs none: environment 1 itself, and an
    /// environment without a CLAUDE.md of its own, which would otherwise lose the rules it reads
    /// now. A file that only links to the one of environment 1 is not its own.
    public static string? Wanted(string configFolder, string userProfile, bool ownFile)
    {
        var home = Slashed(userProfile);
        return ownFile && !string.Equals(Slashed(configFolder), home + "/" + ClaudeConfigFolder.DefaultFolderName, StringComparison.OrdinalIgnoreCase)
            ? home + OurEnd
            : null;
    }

    /// A line Aiko wrote, for this home folder or an old one.
    public static bool IsOurs(string? entry) =>
        entry is not null && entry.EndsWith(OurEnd, StringComparison.OrdinalIgnoreCase) && !entry.Contains('*');

    /// Forward slashes and no slash at the end: the form Claude Code matches the paths in.
    private static string Slashed(string path) => path.Replace('\\', '/').TrimEnd('/');
}
