import Foundation
import Foundation
import Testing

@testable import AikoKit

struct RingArtTests {
    @Test(arguments: [
        (LimitTone.normal, Rgba(0x4F, 0xF4, 0xAC)),
        (LimitTone.caution, Rgba(0xFE, 0x9A, 0x00)),
        (LimitTone.critical, Rgba(0xFF, 0x64, 0x67)),
        (LimitTone.unknown, Rgba(0xAA, 0xAA, 0xAA)),
    ])
    func everyToneHasTheColourOfThePalette(tone: LimitTone, expected: Rgba) {
        #expect(RingArt.colour(for: tone) == expected)
    }

    /// A limit takes the colour of its step, as the chip and RingDrawing.ColourFor on Windows
    /// (D-613). The menu bar may be light, where white is lost, so the icon draws the first step grey.
    @Test(arguments: [
        (LimitTone.normal, 40, true, Rgba(0xF1, 0xF1, 0xF1)),
        (LimitTone.normal, 40, false, Rgba(0xAA, 0xAA, 0xAA)),
        (LimitTone.caution, 72, true, Rgba(0xF1, 0xF1, 0xF1)),
        (LimitTone.caution, 77, true, Rgba(0xF2, 0xCA, 0x1B)),
        (LimitTone.critical, 93, false, Rgba(0xFE, 0x9A, 0x00)),
        (LimitTone.critical, 100, true, Rgba(0xFF, 0x64, 0x67)),
        (LimitTone.unknown, 95, true, Rgba(0xAA, 0xAA, 0xAA)),
    ])
    func aLimitTakesTheColourOfItsStep(tone: LimitTone, percent: Int, onDark: Bool, expected: Rgba) {
        #expect(RingArt.limitColour(for: tone, percent: percent, onDark: onDark) == expected)
    }

    /// The ring keeps its colours in the core, where the generator of the tokens does not write. A new
    /// yellow of the limit once left the old one here (D-619), so they are held to the tokens.
    @Test(arguments: [
        ("Positive", RingArt.normal), ("Caution", RingArt.caution), ("Destructive", RingArt.critical),
        ("Muted", RingArt.muted), ("Ink", RingArt.ink), ("LimitNear", RingArt.limitNear),
        ("Background", RingArt.plate), ("BarTrack", RingArt.noData),
    ])
    func theColoursAreTheTokens(name: String, colour: Rgba) throws {
        let file = SpecCases.repository().appendingPathComponent("tools/tokens.json")
        let text = try String(contentsOf: file, encoding: .utf8)
        let hex = String(format: "#FF%02X%02X%02X", colour.red, colour.green, colour.blue)
        #expect(text.contains("{\"name\": \"\(name)\", \"color\": \"\(hex)\""))
    }

    @Test
    func theTrackIsASeeThroughGreyAndTheWaitingRingIsThin() {
        #expect(RingArt.track.red == 0x9A)
        expectClose(0.4, RingArt.track.alpha, places: 2)
        #expect(RingArt.noDataPenShare == 0.5)
    }

    @Test
    func theIconIsDrawnOnASixteenUnitGrid() {
        #expect(RingArt.grid == 16)
        #expect(RingArt.centre == 8)
        #expect(RingArt.ringRadius == 5.8)
        #expect(RingArt.ringThickness == 2.2)
        #expect(RingArt.dotRadius == 1.6)
    }

    /// A light menu bar gets the dark square, a dark one gets nothing (TrayGroundTests on Windows).
    @Test
    func theIconBringsItsGroundToALightMenuBarOnly() {
        #expect(IconPlate.forMenuBar(isLight: true) == .menuBar)
        #expect(IconPlate.forMenuBar(isLight: false) == .none)
    }

    /// The arc and the dot of the menu bar icon have a contrast of 3 or more with the square, and
    /// the thin ring of no data is quieter than any of them.
    @Test(arguments: [(LimitTone.normal, 42), (.caution, 82), (.critical, 95), (.critical, 100)])
    func theArcStandsOutFromTheSquare(tone: LimitTone, percent: Int) {
        let arc = contrast(RingArt.limitColour(for: tone, percent: percent, onDark: false), RingArt.plate)

        #expect(arc >= 3)
        #expect(contrast(RingArt.noData, RingArt.plate) < arc)
    }

    /// The contrast of WCAG between two colours with no transparency.
    private func contrast(_ one: Rgba, _ other: Rgba) -> Double {
        let lights = [light(one), light(other)].sorted()
        return (lights[1] + 0.05) / (lights[0] + 0.05)
    }

    private func light(_ colour: Rgba) -> Double {
        func line(_ part: Int) -> Double {
            let share = Double(part) / 255
            return share <= 0.03928 ? share / 12.92 : pow((share + 0.055) / 1.055, 2.4)
        }
        return (0.2126 * line(colour.red)) + (0.7152 * line(colour.green)) + (0.0722 * line(colour.blue))
    }

    /// The plate of the Dock icon (D-617): the numbers of RingIcon.cs, in the square of a Mac icon.
    @Test
    func theRingOnThePlateIsTheOneOfWindows() {
        #expect(RingArt.plateRingRadius == 5.5)
        #expect(RingArt.plateRingThickness == 2.4)
        #expect(RingArt.plateDotRadius == 1.7)
        expectClose(824, RingArt.plateShare * 1024, places: 6)
        #expect(RingArt.plateRingRadius + (RingArt.plateRingThickness / 2) < RingArt.grid / 2)
    }

    @Test(arguments: [(-5, 0.0), (0, 0.0), (42, 0.42), (100, 1.0), (140, 1.0)])
    func theArcNeverGoesPastAWholeCircle(percent: Int, expected: Double) {
        expectClose(expected, RingArt.arcShare(percent), places: 6)
    }

    /// The island has room the menu bar has not, so its ring is drawn with a pen that is a share
    /// of the ring itself (RingGauge.cs).
    @Test
    func anIslandRingIsMadeOfItsOwnSize() {
        let ring = RingArt.islandRing(IslandLayout.ringSize)

        expectClose(3.24, ring.thickness, places: 6)
        expectClose(7.38, ring.radius, places: 6)
    }

    @Test
    func anIslandRingWithItsPenStaysInsideItsSquare() {
        let ring = RingArt.islandRing(IslandLayout.ringSize)

        expectClose(IslandLayout.ringSize, (ring.radius * 2) + ring.thickness, places: 6)
    }
}
