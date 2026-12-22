import AikoKit
import AppKit
import SwiftUI

/// The tokens of the window, put into SwiftUI. The twin of Theme/Tokens.xaml on Windows: nothing
/// here invents a colour or a number, and docs/DESIGN.md says what each one is for. Dark only.
enum Theme {
    // ---- Colours ----

    /// The numbers of the tokens, once: SwiftUI and AppKit both take their colours from here.
    /// AppKit gets plain sRGB numbers, never a colour turned over from SwiftUI.
    private enum Swatch {
        // BEGIN tools/tokens.py: do not edit by hand (colours)
        /// The greys have a plum tint, so a page reads as one dark mass. Every colour of words has a contrast of 4.5 or more on both grounds, Background and Raised.
        static let background = Rgba(0x0C, 0x08, 0x10)
        static let raised = Rgba(0x26, 0x20, 0x2B)
        static let muted = Rgba(0xB3, 0xAC, 0xBB)
        static let ink = Rgba(0xFA, 0xF7, 0xF8)
        /// Mint: works, done, performed. The only green of the system.
        static let positive = Rgba(0x4F, 0xF4, 0xAC)
        static let caution = Rgba(0xFE, 0x9A, 0x00)
        static let destructive = Rgba(0xFF, 0x64, 0x67)
        static let quietText = Rgba(0x95, 0x8D, 0x9F)
        static let barTrack = Rgba(0x4B, 0x44, 0x4F)
        /// The faint line between the rows of a table, such as the register of decks, and between the columns of an Office screen.
        static let rowLine = Rgba(0xFF, 0xFF, 0xFF, alpha: 0x12 / 255.0)
        /// Delete and close of the series: the red pair under the mouse, the row that asks "close?", and the fill that grows from the left while Space is held. The ship of a release is held too, in green: a decision, not a danger.
        static let destructiveLight = Rgba(0xFF, 0x8A, 0x8C)
        static let dangerAsk = Rgba(0xFF, 0x64, 0x67, alpha: 0x1F / 255.0)
        static let dangerHold = Rgba(0xFF, 0x64, 0x67, alpha: 0x47 / 255.0)
        static let readyHold = Rgba(0x4F, 0xF4, 0xAC, alpha: 0x47 / 255.0)
        /// A band of danger under a list that is near its end, and its line (Mac first).
        static let dangerZone = Rgba(0xFF, 0x64, 0x67, alpha: 0x0F / 255.0)
        static let dangerZoneLine = Rgba(0xFF, 0x64, 0x67, alpha: 0x38 / 255.0)
        static let cautionZone = Rgba(0xFE, 0x9A, 0x00, alpha: 0x0D / 255.0)
        static let cautionZoneLine = Rgba(0xFE, 0x9A, 0x00, alpha: 0x38 / 255.0)
        /// What lies under a panel that floats over the window: still there, only quieter.
        static let scrim = Rgba(0x0C, 0x08, 0x10, alpha: 0x99 / 255.0)
        /// Hairlines are white at low opacity, not a grey of their own: they have to sit on both the card and the raised surface without becoming a line of their own colour.
        static let hairline = Rgba(0xFF, 0xFF, 0xFF, alpha: 0x38 / 255.0)
        /// A place a little lighter than the page: a pinned folder, the spot where a dragged card goes. Never under the mouse: the hover only brightens words and icons.
        static let softFill = Rgba(0xFF, 0xFF, 0xFF, alpha: 0x12 / 255.0)
        /// A block that stands a little apart from the page.
        static let blockFill = Rgba(0xFF, 0xFF, 0xFF, alpha: 0x08 / 255.0)
        /// The crimson of the system itself. It is a mass and nothing else: never a mark beside a head, never a colour of words and never a state. It is always a filled block; danger is a line, a frame and a word. Words on it stand in a hole of OnPulse.
        static let pulse = Rgba(0xFD, 0x2A, 0x62)
        static let onPulse = Rgba(0x0C, 0x08, 0x10)
        /// Data colours: decks, bars of a unit, marks of a chart. One family with the crimson and the mint: each hue stands at the lightness where it is most vivid. They name a group, never a state.
        static let dataCoral = Rgba(0xFD, 0x6A, 0x25)
        static let dataAcid = Rgba(0xD1, 0xE2, 0x24)
        static let dataLime = Rgba(0x8E, 0xE7, 0x44)
        static let dataMint = Rgba(0x4F, 0xF4, 0xAC)
        static let dataTeal = Rgba(0x18, 0xF0, 0xDE)
        static let dataCyan = Rgba(0x16, 0xDF, 0xFD)
        static let dataSky = Rgba(0x11, 0xB2, 0xFD)
        static let dataIndigo = Rgba(0x64, 0x89, 0xFD)
        static let dataViolet = Rgba(0x9E, 0x71, 0xFD)
        static let dataOrchid = Rgba(0xE4, 0x5A, 0xEE)
        static let dataRose = Rgba(0xFD, 0x65, 0xB2)
        /// Limits speak as Claude Code does: white below 75 %, yellow from 75 %, orange (Caution) from 90 %, red (Destructive) at 100 %. The percent on the chip of an environment and the title of the session take the full colour.
        static let limitNear = Rgba(0xF2, 0xCA, 0x1B)
        /// The quiet colours of the steps: the names of the folders in the list; under the mouse each climbs to its full colour (Hover.Step).
        static let limitNearMuted = Rgba(0xB8, 0xA7, 0x68)
        static let limitCloseMuted = Rgba(0xC9, 0x8F, 0x45)
        static let limitEndMuted = Rgba(0xC9, 0x8A, 0x8B)
        /// The frame of the terminal steps with the limit: yellow from 75 %, orange from 90 %, red at 100 %.
        static let limitLineNear = Rgba(0xF2, 0xCA, 0x1B, alpha: 0x8C / 255.0)
        static let limitLineClose = Rgba(0xFE, 0x9A, 0x00, alpha: 0xBF / 255.0)
        static let limitLineEnd = Rgba(0xFF, 0x64, 0x67, alpha: 0xBF / 255.0)
        /// The voice of the personality: its sample in the settings and its lines in the terminal, in the green of the statuses.
        static let voiceInk = Rgba(0x4F, 0xF4, 0xAC)
        // END tools/tokens.py (colours)
    }

