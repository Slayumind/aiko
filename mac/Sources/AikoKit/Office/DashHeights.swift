import Foundation

/// The heights of the columns of the dashboard (release Cyberlution): the columns grow with the
/// zone, and every height and gap is whole pixels of the screen, so all steps of a column are one
/// size at 100 and 150 %. Rows: spec/cases/office-dashboard, "heights". The twin of DashHeights.cs.
public enum DashHeights {
    /// The room of the number over a column and the name under it.
    public static let labels: Double = 90

    /// The least height of a division, and the most in days and in months.
    public static let least: Double = 4
    public static let dayMost: Double = 30
    public static let monthMost: Double = 40

    /// The room a spend column leaves over its tallest day.
    public static let spendRoom: Double = 20

    /// The least width of a column: past it the zone scrolls sideways.
    public static let leastColumn: Double = 56

    /// The least of 1, 2 and 4 that is a whole number of pixels at the scale of the screen.
    public static func unit(_ screen: Double) -> Double {
        [1.0, 2, 4].first { isWhole($0 * screen) } ?? 1
    }

    /// A gap rounded to whole pixels of the screen.
    public static func gap(_ gap: Double, _ screen: Double) -> Double {
        (gap * screen + 0.5).rounded(.down) / screen
    }

    /// The height of one division of a column: the room over the most a column has, less the gap.
    public static func division(_ zone: Double, most: Int, scale: DashScale, screen: Double, gap: Double) -> Double {
        let fit = (zone - labels) / Double(max(1, most)) - gap
        return max(least, down(min(scale == .week ? dayMost : monthMost, fit), screen))
    }

    /// The height of a part of a spend column: its share of the tallest day.
    public static func part(_ zone: Double, share: Double, screen: Double) -> Double {
        max(unit(screen), down(share * (zone - labels - spendRoom), screen))
    }

    /// A height cut down to whole units of the screen.
    private static func down(_ height: Double, _ screen: Double) -> Double {
        let unit = unit(screen)
        return (height / unit + 1e-9).rounded(.down) * unit
    }

    private static func isWhole(_ pixels: Double) -> Bool {
        abs(pixels - pixels.rounded()) < 1e-9
    }
}
