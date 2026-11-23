using System.IO;

namespace Aiko.Shared;

/// The memory file on the disk, written the same way by the bridge and by the app. Hooks of several
/// sessions, the memory server and the settings window all read the file, change it and write it
/// back, so each of them holds the gate of the file while it does (FileGate).
static class MemoryDisk
{
    public static FileStream TakeLock(string memoryFile) => FileGate.Take(memoryFile);

    /// A file that was not a memory is kept as ".bad" before the new one takes its place, so a slip
    /// in a hand edit never costs the person their facts.
    public static void Write(string memoryFile, string json, bool keepBadFile)
    {
        if (keepBadFile && File.Exists(memoryFile))
        {
            File.Move(memoryFile, memoryFile + ".bad", overwrite: true);
        }

        AtomicFile.Replace(memoryFile, json);
    }
}
