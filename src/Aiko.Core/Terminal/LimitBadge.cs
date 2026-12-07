using System.Globalization;

namespace Aiko.Core.Terminal;

/// The one percentage in the title bar of the terminal: the limit that is closer to its end (D-296).
/// The tab of an environment names it only near the end (D-569).
public readonly record struct LimitBadge(LimitKind Kind, int Percent, LimitTone Tone)
{
    private static readonly LimitKind[] Kinds = [LimitKind.FiveHour, LimitKind.SevenDay];

    /// When the named window turns over; null when it is not known.
    public DateTimeOffset? ResetsAt { get; init; }

    /// From the percent where the limit takes its colour, the tab names it: one border for the
    /// number and the colour. Below it the tab keeps only its name, and the card under the mouse has
    /// both limits.
    public bool Near => Percent >= CardState.CautionFrom;

    /// Null when nothing is known. When both windows are equally full, the five hour one is named:
    /// it is the one that turns over first.
    public static LimitBadge? For(LimitSnapshot snapshot, DateTimeOffset now)
    {
        LimitStatus? fullest = null;
        foreach (var kind in Kinds)
        {
            if (snapshot.StatusAt(now, kind) is { } status && (fullest is null || status.Percent > fullest.Value.Percent))
            {
                fullest = status;
            }
        }

        return fullest is { } chosen
            ? new LimitBadge(chosen.Kind, chosen.Percent, CardState.ToneFor(chosen.Percent, snapshot.FreshnessAt(now)))
            {
                ResetsAt = chosen.IsReset ? null : snapshot.WindowResetsAt(chosen.Kind),
            }
            : null;
    }

    /// What the tab says of its limit: nothing while it is far from the end; then «82%», and in the
    /// widest tab also when the limit is free again, «82% до 16:40» or «91% до пт». The time says
    /// which limit it is: hours are the five hour window, a day is the week.
    public string? Label(TitleTabForm form, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        if (!Near)
        {
            return null;
        }

        var percent = Percent.ToString(CultureInfo.InvariantCulture) + "%";
        return form == TitleTabForm.Full && ResetsAt is { } reset && reset > now
            ? percent + " " + string.Format(CultureInfo.CurrentCulture, Strings.LimitUntil, Until(reset, now, zone))
            : percent;
    }

    /// The moment a limit is free again: the clock when it is today, the day of the week otherwise.
    public static string Until(DateTimeOffset reset, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var day = TimeZoneInfo.ConvertTime(reset, zone);
        return day.Date == TimeZoneInfo.ConvertTime(now, zone).Date ? CardText.Clock(reset, zone) : DayShort(day.DayOfWeek);
    }

    private static string DayShort(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => Strings.DayMonShort,
        DayOfWeek.Tuesday => Strings.DayTueShort,
        DayOfWeek.Wednesday => Strings.DayWedShort,
        DayOfWeek.Thursday => Strings.DayThuShort,
        DayOfWeek.Friday => Strings.DayFriShort,
        DayOfWeek.Saturday => Strings.DaySatShort,
        _ => Strings.DaySunShort,
    };
}
