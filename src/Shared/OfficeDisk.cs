using System.IO;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.Shared;

/// A change was written into one Office file and not into the other: the cards it moved may be in
/// both files now, never in none (OfficeArchiving.ArchiveFirst).
sealed class OfficePartlyWrittenException(string written, string notWritten, Exception inner)
    : IOException($"{written} was written, {notWritten} was not", inner)
{
    public string Written { get; } = written;

    public string NotWritten { get; } = notWritten;
}

/// The Office of one environment on the disk: office.json and archive.json in its folder, and the
/// daily copies in backups/. The app and the bridges of every session change it, each under the
/// gate of office.json. The rules are in the core; this file only reads, writes and copies.
static class OfficeDisk
{
    /// The Office as it is now, with focus brought to today, and the name of the file that could not
    /// be read as an Office (office.json or archive.json), or null. Nothing is written. A spoiled
    /// file reads as empty, so every caller decides what to do with it: there is no read without it.
    public static OfficeBook Read(string folder, DateOnly today, out string? spoiled)
    {
        var book = ReadRaw(folder, out var officeSpoiled, out var archiveSpoiled);
        spoiled = officeSpoiled ? OfficeFile.OfficeName : archiveSpoiled ? OfficeFile.ArchiveName : null;
        return book with { Office = OfficeDay.Roll(book.Office, today) };
    }

    /// One change made to what the files hold now. Spoiled names the file that could not be read
    /// as an Office (office.json or archive.json), or is null. A file is written only when the
    /// change asks for it (OfficeFile.NeedsWrite); a spoiled one is copied under a .bad name before
    /// it is written over. The first write of a day makes the daily copy first.
    public static T Change<T>(string folder, DateOnly today, Func<OfficeBook, string?, (OfficeBook Book, T Result)> change)
    {
        var officePath = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
        var archivePath = OfficeFolders.ArchivePath(ThisComputer.Platform, folder);
        using var gate = FileGate.Take(officePath);

        var before = ReadRaw(folder, out var officeSpoiled, out var archiveSpoiled);
        var rolled = before with { Office = OfficeDay.Roll(before.Office, today) };
        var spoiled = officeSpoiled ? OfficeFile.OfficeName : archiveSpoiled ? OfficeFile.ArchiveName : null;
        var (changed, result) = change(rolled, spoiled);

        // Every write keeps the history of the links of sessions (D-611).
        var after = changed with { Office = SessionHistory.Follow(rolled.Office, changed.Office, DateTimeOffset.Now) };

        var office = new Write(officePath, OfficeFile.Write(after.Office), officeSpoiled,
            OfficeFile.NeedsWrite(OfficeFile.Write(before.Office), OfficeFile.Write(rolled.Office), OfficeFile.Write(after.Office), officeSpoiled));
        var archiveText = OfficeFile.Write(after.Archive);
        var archive = new Write(archivePath, archiveText, archiveSpoiled,
            OfficeFile.NeedsWrite(OfficeFile.Write(before.Archive), OfficeFile.Write(before.Archive), archiveText, archiveSpoiled));
        if (!office.Needed && !archive.Needed)
        {
            return result;
        }

        CopyToday(folder, today);
        WriteInOrder(OfficeArchiving.ArchiveFirst(before.Archive, after.Archive) ? [archive, office] : [office, archive]);
        return result;
    }

    /// The read of the window: null when the files could not be read. Trouble says in the words
    /// of the window what is wrong, also with a book that was read: a spoiled file reads as empty.
    public static OfficeBook? TryRead(string folder, DateOnly today, out string? trouble)
    {
        try
        {
            var book = Read(folder, today, out var spoiled);
            trouble = spoiled is null ? null : string.Format(Strings.OfficeSpoiled, spoiled);
            return book;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            trouble = Strings.OfficeUnread;
            return null;
        }
    }

    /// The Offices of the other environments, only read, for the count of both environments and
    /// the day plan (D-491). One rule for every caller: an environment whose office.json is not
    /// there, cannot be read or is spoiled is skipped, so it adds neither cards nor a norm.
    public static IReadOnlyList<DayPlanOffice> ReadOthers(IEnumerable<AikoEnvironment> others, DateOnly today) =>
        others
            .Select(other => other.OfficeFolder is { } folder && ReadOther(folder, today) is { } office
                ? new DayPlanOffice(other.Name, office, Here: false)
                : null)
            .OfType<DayPlanOffice>()
            .ToList();

