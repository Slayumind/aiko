using Aiko.Core;

namespace Aiko.App;

/// The dates of the dashboard in the language of the window: «вс 30», «6 декабря», «декабрь»,
/// «19:22».
static class DashLook
{
    /// The label of a day column: «вс 30», "Sun 30".
    public static string Day(DateOnly day) => At(day).ToString(Strings.DashDayFormat, OfficeLook.Culture);

    /// The short name of the day of the week: «пн», "Mon".
    public static string Weekday(DateOnly day) => At(day).ToString("ddd", OfficeLook.Culture);

    /// «6 декабря», "December 6".
    public static string LongDate(DateOnly day) => At(day).ToString(Strings.DashLongDateFormat, OfficeLook.Culture);

    /// The name of a month inside a line, as each language writes it: «декабрь», "December".
    public static string Month(DateOnly day)
    {
        var name = OfficeLook.Culture.DateTimeFormat.MonthNames[day.Month - 1];
        return Strings.Language == StringLanguage.Russian ? name.ToLower(OfficeLook.Culture) : name;
    }

    /// The time a card was closed, on the clock of this computer.
    public static string Time(DateTimeOffset at) => at.ToLocalTime().ToString("t", OfficeLook.Culture);

    public static string Capital(string word) => word.Length == 0 ? word : char.ToUpper(word[0], OfficeLook.Culture) + word[1..];

    private static DateTime At(DateOnly day) => day.ToDateTime(TimeOnly.MinValue);
}
