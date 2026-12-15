namespace Aiko.Checks;

/// A temporary folder of its own for one run of a check. Two checks at once once shared a folder
/// of the same name, and one deleted it under the other.
static class CheckFolder
{
    /// The log of every check, kept after its home is gone: tools/check-shell.sh reads it.
    public static string KeptLog => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aiko-checks", "log.txt");

    /// A path no other run uses; the folder is not made.
    public static string Fresh(string name) =>
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"aiko-{name}-{Environment.ProcessId}-{Guid.NewGuid().ToString("N")[..8]}");
}
