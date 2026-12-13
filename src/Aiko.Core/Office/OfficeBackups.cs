using System.Globalization;

namespace Aiko.Core.Office;

/// What to do with the copies of the Office today: make one or not, and which old ones to remove.
public sealed record OfficeBackupPlan(bool MakeToday, IReadOnlyList<string> Remove);

/// A copy of the Office and its archive from one day. BeforeRestore is 0 for the daily copy, and
/// 1, 2… for the copies made on that day just before a restore.
public sealed record OfficeBackup(DateOnly Day, string OfficeName, string? ArchiveName, int BeforeRestore = 0);

/// A copy of the Office is made once a day and kept for 30 days; any of them can be brought back.
/// A restore first keeps the Office as it was in a copy of its own, so the work of the day is never
/// lost. The names carry the day, so the rule needs only the list of names, not the disk.
public static class OfficeBackups
{
    public const int KeepDays = 30;

    private const string OfficePrefix = "office-";

    private const string ArchivePrefix = "archive-";

    private const string BeforeRestoreMark = "-before-restore-";

    private const string Extension = ".json";

    private const string DayFormat = "yyyy-MM-dd";

    public static string OfficeName(DateOnly day, int beforeRestore = 0) => OfficePrefix + Middle(day, beforeRestore) + Extension;

    public static string ArchiveName(DateOnly day, int beforeRestore = 0) => ArchivePrefix + Middle(day, beforeRestore) + Extension;

    public static OfficeBackupPlan Plan(IEnumerable<string> names, DateOnly today)
    {
        var list = names.ToList();
        var oldest = today.AddDays(-(KeepDays - 1));
        var remove = list.Where(n => DayOf(n) is { } day && day < oldest).ToList();
        return new OfficeBackupPlan(!list.Contains(OfficeName(today)), remove);
    }

    /// The copy to make today before a restore: the next number after the copies already there.
    public static OfficeBackup BeforeRestore(IEnumerable<string> names, DateOnly today)
    {
        var number = names.Select(Parse).Where(p => p is { Office: true } && p.Value.Day == today)
            .Select(p => p!.Value.BeforeRestore).DefaultIfEmpty(0).Max() + 1;
        return new OfficeBackup(today, OfficeName(today, number), ArchiveName(today, number), number);
    }

    /// The copies that can be brought back, newest first: on one day the copies made before a
    /// restore come before the daily copy, which was made first.
    public static IReadOnlyList<OfficeBackup> Available(IEnumerable<string> names)
    {
        var list = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return list
            .Select(Parse)
            .Where(p => p is { Office: true })
            .Select(p => (p!.Value.Day, p.Value.BeforeRestore))
            .Distinct()
            .OrderByDescending(p => p.Day)
            .ThenByDescending(p => p.BeforeRestore)
            .Select(p => new OfficeBackup(
                p.Day,
                OfficeName(p.Day, p.BeforeRestore),
                list.Contains(ArchiveName(p.Day, p.BeforeRestore)) ? ArchiveName(p.Day, p.BeforeRestore) : null,
                p.BeforeRestore))
            .ToList();
    }

    /// The day in a name of a copy, or null for any other file.
    public static DateOnly? DayOf(string name) => Parse(name)?.Day;

    private static string Middle(DateOnly day, int beforeRestore) =>
        day.ToString(DayFormat, CultureInfo.InvariantCulture)
        + (beforeRestore > 0 ? BeforeRestoreMark + beforeRestore.ToString(CultureInfo.InvariantCulture) : "");

    /// "office-2026-11-24.json" or "archive-2026-11-24-before-restore-2.json"; null for any other file.
    private static (bool Office, DateOnly Day, int BeforeRestore)? Parse(string name)
    {
        var office = name.StartsWith(OfficePrefix, StringComparison.OrdinalIgnoreCase);
        var prefix = office ? OfficePrefix : name.StartsWith(ArchivePrefix, StringComparison.OrdinalIgnoreCase) ? ArchivePrefix : null;
        if (prefix is null || !name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) || name.Length < prefix.Length + DayFormat.Length + Extension.Length)
        {
            return null;
        }

        var middle = name[prefix.Length..^Extension.Length];
        if (!DateOnly.TryParseExact(middle[..DayFormat.Length], DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return null;
        }

        var rest = middle[DayFormat.Length..];
        if (rest.Length == 0)
        {
            return (office, day, 0);
        }

        return rest.StartsWith(BeforeRestoreMark, StringComparison.OrdinalIgnoreCase)
            && int.TryParse(rest[BeforeRestoreMark.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0
                ? (office, day, number)
                : null;
    }
}
