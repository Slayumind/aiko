using System.Globalization;

namespace Aiko.Core.Office;

/// What to do with the copies of the Office today: make one or not, and which old ones to remove.
public sealed record OfficeBackupPlan(bool MakeToday, IReadOnlyList<string> Remove);

/// A copy of the Office and its archive from one day.
public sealed record OfficeBackup(DateOnly Day, string OfficeName, string? ArchiveName);

/// A copy of the Office is made once a day and kept for 30 days; any of them can be brought back.
/// The names carry the day, so the rule needs only the list of names, not the disk.
public static class OfficeBackups
{
    public const int KeepDays = 30;

    private const string OfficePrefix = "office-";

    private const string ArchivePrefix = "archive-";

    private const string Extension = ".json";

    private const string DayFormat = "yyyy-MM-dd";

    public static string OfficeName(DateOnly day) => OfficePrefix + Format(day) + Extension;

    public static string ArchiveName(DateOnly day) => ArchivePrefix + Format(day) + Extension;

    public static OfficeBackupPlan Plan(IEnumerable<string> names, DateOnly today)
    {
        var list = names.ToList();
        var oldest = today.AddDays(-(KeepDays - 1));
        var remove = list.Where(n => DayOf(n) is { } day && day < oldest).ToList();
        return new OfficeBackupPlan(!list.Contains(OfficeName(today)), remove);
    }

    /// The copies that can be brought back, newest first.
    public static IReadOnlyList<OfficeBackup> Available(IEnumerable<string> names)
    {
        var list = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return list
            .Where(n => n.StartsWith(OfficePrefix, StringComparison.OrdinalIgnoreCase) && DayOf(n) is not null)
            .Select(n => DayOf(n)!.Value)
            .Distinct()
            .OrderDescending()
            .Select(day => new OfficeBackup(day, OfficeName(day), list.Contains(ArchiveName(day)) ? ArchiveName(day) : null))
            .ToList();
    }

    /// The day in a name of a copy, or null for any other file.
    public static DateOnly? DayOf(string name)
    {
        var prefix = name.StartsWith(OfficePrefix, StringComparison.OrdinalIgnoreCase) ? OfficePrefix
            : name.StartsWith(ArchivePrefix, StringComparison.OrdinalIgnoreCase) ? ArchivePrefix
            : null;
        if (prefix is null || !name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var middle = name[prefix.Length..^Extension.Length];
        return DateOnly.TryParseExact(middle, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
    }

    private static string Format(DateOnly day) => day.ToString(DayFormat, CultureInfo.InvariantCulture);
}
