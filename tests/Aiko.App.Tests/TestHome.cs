using System.IO;

// The places of this computer are one for the process (ThisComputer), so the tests run in turn.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Aiko.App.Tests;

/// A home folder of its own for one test, empty at the start and deleted after it. Every store of
/// the app reads and writes there.
public sealed class TestHome : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "aiko-test-home-" + Guid.NewGuid().ToString("N"));

    public TestHome()
    {
        Directory.CreateDirectory(Root);
        ThisComputer.MoveTo(Root);

        // No test needs the real Claude Code: it is slow, and its files are not a test's to touch.
        ClaudeLauncher.Missing = true;
    }

    /// The watch of a store may still read a file it saw change: the folder goes a moment later.
    public void Dispose()
    {
        for (var tries = 0; ; tries++)
        {
            try
            {
                Directory.Delete(Root, recursive: true);
                return;
            }
            catch (IOException) when (tries < 20)
            {
                Thread.Sleep(50);
            }
        }
    }

    /// The files of the home, as paths inside it.
    public IReadOnlyList<string> Files() =>
        [.. Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(Root, file)).Order(StringComparer.Ordinal)];
}