    static let background = colour(Swatch.background)
    static let raised = colour(Swatch.raised)
    static let muted = colour(Swatch.muted)
    static let ink = colour(Swatch.ink)
    static let positive = colour(Swatch.positive)
    static let caution = colour(Swatch.caution)
    static let destructive = colour(Swatch.destructive)

    /// The steps of a limit (D-613): yellow from 75 %, orange (caution) from 90 %, red
    /// (destructive) at 100 %; the quiet ones for the names of the folders, the lines for the frame
    /// of the terminal.
    static let limitNear = colour(Swatch.limitNear)
    static let limitNearMuted = colour(Swatch.limitNearMuted)
    static let limitCloseMuted = colour(Swatch.limitCloseMuted)
    static let limitEndMuted = colour(Swatch.limitEndMuted)
    static let limitLineNear = colour(Swatch.limitLineNear)
    static let limitLineClose = colour(Swatch.limitLineClose)
    static let limitLineEnd = colour(Swatch.limitLineEnd)
    static let quietText = colour(Swatch.quietText)
    static let barTrack = colour(Swatch.barTrack)

    /// The box around a step that cannot be undone, and around a warning.
    static let dangerZone = colour(Swatch.dangerZone)
    static let dangerZoneLine = colour(Swatch.dangerZoneLine)
    static let cautionZone = colour(Swatch.cautionZone)
    static let cautionZoneLine = colour(Swatch.cautionZoneLine)

    /// The red of a pair under the mouse, the ground of a row that asks to close, and the fills of a
    /// hold: red for what is lost, green for a release that ships (D-589, D-591).
    static let destructiveLight = colour(Swatch.destructiveLight)
    static let dangerAsk = colour(Swatch.dangerAsk)
    static let dangerHold = colour(Swatch.dangerHold)
    static let readyHold = colour(Swatch.readyHold)

