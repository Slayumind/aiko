using System.IO;

namespace Aiko.Shared;

/// One writer at a time for a file that several programs change: the app, and the bridges of every
/// open session. Without it the slower one would undo the other's change.
static class FileGate
{
    /// The lock file: 80 tries, 25 ms apart, two seconds in all, as the Mac waits on flock.
    public static FileStream Take(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (attempt < 80)
            {
                Thread.Sleep(25);
            }
        }
    }
}
