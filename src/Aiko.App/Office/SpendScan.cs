using System.IO;
using System.Text;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// The spend journal on disk (D-556): Aiko reads the journals of Claude Code of every environment
/// with an Office from where it stopped, and adds the counters to the files of the month beside that
/// Office. It runs when Aiko starts and when the spend view opens, off the window's thread, one run
/// at a time. What to count is decided in the core (SpendReader); here are only the files.
static class SpendScan
{
    private const int Block = 16 * 1024 * 1024;

    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    /// Reads what is new. A run that finds another one going waits for it and adds nothing twice.
    public static async Task RunAsync(EnvironmentSettings settings)
    {
        await OneAtATime.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(() => Run(settings)).ConfigureAwait(false);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    /// The counters of every environment with an Office, for the months of the last 30 days.
    public static IReadOnlyList<SpendCount> Load(IEnumerable<AikoEnvironment> environments, DateOnly today)
    {
        var months = new[] { today, today.AddDays(-30) }.Select(d => SpendJournal.FileName(d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))).Distinct();
        return [.. environments
            .Where(e => e.OfficeFolder is { } folder && Directory.Exists(folder))
            .SelectMany(e => months.SelectMany(month => SpendJournal.Read(ReadIfThere(Path.Combine(e.OfficeFolder!, month)))))];
    }

    private static void Run(EnvironmentSettings settings)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        foreach (var environment in settings.Environments.Where(e => e.OfficeFolder is { } folder && Directory.Exists(folder)))
        {
            try
            {
                RunFor(environment, today);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"spend: {environment.Name} not read ({e.GetType().Name})");
            }
        }
    }

    private static void RunFor(AikoEnvironment environment, DateOnly today)
    {
        var folder = environment.OfficeFolder!;
        var placesFile = Path.Combine(folder, SpendJournal.ReadFileName);
        var places = SpendJournal.ReadPlaces(ReadIfThere(placesFile)).ToDictionary(p => p.Key, p => p.Value);
        // A spoiled Office reads as empty: the spend still counts, by folder, without decks.
        var office = OfficeDisk.Read(folder, today, out _).Office;
        var added = new List<SpendCount>();
        var start = SpendJournal.Start.ToDateTime(TimeOnly.MinValue);

        foreach (var file in environment.ConfigDirectories
            .Select(dir => Path.Combine(dir, "projects"))
            .Where(Directory.Exists)
            .SelectMany(projects => Directory.EnumerateFiles(projects, "*.jsonl", SearchOption.AllDirectories))
            .Where(file => File.GetLastWriteTime(file) >= start))
        {
            var place = places.GetValueOrDefault(file) ?? new SpendPlace();
            var agent = AgentOf(file);
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

            // A file shorter than where the reading stopped was written anew: it is read from the start.
            if (stream.Length < place.Offset)
            {
                place = new SpendPlace();
            }

            stream.Position = place.Offset;
            var buffer = new byte[Block];
            int read;
            var kept = 0;
            while ((read = stream.Read(buffer, kept, buffer.Length - kept)) > 0)
            {
                var length = kept + read;
                var whole = SpendReader.WholeLines(buffer.AsSpan(0, length));
                if (whole == 0)
                {
                    // One line longer than a block: it is left for no one, as Claude Code writes none.
                    kept = length == buffer.Length ? 0 : length;
                    continue;
                }

                var result = SpendReader.Read(new SpendChunk(Encoding.UTF8.GetString(buffer, 0, whole), whole, place, agent), environment.Name, office);
                added.AddRange(result.Counts);
                place = result.Next;
                Buffer.BlockCopy(buffer, whole, buffer, 0, length - whole);
                kept = length - whole;
            }

            places[file] = place;
        }

        foreach (var month in added.GroupBy(c => SpendJournal.FileName(c.Day)))
        {
            var path = Path.Combine(folder, month.Key);
            WriteAtomically(path, SpendJournal.Write(SpendJournal.Merge(SpendJournal.Read(ReadIfThere(path)), month)));
        }

        WriteAtomically(placesFile, SpendJournal.WritePlaces(places));
    }

    /// The type of a subagent, from the file Claude Code keeps beside its journal; null for a session.
    private static string? AgentOf(string file)
    {
        if (!string.Equals(Path.GetFileName(Path.GetDirectoryName(file)), "subagents", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var meta = Path.ChangeExtension(file, null) + ".meta.json";
        return SpendJournal.AgentType(ReadIfThere(meta)) ?? "subagent";
    }

    private static string? ReadIfThere(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void WriteAtomically(string path, string text)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, text, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }
}
