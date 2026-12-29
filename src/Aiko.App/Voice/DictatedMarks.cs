using System.IO;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// Writes the mark that the message going to a session was dictated (DictatedMark). The hook of that
/// message takes it away.
static class DictatedMarks
{
    /// Called before the words go: the hook runs right after the Enter.
    public static void Write(string session) => Try(session, path =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        AtomicFile.Replace(path, DictatedMark.ToJson(DateTimeOffset.Now));
    });

    public static void Forget(string session) => Try(session, File.Delete);

    private static void Try(string session, Action<string> work)
    {
        if (TerminalEvent.FileName(session) is not { } file)
        {
            return;
        }

        try
        {
            work(Path.Combine(ThisComputer.Folders.DictatedFolder, file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Without the mark the agent reads the message as a typed one, as it did before.
        }
    }
}
