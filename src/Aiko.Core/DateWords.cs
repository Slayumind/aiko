using System.Globalization;

namespace Aiko.Core;

/// Dates as words in the language of the window, not of Windows (D-609): one place for the name
/// of a month inside a line and for «6 декабря», "December 6". Seven screens wrote them each in
/// their own way. Times stay on the clock of the machine (CardText.Clock).
///
///     DateWords.Month(12)                  // «декабрь», "December"
///     DateWords.DayMonth(new DateTime(2026, 12, 6))   // «6 декабря», "December 6"
public static class DateWords
{
    private static readonly CultureInfo Russian = new("ru-RU");
    private static readonly CultureInfo English = new("en-US");

    /// The culture of the words of the window.
    public static CultureInfo Culture => Strings.Language == StringLanguage.Russian ? Russian : English;

    /// The name of a month inside a line, as each language writes it: «декабрь», "December".
    public static string Month(int month)
    {
        var name = Culture.DateTimeFormat.MonthNames[month - 1];
        return Strings.Language == StringLanguage.Russian ? name.ToLower(Culture) : name;
    }

    /// The month of a roadmap key such as "2026-12", or null when the key is not a month.
    public static string? Month(string? key) =>
        key is not null && DateOnly.TryParseExact(key + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? Month(date.Month)
            : null;

    /// Three letters of a month in both languages, where Russian would write «нояб.»: «дек», "Dec".
    public static string ShortMonth(int month)
    {
        var name = Month(month);
        return name[..Math.Min(3, name.Length)];
    }

    /// The day and three letters of the month, for a narrow column: «23 ноя», "Nov 23".
    public static string ShortDay(DateOnly day)
    {
        var month = ShortMonth(day.Month);
        return Strings.Language == StringLanguage.Russian ? $"{day.Day} {month}" : $"{month} {day.Day}";
    }

    /// The time of day in the window's language: «16:20», "4:20 PM".
    public static string Time(DateTime at) => at.ToString("t", Culture);

    /// Two days of one stretch, the month once when it is the same: «7–13 декабря», "December 7–13",
    /// «30 ноября – 6 декабря», "November 30 – December 6".
    public static string Days(DateOnly first, DateOnly last)
    {
        var from = first.ToDateTime(TimeOnly.MinValue);
        var to = last.ToDateTime(TimeOnly.MinValue);
        if (first.Year != last.Year || first.Month != last.Month)
        {
            return DayMonth(from) + " – " + DayMonth(to);
        }

        return Strings.Language == StringLanguage.Russian
            ? from.Day.ToString(Culture) + "–" + DayMonth(to)
            : DayMonth(from) + "–" + to.Day.ToString(Culture);
    }

    /// The day and the month: «6 декабря», "December 6".
    public static string DayMonth(DateTime day) =>
        day.ToString(Strings.Language == StringLanguage.Russian ? "d MMMM" : "MMMM d", Culture);
}
