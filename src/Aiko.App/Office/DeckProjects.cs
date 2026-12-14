using System.IO;
using Aiko.Core.Office;

namespace Aiko.App;

/// What the folders of a deck hold for the links of its cards (D-644): their files and the decisions
/// of their logs. A repository right inside a folder of the deck counts as a folder too: the outer
/// one does not list its files. Read off the window's thread when a card opens (FolderCache).
static class DeckProjects
{
    /// A log longer than this is not one a person writes.
    private const long MostLog = 4 * 1024 * 1024;

    private static readonly FolderCache<DeckSources> Sources = new(key => Read(key.Split('\n')));

    /// The sources if they are ready, or none yet; ready is called once they are.
    public static DeckSources Get(OfficeDeck? deck, Action ready) =>
        deck?.Folders.Where(Directory.Exists).ToList() is { Count: > 0 } folders
            ? Sources.Get(string.Join('\n', folders), ready) ?? DeckSources.None
            : DeckSources.None;

    internal static DeckSources Read(IEnumerable<string> folders)
    {
        var read = folders.SelectMany(WithRepositories)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(folder => new FolderFiles(folder, ProjectFiles.Read(folder)))
            .ToList();
        return new DeckSources(read.SelectMany(Decisions), read, File.Exists);
    }

    private static IEnumerable<string> WithRepositories(string folder)
    {
        try
        {
            return [folder, .. Directory.EnumerateDirectories(folder).Where(inner => Path.Exists(Path.Combine(inner, ".git")))];
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            return [folder];
        }
    }

    private static IEnumerable<Decision> Decisions(FolderFiles folder)
    {
        foreach (var file in folder.Files.Where(DecisionLog.IsLog))
        {
            string text;
            try
            {
                var info = new FileInfo(Path.Combine(folder.Folder, file));
                if (!info.Exists || info.Length > MostLog)
                {
                    continue;
                }

                text = File.ReadAllText(info.FullName);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                continue;
            }

            foreach (var decision in DecisionLog.Read(text))
            {
                yield return decision;
            }
        }
    }
}