    /// One Office of another environment by the rule of ReadOthers, or null when it is skipped.
    public static OfficeData? ReadOther(string folder, DateOnly today)
    {
        try
        {
            var path = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
            if (!File.Exists(path))
            {
                return null;
            }

            var office = OfficeFile.ReadOffice(File.ReadAllText(path));
            return office.Spoiled ? null : OfficeDay.Roll(office.Value, today);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// The change of the window: null when it was not made, and Trouble says why in its words. A
    /// spoiled file is not written over, as the agent tools do not (OfficeServer.SpoiledReply); a
    /// change written into one file and not the other names both, as the bridge does
    /// (OfficeServer.PartlyWrittenReply).
    public static T? TryChange<T>(string folder, DateOnly today, Func<OfficeBook, (OfficeBook Book, T Result)> change, out string? trouble)
        where T : class
    {
        string? spoiled = null;
        try
        {
            var result = Change(folder, today, (OfficeBook book, string? file) =>
            {
                spoiled = file;
                return file is null ? change(book) : (book, null!);
            });
            trouble = spoiled is null ? null : string.Format(Strings.OfficeSpoiled, spoiled);
            return spoiled is null ? result : null;
        }
        catch (OfficePartlyWrittenException e)
        {
            trouble = string.Format(Strings.OfficePartlyWritten, e.Written, e.NotWritten);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            trouble = Strings.OfficeBusy;
            return null;
        }
    }

    /// Makes today's copy once and removes the copies older than 30 days. Aiko calls it when it
    /// starts; the first change of a day does the same under its own gate.
    public static void Backup(string folder, DateOnly today)
    {
        using var gate = FileGate.Take(OfficeFolders.OfficePath(ThisComputer.Platform, folder));
        CopyToday(folder, today);
    }

    public static IReadOnlyList<OfficeBackup> Backups(string folder)
    {
        var backups = OfficeFolders.BackupsPath(ThisComputer.Platform, folder);
        return Directory.Exists(backups)
            ? OfficeBackups.Available(Directory.EnumerateFiles(backups).Select(Path.GetFileName)!)
            : [];
    }

    /// Brings the Office back from a copy. The Office as it is now is copied first into a copy of
    /// its own, so the work of the day can be brought back too.
    public static void Restore(string folder, OfficeBackup backup, DateOnly today)
    {
        var backups = OfficeFolders.BackupsPath(ThisComputer.Platform, folder);
        var officePath = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
        var archivePath = OfficeFolders.ArchivePath(ThisComputer.Platform, folder);
        using var gate = FileGate.Take(officePath);

        var office = File.ReadAllText(Path.Combine(backups, backup.OfficeName));
        var archive = backup.ArchiveName is { } name ? File.ReadAllText(Path.Combine(backups, name)) : OfficeFile.Write(OfficeArchive.Empty);
        if (File.Exists(officePath) || File.Exists(archivePath))
        {
            Directory.CreateDirectory(backups);
            var kept = OfficeBackups.BeforeRestore(Names(backups), today);
            CopyIfThere(officePath, Path.Combine(backups, kept.OfficeName));
            CopyIfThere(archivePath, Path.Combine(backups, kept.ArchiveName!));
        }

        AtomicFile.Replace(officePath, office);
        AtomicFile.Replace(archivePath, archive);
    }

    /// One file a change writes: the path, the text, whether what lies there now is spoiled, and
    /// whether it is written at all.
    private sealed record Write(string Path, string Text, bool Spoiled, bool Needed);

    /// The first file, then the second. When the second fails after the first was written, the
    /// caller learns which one is on the disk.
    private static void WriteInOrder(IReadOnlyList<Write> writes)
    {
        string? written = null;
        foreach (var write in writes.Where(w => w.Needed))
        {
            try
            {
                // A copy, not a move: when the write below fails, the spoiled file is still in its
                // place, and the caller's "nothing changed" stays true.
                if (write.Spoiled && File.Exists(write.Path))
                {
                    var folder = Path.GetDirectoryName(write.Path)!;
                    File.Copy(write.Path, Path.Combine(folder, OfficeFile.BadName(Path.GetFileName(write.Path), Names(folder))));
                }

                AtomicFile.Replace(write.Path, write.Text);
                written = Path.GetFileName(write.Path);
            }
            catch (Exception e) when (written is not null && e is IOException or UnauthorizedAccessException)
            {
                throw new OfficePartlyWrittenException(written, Path.GetFileName(write.Path), e);
            }
        }
    }

    /// Today's copy, when there is none yet, and the clean-up of the old ones. The caller holds the gate.
    private static void CopyToday(string folder, DateOnly today)
    {
        var officePath = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
        if (!File.Exists(officePath))
        {
            return;
        }

        var backups = OfficeFolders.BackupsPath(ThisComputer.Platform, folder);
        Directory.CreateDirectory(backups);
        var plan = OfficeBackups.Plan(Names(backups), today);
        if (plan.MakeToday)
        {
            CopyIfThere(officePath, Path.Combine(backups, OfficeBackups.OfficeName(today)));
            CopyIfThere(OfficeFolders.ArchivePath(ThisComputer.Platform, folder), Path.Combine(backups, OfficeBackups.ArchiveName(today)));
        }

        foreach (var name in plan.Remove)
        {
            File.Delete(Path.Combine(backups, name));
        }
    }

    private static IReadOnlyList<string> Names(string folder) => Directory.EnumerateFiles(folder).Select(Path.GetFileName).ToList()!;

    private static OfficeBook ReadRaw(string folder, out bool officeSpoiled, out bool archiveSpoiled)
    {
        var office = OfficeFile.ReadOffice(ReadText(OfficeFolders.OfficePath(ThisComputer.Platform, folder)));
        var archive = OfficeFile.ReadArchive(ReadText(OfficeFolders.ArchivePath(ThisComputer.Platform, folder)));
        officeSpoiled = office.Spoiled;
        archiveSpoiled = archive.Spoiled;
        return new OfficeBook(office.Value, archive.Value);
    }

    private static string? ReadText(string path) => File.Exists(path) ? File.ReadAllText(path) : null;

    private static void CopyIfThere(string from, string to)
    {
        if (File.Exists(from))
        {
            File.Copy(from, to, overwrite: true);
        }
    }
}