    /// What lies under a panel that floats over the window: still there, only quieter.
    static let scrim = colour(Swatch.scrim)

    /// Hairlines are white at low opacity, not a grey of their own: they have to sit on both the
    /// card and the raised surface without becoming a line of their own colour.
    static let hairline = colour(Swatch.hairline)

    /// A place a little lighter than the page: a pinned folder, a chip, the column a dragged card
    /// goes to. Never under the mouse: the hover only brightens words and icons (D-540).
    static let softFill = colour(Swatch.softFill)


    /// A block that stands a little apart from the page.
    static let blockFill = colour(Swatch.blockFill)

    /// The voice of the personality: its sample in the settings and its lines in the terminal.
    static let voiceInk = colour(Swatch.voiceInk)

    /// The faint line between the rows of a table, such as the register of decks.
    static let rowLine = colour(Swatch.rowLine)

    /// The data colours of Keyline: decks, bars of a unit and marks of a chart (D-476, D-619). Decks
    /// keep their stored names; olive takes acid and green takes mint. The terminal takes them too.
    static let dataCoral = colour(Swatch.dataCoral)
    static let dataAcid = colour(Swatch.dataAcid)
    static let dataLime = colour(Swatch.dataLime)
    static let dataMint = colour(Swatch.dataMint)
    static let dataTeal = colour(Swatch.dataTeal)
    static let dataCyan = colour(Swatch.dataCyan)
    static let dataSky = colour(Swatch.dataSky)
    static let dataIndigo = colour(Swatch.dataIndigo)
    static let dataViolet = colour(Swatch.dataViolet)
    static let dataOrchid = colour(Swatch.dataOrchid)
    static let dataRose = colour(Swatch.dataRose)

    /// The crimson of Keyline: a mass, and the copy of a broken word. Never a colour of words.
    static let pulse = colour(Swatch.pulse)

    /// The ground of the words on a mass.
    static let onPulse = colour(Swatch.onPulse)

    /// The colour of a limit in the window. The ring of the menu bar icon keeps its own colours.
    static func tone(_ tone: LimitTone) -> Color {
        switch tone {
        case .normal: return ink
        case .caution: return limitNear
        case .critical: return Theme.caution
        case .unknown: return muted
        }
    }

    static func colour(_ rgba: Rgba) -> Color {
        Color(.sRGB,
              red: Double(rgba.red) / 255,
              green: Double(rgba.green) / 255,
              blue: Double(rgba.blue) / 255,
              opacity: rgba.alpha)
    }

    static func nsColour(_ rgba: Rgba) -> NSColor {
        NSColor(srgbRed: CGFloat(rgba.red) / 255,
                green: CGFloat(rgba.green) / 255,
                blue: CGFloat(rgba.blue) / 255,
                alpha: CGFloat(rgba.alpha))
    }



    /// The same tokens for the parts Aiko draws by hand: the island is an NSView, not SwiftUI,
    /// because it changes its own size every frame while it unfolds, and the editor is AppKit text.
    static var nsBackground: NSColor { nsColour(Swatch.background) }
    static var nsInk: NSColor { nsColour(Swatch.ink) }
    static var nsMuted: NSColor { nsColour(Swatch.muted) }
    static var nsRaised: NSColor { nsColour(Swatch.raised) }
    static var nsHairline: NSColor { nsColour(Swatch.hairline) }
    static var nsDestructive: NSColor { nsColour(Swatch.destructive) }
    static var nsCaution: NSColor { nsColour(Swatch.caution) }
    static var nsScrim: NSColor { nsColour(Swatch.scrim) }
    static var nsPulse: NSColor { nsColour(Swatch.pulse) }
    static var nsPositive: NSColor { nsColour(Swatch.positive) }
    static var nsBarTrack: NSColor { nsColour(Swatch.barTrack) }

