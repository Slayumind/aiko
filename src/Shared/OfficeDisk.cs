using System.IO;
using Aiko.Core.Office;

namespace Aiko.Shared;

/// The Office of one environment on the disk: office.json and archive.json in its folder, and the
/// daily copies in backups/. The app and the bridges of every session change it, each under the
/// gate of office.json. The rules are in the core; this file only reads, writes and copies.
static class OfficeDisk
{
    /// The Office as it is now, with focus brought to today. Nothing is written.
    public static OfficeBook Read(string folder, DateOnly today)
    {
        var book = ReadRaw(folder, out _, out _);
        return book with { Office = OfficeDay.Roll(book.Office, today) };
    }

    /// One change made to what the files hold now. The files are written only when the change
    /// gave a different text; a spoiled file is kept as .bad before it is written over.
    public static T Change<T>(string folder, DateOnly today, Func<OfficeBook, (OfficeBook Book, T Result)> change)
    {
        var officePath = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
        var archivePath = OfficeFolders.ArchivePath(ThisComputer.Platform, folder);
        using var gate = FileGate.Take(officePath);

        var before = ReadRaw(folder, out var officeSpoiled, out var archiveSpoiled);
        var (after, result) = change(before with { Office = OfficeDay.Roll(before.Office, today) });

        WriteIfChanged(officePath, OfficeFile.Write(before.Office), OfficeFile.Write(after.Office), officeSpoiled);
        WriteIfChanged(archivePath, OfficeFile.Write(before.Archive), OfficeFile.Write(after.Archive), archiveSpoiled);
        return result;
    }

    /// The change of the Office alone, the way most changes go.
    public static OfficeResult Change(string folder, DateOnly today, Func<OfficeData, OfficeResult> change) =>
        Change(folder, today, book =>
        {
            var result = change(book.Office);
            return (book with { Office = result.Office }, result);
        });

    /// Makes today's copy once and removes the copies older than 30 days.
    public static void Backup(string folder, DateOnly today)
    {
        var backups = OfficeFolders.BackupsPath(ThisComputer.Platform, folder);
        var officePath = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
        if (!File.Exists(officePath))
        {
            return;
        }

        Directory.CreateDirectory(backups);
        var plan = OfficeBackups.Plan(Directory.EnumerateFiles(backups).Select(Path.GetFileName)!, today);
        if (plan.MakeToday)
        {
            using var gate = FileGate.Take(officePath);
            CopyIfThere(officePath, Path.Combine(backups, OfficeBackups.OfficeName(today)));
            CopyIfThere(OfficeFolders.ArchivePath(ThisComputer.Platform, folder), Path.Combine(backups, OfficeBackups.ArchiveName(today)));
        }

        foreach (var name in plan.Remove)
        {
            File.Delete(Path.Combine(backups, name));
        }
    }

    public static IReadOnlyList<OfficeBackup> Backups(string folder)
    {
        var backups = OfficeFolders.BackupsPath(ThisComputer.Platform, folder);
        return Directory.Exists(backups)
            ? OfficeBackups.Available(Directory.EnumerateFiles(backups).Select(Path.GetFileName)!)
            : [];
    }

    /// Brings the Office back from a copy. Today's copy is made first, so the Office as it was
    /// before the restore can be brought back too.
    public static void Restore(string folder, OfficeBackup backup, DateOnly today)
    {
        Backup(folder, today);
        var backups = OfficeFolders.BackupsPath(ThisComputer.Platform, folder);
        var officePath = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
        using var gate = FileGate.Take(officePath);
        AtomicFile.Replace(officePath, File.ReadAllText(Path.Combine(backups, backup.OfficeName)));
        var archivePath = OfficeFolders.ArchivePath(ThisComputer.Platform, folder);
        AtomicFile.Replace(archivePath, backup.ArchiveName is { } archive
            ? File.ReadAllText(Path.Combine(backups, archive))
            : OfficeFile.Write(OfficeArchive.Empty));
    }

    private static OfficeBook ReadRaw(string folder, out bool officeSpoiled, out bool archiveSpoiled)
    {
        var office = OfficeFile.ReadOffice(ReadText(OfficeFolders.OfficePath(ThisComputer.Platform, folder)));
        var archive = OfficeFile.ReadArchive(ReadText(OfficeFolders.ArchivePath(ThisComputer.Platform, folder)));
        officeSpoiled = office.Spoiled;
        archiveSpoiled = archive.Spoiled;
        return new OfficeBook(office.Value, archive.Value);
    }

    private static string? ReadText(string path) => File.Exists(path) ? File.ReadAllText(path) : null;

    private static void WriteIfChanged(string path, string before, string after, bool spoiled)
    {
        // A file nobody changed stays as it is, a spoiled one too: it is set aside only when there
        // is something new to put in its place.
        if (before == after)
        {
            return;
        }

        if (spoiled && File.Exists(path))
        {
            File.Move(path, path + ".bad", overwrite: true);
        }

        AtomicFile.Replace(path, after);
    }

    private static void CopyIfThere(string from, string to)
    {
        if (File.Exists(from))
        {
            File.Copy(from, to, overwrite: true);
        }
    }
}
