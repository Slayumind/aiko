namespace Aiko.Checks;

/// A temporary folder of its own for one run of a check. Two checks at once once shared a folder
/// of the same name, and one deleted it under the other.
static class CheckFolder
{
    /// A path no other run uses; the folder is not made.
    public static string Fresh(string name) =>
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"aiko-{name}-{Environment.ProcessId}-{Guid.NewGuid().ToString("N")[..8]}");
}