    /// The sixteen colours of the terminal, the twin of TerminalColors.Ansi: black, red, green, yellow,
    /// blue, magenta, cyan and white, then their bright twins. The real terminal and the blocks of a
    /// command line both draw from here, so a block looks like the terminal.
    static let terminalAnsi: [Rgba] = [
        Swatch.background, Swatch.destructive, Swatch.positive, Swatch.caution,
        Swatch.dataSky, Swatch.dataOrchid, Swatch.dataCyan, Swatch.muted,
        Swatch.quietText, Swatch.dataCoral, Swatch.dataLime, Swatch.caution,
        Swatch.dataSky, Swatch.dataViolet, Swatch.dataTeal, Swatch.ink,
    ]

    // ---- Sizes ----

    // WPF measures the shadow blur across the whole soft edge and SwiftUI from the middle out:
    // the view that draws it halves shadowBlur.
    // BEGIN tools/tokens.py: do not edit by hand (sizes)
    static let textTiny: CGFloat = 11
    static let textSmall: CGFloat = 12
    static let textBody: CGFloat = 13
    static let textTitle: CGFloat = 16
    /// The visible line of every icon at every size: the window is drawn with lines of 1 px.
    static let iconLine: CGFloat = 1
    /// The thickness of every rule between two parts of a screen: one pixel at every zoom.
    static let ruleLine: CGFloat = 1
    /// The left and right edge of a page: the bar of an Office screen, its columns, its tables and the bar and body of a document window all start their text this far from the edge.
    static let pageGutter: CGFloat = 20
    /// A bar of a page: the checklist of a card, the criteria and the cards of a release, the columns of the Plan.
    static let barThick: CGFloat = 8
    /// A bar inside a row or a small part: the criteria of a release in the months, the waves, the steps of the first run, a limit.
    static let barThin: CGFloat = 4
    /// The line height of the words of a list or a document, as a share of the size of the type: wrapped titles breathe as in the mockups.
    static let lineShare: Double = 1.45
    /// The height of a row of a list that floats over the window: a menu, a drop-down, the choice of a repeat.
    static let listRow: CGFloat = 30
    /// The room left and right of the words in a row of a floating list; the ground of the row goes from edge to edge.
    static let listInset: CGFloat = 10
    /// How pale a thing that cannot be used now is: a closed key, an action that cannot be pressed, a block that is turned off.
    static let offOpacity: Double = 0.45
    /// The inset of a side panel of the Office and of a document: its sides, and its top and bottom.
    static let panelSide: CGFloat = 16
    static let panelTop: CGFloat = 18
    /// The square of an icon action: in a bar of a screen or a document, in a row of a list, and the width of a button of the title bar, which reaches from the top to the line.
    static let actionBar: CGFloat = 38
    static let actionRow: CGFloat = 22
    static let actionTitle: CGFloat = 40
    /// Only floating things get a shadow, and only this one: blur, offset down, opacity of black.
    static let shadowBlur: CGFloat = 24
    static let shadowOffset: CGFloat = 8
    static let shadowOpacity: Double = 0.45
    /// The steps of every inset and gap: even numbers up to 16, then 20 and 24. A new screen takes one of them.
    static let space2: CGFloat = 2
    static let space4: CGFloat = 4
    static let space6: CGFloat = 6
    static let space8: CGFloat = 8
    static let space10: CGFloat = 10
    static let space12: CGFloat = 12
    static let space14: CGFloat = 14
    static let space16: CGFloat = 16
    static let space20: CGFloat = 20
    /// The room between the letters of the window title, as a share of its size. No other text is spaced out.
    static let titleTracking: Double = 0.2
    /// The gap between two divisions of a flat bar.
    static let barGap: CGFloat = 2
    /// The keys line: its height, the room between two pairs, and between a key and its verb.
    static let keysBar: CGFloat = 28
    static let keysPairGap: CGFloat = 16
    static let keysKeyGap: CGFloat = 6
    /// The room between two words of a choice in brackets.
    static let wordGap: CGFloat = 8
    /// A slot is an open contour, the corners of a large [ ]: how far each corner runs along the top and the bottom, and in a small slot.
    static let slotCorner: CGFloat = 8
    static let headWeight: CGFloat = 600
    /// The room between the letters of a head, as a share of its size. A platform that cannot space letters leaves it out.
    static let headTracking: Double = -0.02
    /// A head in a window of 1000 px and wider, on a phone of 320 px, and a small head; then the line height as a share of the size.
    static let headSize: CGFloat = 44
    static let headNarrow: CGFloat = 28
    static let headSmall: CGFloat = 28
    static let headShare: Double = 1.1
    /// The cut corner of a mass, at 45 degrees: one size on every mass, whatever its width and height.
    static let cut: CGFloat = 24
    /// The grain of a mass: the period of its square points, and how much of Background they add.
    static let grain: CGFloat = 4
    static let grainShare: Double = 0.16
    /// A hole on a mass, the place of words: the room left and right of them, and over and under.
    static let holeInset: CGFloat = 8
    static let holeInsetShort: CGFloat = 4
    /// The focus of the keyboard and of a gamepad: a line of Ink as thick as RuleLine, this far from the thing, with a ring of Background this wide under it. The ring is the gap and the line together and stays even, so a screen scaled by 1.5 draws it on whole pixels.
    static let focusGap: CGFloat = 3
    static let focusRing: CGFloat = 4
    /// The moves that play once: how far a thing that lands is shifted, how far the copies of a broken word stand apart, and how many frames each move has. All of them last MotionScreen.
    static let shift: CGFloat = 6
    static let shiftSmall: CGFloat = 3
    static let snapFrames: CGFloat = 2
    static let glitchFrames: CGFloat = 3
    static let cutFrames: CGFloat = 3
    /// Progress as a step of brightness: a thing that is not done, then a quarter, a half and three quarters.
    static let stepOpen: Double = 0.3
    static let stepQuarter: Double = 0.47
    static let stepHalf: Double = 0.65
    static let stepMost: Double = 0.82
    /// The gap between two groups of one bar, such as two decks.
    static let groupGap: CGFloat = 6
    /// What stays visible of the things that are not chosen while something else is.
    static let shadeShare: Double = 0.2
    /// Three times and no other, in milliseconds: a press, a change of the screen, a hover.
    static let motionPress: CGFloat = 90
    static let motionScreen: CGFloat = 180
    static let motionHover: CGFloat = 240
    // END tools/tokens.py (sizes)

