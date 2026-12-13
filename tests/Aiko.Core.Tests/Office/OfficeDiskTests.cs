using Aiko.Core.Office;
using Aiko.Shared;

namespace Aiko.Core.Tests.Office;

/// OfficeDisk, the disk layer the app and the bridge share (src/Shared), on a folder of its own in
/// the temp folder: the daily copy, a restore that keeps the work of the day, a spoiled file that
/// nothing writes over, and a move of cards that stops halfway.
public sealed class OfficeDiskTests : IDisposable
{
    private static readonly DateOnly Monday = new(2026, 11, 23);

    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "aiko-office-disk-" + Guid.NewGuid().ToString("N"));

    public OfficeDiskTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string OfficePath => Path.Combine(_folder, OfficeFile.OfficeName);

    private string Backups => Path.Combine(_folder, OfficeFile.BackupsName);

    [Fact]
    public void The_first_write_of_a_day_makes_the_daily_copy_of_the_Office_before_it()
    {
        Add("Monday");
        Add("Tuesday", Monday.AddDays(1));
        Add("Tuesday too", Monday.AddDays(1));

        var copy = OfficeFile.ReadOffice(File.ReadAllText(Path.Combine(Backups, OfficeBackups.OfficeName(Monday.AddDays(1))))).Value;
        Assert.Equal(["Monday"], copy.Cards.Select(c => c.Title));
        Assert.Equal(3, OfficeDisk.Read(_folder, Monday.AddDays(1), out _).Office.Cards.Count);
    }

    [Fact]
    public void A_read_writes_nothing_and_makes_no_copy()
    {
        Add("Monday");
        var text = File.ReadAllText(OfficePath);

        OfficeChange(office => new OfficeResult(office));

        Assert.Equal(text, File.ReadAllText(OfficePath));
        Assert.False(Directory.Exists(Backups));
    }

    [Fact]
    public void A_restore_keeps_the_Office_of_the_moment_in_a_copy_of_its_own()
    {
        Add("Before the day");
        OfficeDisk.Backup(_folder, Monday);
        Add("Work of the day");

        var daily = Assert.Single(OfficeDisk.Backups(_folder));
        OfficeDisk.Restore(_folder, daily, Monday);
        Assert.Equal(["Before the day"], Titles());

        var copies = OfficeDisk.Backups(_folder);
        Assert.Equal([1, 0], copies.Select(c => c.BeforeRestore));
        OfficeDisk.Restore(_folder, copies[0], Monday);
        Assert.Equal(["Before the day", "Work of the day"], Titles());
        Assert.Equal([2, 1, 0], OfficeDisk.Backups(_folder).Select(c => c.BeforeRestore));
    }

    [Fact]
    public void A_spoiled_Office_is_kept_until_a_change_makes_something()
    {
        File.WriteAllText(OfficePath, "{ not an office");

        var seen = OfficeDisk.Change(_folder, Monday, (book, spoiled) => (book, spoiled));
        Assert.Equal(OfficeFile.OfficeName, seen);
        Assert.Equal("{ not an office", File.ReadAllText(OfficePath));
        Assert.Equal(OfficeRefusal.NotFound, OfficeChange(office => OfficeCards.Done(office, 7, Now)).Refusal);
        Assert.Equal("{ not an office", File.ReadAllText(OfficePath));

        Add("New");
        Assert.Equal("{ not an office", File.ReadAllText(OfficePath + ".bad"));
        Assert.Equal(["New"], Titles());

        File.WriteAllText(OfficePath, "{ spoiled again");
        Add("Newer");
        Assert.Equal("{ not an office", File.ReadAllText(OfficePath + ".bad"));
        Assert.Equal("{ spoiled again", File.ReadAllText(Path.Combine(_folder, "office.json.2.bad")));
    }

    [Fact]
    public void A_spoiled_Office_stays_in_its_place_when_the_first_write_fails()
    {
        File.WriteAllText(OfficePath, "{ not an office");

        // A folder where the temporary file goes makes the write fail after the .bad copy.
        Directory.CreateDirectory(OfficePath + "." + Environment.ProcessId + ".tmp");
        Assert.ThrowsAny<Exception>(() => OfficeChange(office => OfficeCards.Add(office, null, "New", Now, OfficeActor.Owner)));

        Assert.Equal("{ not an office", File.ReadAllText(OfficePath));
    }

    [Fact]
    public void The_window_neither_writes_over_a_spoiled_Office_nor_reads_it_as_well()
    {
        File.WriteAllText(OfficePath, "{ not an office");

        var book = OfficeDisk.TryRead(_folder, Monday, out var seen);
        Assert.NotNull(book);
        Assert.Equal(string.Format(Strings.OfficeSpoiled, OfficeFile.OfficeName), seen);

        var made = OfficeDisk.TryChange(_folder, Monday, b =>
        {
            var result = OfficeCards.Add(b.Office, null, "New", Now, OfficeActor.Owner);
            return (b with { Office = result.Office }, result);
        }, out var trouble);

        Assert.Null(made);
        Assert.Equal(string.Format(Strings.OfficeSpoiled, OfficeFile.OfficeName), trouble);
        Assert.Equal("{ not an office", File.ReadAllText(OfficePath));
        Assert.False(File.Exists(OfficePath + ".bad"));
    }

    [Fact]
    public void The_window_learns_which_file_a_half_written_move_wrote_and_that_a_busy_file_is_busy()
    {
        Add("To archive");

        using (new FileStream(OfficePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var made = OfficeDisk.TryChange(_folder, Monday, book =>
            {
                var result = OfficeArchiving.Archive(book, [1], Now, OfficeActor.Owner);
                return (result.Book, result);
            }, out var trouble);

            Assert.Null(made);
            Assert.Equal(string.Format(Strings.OfficePartlyWritten, OfficeFile.ArchiveName, OfficeFile.OfficeName), trouble);
        }

        using (new FileStream(OfficePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Null(OfficeDisk.TryRead(_folder, Monday, out var unread));
            Assert.Equal(Strings.OfficeUnread, unread);
            Assert.Null(OfficeDisk.TryChange(_folder, Monday, book => (book, "made"), out var busy));
            Assert.Equal(Strings.OfficeBusy, busy);
        }

        Assert.NotNull(OfficeDisk.TryRead(_folder, Monday, out var well));
        Assert.Null(well);
    }

    [Fact]
    public void Archiving_writes_the_archive_first_and_says_when_the_Office_was_not_written()
    {
        Add("To archive");
        Add("Stays");

        using (new FileStream(OfficePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var failed = Assert.Throws<OfficePartlyWrittenException>(() => OfficeDisk.Change(_folder, Monday, (book, _) =>
            {
                var result = OfficeArchiving.Archive(book, [1], Now, OfficeActor.Owner);
                return (result.Book, result);
            }));

            Assert.Equal((OfficeFile.ArchiveName, OfficeFile.OfficeName), (failed.Written, failed.NotWritten));
        }

        // The card is in both files, not in none.
        var book = OfficeDisk.Read(_folder, Monday, out _);
        Assert.NotNull(book.Office.FindCard(1));
        Assert.Equal([1], book.Archive.Cards.Select(c => c.Number));
    }

    [Fact]
    public void Both_environments_count_only_the_other_Offices_that_read_well()
    {
        Add("Mine");
        OfficeChange(office => OfficeDay.SetDailyNorm(office, 3));
        var empty = Path.Combine(_folder, "empty");
        var spoiled = Path.Combine(_folder, "spoiled");
        Directory.CreateDirectory(empty);
        Directory.CreateDirectory(spoiled);
        File.WriteAllText(Path.Combine(spoiled, OfficeFile.OfficeName), "{ not an office");
        AikoEnvironment Other(string name, string? folder) => new(name, []) { OfficeFolder = folder };

        var others = OfficeDisk.ReadOthers(
            [Other("well", _folder), Other("gone", Path.Combine(_folder, "gone")), Other("empty", empty), Other("spoiled", spoiled), Other("none", null)],
            Monday);

        var read = Assert.Single(others);
        Assert.Equal(("well", 3, false), (read.Environment, read.Office.DailyNorm, read.Here));
    }

    [Fact]
    public void An_Office_that_is_busy_counts_as_none_for_both_environments()
    {
        Add("Mine");

        using (new FileStream(OfficePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Empty(OfficeDisk.ReadOthers([new AikoEnvironment("busy", []) { OfficeFolder = _folder }], Monday));
        }
    }

    private void Add(string title, DateOnly? day = null) =>
        Assert.True(OfficeChange(office => OfficeCards.Add(office, null, title, Now, OfficeActor.Owner), day).Done);

    /// A change of the Office alone through the one change of the disk, the way the bridge makes
    /// it. It does not look at a spoiled file, so the tests of the .bad copy can write over one.
    private OfficeResult OfficeChange(Func<OfficeData, OfficeResult> change, DateOnly? day = null) =>
        OfficeDisk.Change(_folder, day ?? Monday, (OfficeBook book, string? _) =>
        {
            var result = change(book.Office);
            return (book with { Office = result.Office }, result);
        });

    private List<string> Titles() => OfficeDisk.Read(_folder, Monday, out _).Office.Cards.Select(c => c.Title).ToList();
}
