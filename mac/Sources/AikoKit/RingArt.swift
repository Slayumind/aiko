import Foundation

/// A colour of the palette, as plain numbers. AppKit and WPF spell a colour differently, and a
/// rule that names NSColor cannot be tested without a screen.
public struct Rgba: Sendable, Equatable {
    public let red: Int
    public let green: Int
    public let blue: Int
    public let alpha: Double

    public init(_ red: Int, _ green: Int, _ blue: Int, alpha: Double = 1) {
        self.red = red
        self.green = green
        self.blue = blue
        self.alpha = alpha
    }
}

/// The ground an icon brings with it.
public enum IconPlate: Sendable, Equatable {
    /// None: the icon stands on the menu bar.
    case none

    /// A square of the ground of the window, edge to edge, for a light menu bar.
    case menuBar

    /// The plate of the app icon, for the Dock (D-617).
    case dock

    /// The colours of the rings are for a dark ground, so on a light menu bar the icon brings one. The
    /// picture on it is the one of a dark menu bar. The twin of RingIcon.TrayPlate.
    public static func forMenuBar(isLight: Bool) -> IconPlate { isLight ? .menuBar : .none }
}

/// How the icon is drawn, in numbers: the twin of RingIcon.cs and RingDrawing.cs on Windows.
///
/// Everything is said on a 16 unit grid and scaled to the real size, so the icon keeps the same
/// proportions whatever the menu bar asks for.
public enum RingArt {
    public static let grid = 16.0
    public static let centre = 8.0
    public static let ringRadius = 5.8
    public static let ringThickness = 2.2
    public static let dotRadius = 1.6

    /// The ring on the plate of the Dock icon (D-617), larger than in the menu bar: the plate gives it
    /// a ground of its own. The same numbers as RingIcon.DrawRings.
    public static let plateRingRadius = 5.5
    public static let plateRingThickness = 2.4
    public static let plateDotRadius = 1.7

    /// The plate in the square of a Mac icon: 824 of 1024, the grid of Apple. The Dock gives every
    /// icon the whole square, so a plate without the empty edge would stand out as the largest one.
    public static let plateShare = 824.0 / 1024.0

    /// The corner of the plate as a share of its side, as the icons beside it have. The app icon has the
    /// same plate in crimson.
    public static let plateCorner = 185.4 / 824.0

    /// The room between the edge of the plate and a face on it, as a share of the plate.
    public static let plateFaceInset = 0.04

    public static let plate = Rgba(0x00, 0x00, 0x00)

    /// A see through grey settles a step away from the ground behind it: the menu bar, the plate of
    /// the icon or the island.
    public static let track = Rgba(0x9A, 0x9A, 0x9A, alpha: 0x66 / 255.0)

    /// No numbers yet: a thin ring at half the pen of the arc (Keyline draws no dashes). It reads as
    /// an empty place, not as a track with nothing on it.
    public static let noData = Rgba(0x43, 0x43, 0x43)
    public static let noDataPenShare = 0.5

    public static let normal = Rgba(0x4F, 0xF4, 0xAC)
    public static let caution = Rgba(0xFE, 0x9A, 0x00)
    public static let critical = Rgba(0xFF, 0x64, 0x67)
    public static let muted = Rgba(0xAA, 0xAA, 0xAA)

    public static let ink = Rgba(0xF1, 0xF1, 0xF1)
    public static let limitNear = Rgba(0xF2, 0xCA, 0x1B)

    /// The colour of a limit is the colour of its step, as on the chip of the environment (D-613):
    /// white below 75 %, yellow from 75 %, orange from 90 %, red at 100 %; numbers not known are
    /// grey. onDark: the first step is white; the menu bar icon draws it grey.
    /// The twin of RingDrawing.ColourFor.
    public static func limitColour(for tone: LimitTone, percent: Int?, onDark: Bool) -> Rgba {
        guard tone != .unknown, percent != nil else { return muted }
        switch WindowSignals.step(tone, percent: percent, office: false) {
        case .plain: return onDark ? ink : muted
        case .near: return limitNear
        case .close: return caution
        case .reached: return critical
        }
    }

    /// The colours of the palette by tone, for the signs of sessions: green, orange and red.
    public static func colour(for tone: LimitTone) -> Rgba {
        switch tone {
        case .normal:
            return normal
        case .caution:
            return caution
        case .critical:
            return critical
        case .unknown:
            return muted
        }
    }

    /// The island has room the menu bar has not, so every environment gets a ring of its own and
    /// the pen is a share of the ring instead of a number on the 16 unit grid.
    public static let islandPenShare = 0.18

    /// The radius and the pen of an island ring of this size: the twin of RingGauge.cs.
    public static func islandRing(_ size: Double) -> (radius: Double, thickness: Double) {
        let thickness = size * islandPenShare
        return ((size - thickness) / 2, thickness)
    }

    /// The share of the ring the arc covers, from 0 to 1. Nothing to draw at zero, a whole circle
    /// at a hundred.
    public static func arcShare(_ percent: Int) -> Double {
        min(max(Double(percent) / 100, 0), 1)
    }
}