    // ---- Fonts ----

    /// The one font of the new look (D-435): Geist Mono for every text, names and sentences too.
    static func mono(_ size: CGFloat, weight: Font.Weight = .regular) -> Font {
        hasMono ? .custom("Geist Mono", size: size).weight(weight) : .system(size: size, weight: weight, design: .monospaced)
    }

    /// The same font as `mono`, for text drawn straight into a view.
    static func monoFont(_ size: CGFloat, weight: NSFont.Weight = .regular) -> NSFont {
        if hasMono,
           let font = NSFontManager.shared.font(
               withFamily: "Geist Mono", traits: [], weight: weight == .regular ? 5 : 6, size: size) {
            return font
        }

        return .monospacedSystemFont(ofSize: size, weight: weight)
    }

    /// Written once at startup and read by the views afterwards, all on the main thread.
    private nonisolated(unsafe) static var hasMono = false

    /// The app carries its own fonts, as the Windows build does. Without them Aiko still reads:
    /// the system font takes over and only the shapes of the letters change.
    static func registerFonts() {
        guard let folder = Bundle.main.resourceURL?.appendingPathComponent("Fonts"),
              let files = try? FileManager.default.contentsOfDirectory(
                  at: folder, includingPropertiesForKeys: nil)
        else {
            return
        }

        for file in files where file.pathExtension.lowercased() == "ttf" {
            CTFontManagerRegisterFontsForURL(file as CFURL, .process, nil)
        }

        hasMono = NSFontManager.shared.availableFontFamilies.contains("Geist Mono")
    }
}
