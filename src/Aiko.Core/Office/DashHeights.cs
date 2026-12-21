namespace Aiko.Core.Office;

/// The heights of the columns of the dashboard (release Cyberlution): the columns grow with the
/// zone, and every height and gap is whole pixels of the screen, so all steps of a column are one
/// size at 100 and 150 %. Rows: spec/cases/office-dashboard, "heights".
public static class DashHeights
{
    /// The room of the number over a column and the name under it.
    public const double Labels = 90;

    /// The least height of a division, and the most in days and in months.
    public const double Least = 4;
    public const double DayMost = 30;
    public const double MonthMost = 40;

    /// The room a spend column leaves over its tallest day.
    public const double SpendRoom = 20;

    /// The least width of a column: past it the zone scrolls sideways.
    public const double LeastColumn = 56;

    /// The least of 1, 2 and 4 that is a whole number of pixels at the scale of the screen.
    public static double Unit(double screen) =>
        new[] { 1.0, 2, 4 }.FirstOrDefault(unit => Whole(unit * screen), 1);

    /// A gap rounded to whole pixels of the screen.
    public static double Gap(double gap, double screen) => Math.Floor((gap * screen) + 0.5) / screen;

    /// The height of one division of a column: the room over the most a column has, less the gap.
    public static double Division(double zone, int most, DashScale scale, double screen, double gap)
    {
        var fit = ((zone - Labels) / Math.Max(1, most)) - gap;
        return Math.Max(Least, Down(Math.Min(scale == DashScale.Week ? DayMost : MonthMost, fit), screen));
    }

    /// The height of a part of a spend column: its share of the tallest day.
    public static double Part(double zone, double share, double screen) =>
        Math.Max(Unit(screen), Down(share * (zone - Labels - SpendRoom), screen));

    /// A height cut down to whole units of the screen.
    private static double Down(double height, double screen)
    {
        var unit = Unit(screen);
        return Math.Floor((height / unit) + 1e-9) * unit;
    }

    private static bool Whole(double pixels) => Math.Abs(pixels - Math.Round(pixels)) < 1e-9;
}
