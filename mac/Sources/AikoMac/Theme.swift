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
        static let background = Rgba(0x0A, 0x0A, 0x0A)
        static let raised = Rgba(0x26, 0x26, 0x26)
        static let muted = Rgba(0xA1, 0xA1, 0xA1)
        static let ink = Rgba(0xFA, 0xFA, 0xFA)
        static let positive = Rgba(0x00, 0xBC, 0x7D)
        static let caution = Rgba(0xFE, 0x9A, 0x00)
        static let destructive = Rgba(0xFF, 0x64, 0x67)
        /// Limits speak as Claude Code does (D-613): white below 75 %, yellow from 75 %, orange (Caution) from 90 %, red (Destructive) at 100 %. The percent on the chip of an environment and the title of the session take the full colour.
        static let limitNear = Rgba(0xFD, 0xE0, 0x47)
        /// The quiet colours of the steps (D-537, D-613): the names of the folders in the list; under the mouse each climbs to its full colour (Hover.Step).
        static let limitNearMuted = Rgba(0xBF, 0xB3, 0x7A)
        static let limitCloseMuted = Rgba(0xC9, 0x8F, 0x45)
        static let limitEndMuted = Rgba(0xC9, 0x8A, 0x8B)
        /// The frame of the terminal steps with the limit (D-608, D-613): yellow from 75 %, orange from 90 %, red at 100 %.
        static let limitLineNear = Rgba(0xFD, 0xE0, 0x47, alpha: 0x8C / 255.0)
        static let limitLineClose = Rgba(0xFE, 0x9A, 0x00, alpha: 0xBF / 255.0)
        static let limitLineEnd = Rgba(0xFF, 0x64, 0x67, alpha: 0xBF / 255.0)
        static let quietText = Rgba(0x7A, 0x7A, 0x7A)
        static let barTrack = Rgba(0x4D, 0x4D, 0x4D)
        /// The deck colours of the Office (D-476): the deck colours of the site without the three status colours, and three new ones (olive, steel, indigo). The last two deck colours, muted and foreground, are the tokens Muted and Ink. They only tell decks apart; a status never takes one of them.
        static let deckCoral = Rgba(0xFF, 0x82, 0x70)
        static let deckOlive = Rgba(0xAF, 0xB1, 0x5B)
        static let deckLime = Rgba(0xAF, 0xE7, 0x73)
        static let deckTeal = Rgba(0x24, 0xDC, 0xC3)
        static let deckCyan = Rgba(0x00, 0xD3, 0xF2)
        static let deckSky = Rgba(0x11, 0xA9, 0xF6)
        static let deckSteel = Rgba(0x89, 0xB1, 0xCD)
        static let deckIndigo = Rgba(0x64, 0x94, 0xF2)
        /// Violet (D-613): the light violet that limits gave up, for decks too; the voice of Aiko has it in the terminal.
        static let deckViolet = Rgba(0xC9, 0xB6, 0xFF)
        static let deckOrchid = Rgba(0xD4, 0x77, 0xCD)
        static let deckLavender = Rgba(0xF7, 0xBC, 0xF0)
        static let deckRose = Rgba(0xEB, 0x70, 0x9B)
        /// The faint line between the rows of a table, such as the register of decks, and between the columns of an Office screen.
        static let rowLine = Rgba(0xFF, 0xFF, 0xFF, alpha: 0x12 / 255.0)
        /// Delete and close of the series (D-552, D-557): the red pair under the mouse, the row that asks "close?", and the fill that grows from the left while Space is held. The ship of a release is held too, in green: a decision, not a danger (D-591).
        static let destructiveLight = Rgba(0xFF, 0x8A, 0x8C)
        static let dangerAsk = Rgba(0xFF, 0x64, 0x67, alpha: 0x1F / 255.0)
        static let dangerHold = Rgba(0xFF, 0x64, 0x67, alpha: 0x47 / 255.0)
        static let readyHold = Rgba(0x00, 0xBC, 0x7D, alpha: 0x47 / 255.0)
        /// A band of danger under a list that is near its end, and its line (Mac first).
        static let dangerZone = Rgba(0xFF, 0x64, 0x67, alpha: 0x0F / 255.0)
        static let dangerZoneLine = Rgba(0xFF, 0x64, 0x67, alpha: 0x38 / 255.0)
        static let cautionZone = Rgba(0xFE, 0x9A, 0x00, alpha: 0x0D / 255.0)
        static let cautionZoneLine = Rgba(0xFE, 0x9A, 0x00, alpha: 0x38 / 255.0)
        /// What lies under a panel that floats over the window: still there, only quieter.
        static let scrim = Rgba(0x0A, 0x0A, 0x0A, alpha: 0x99 / 255.0)
        /// Hairlines are white at low opacity, not a grey of their own: they have to sit on both the card and the raised surface without becoming a line of their own colour.
        static let hairline = Rgba(0xFF, 0xFF, 0xFF, alpha: 0x38 / 255.0)
        /// The edge of the plate of the app icon on the taskbar (D-617); tools/app-icon.ps1 draws the same.
        static let plateEdge = Rgba(0x5A, 0x5A, 0x5A)
        /// A place a little lighter than the page: a pinned folder, the spot where a dragged card goes. Never under the mouse: the hover only brightens words and icons (D-540).
        static let softFill = Rgba(0xFF, 0xFF, 0xFF, alpha: 0x12 / 255.0)
        /// The tone of the glass of the landing strip over its blurred picture.
        static let glassTint = Rgba(0x17, 0x17, 0x17, alpha: 0x0D / 255.0)
        /// A block that stands a little apart from the page.
        static let blockFill = Rgba(0xFF, 0xFF, 0xFF, alpha: 0x08 / 255.0)
        /// The voice of the personality (D-613): its sample in the settings and its lines in the terminal, the light violet that limits gave up.
        static let voiceInk = Rgba(0xC9, 0xB6, 0xFF)
        // END tools/tokens.py (colours)
    }

    static let background = colour(Swatch.background)
    static let raised = colour(Swatch.raised)
    static let muted = colour(Swatch.muted)
    static let ink = colour(Swatch.ink)
    static let positive = colour(Swatch.positive)
    static let caution = colour(Swatch.caution)
    static let destructive = colour(Swatch.destructive)

    /// Limits have their own violet scale, so green, orange and red speak only about sessions
    /// (D-440). The violets are outside the site palette by the owner's decision.
    static let limitSoft = colour(Swatch.limitSoft)

    /// The quiet violet of an environment near the end of its limit (D-537): the second lines of
    /// the session list, the names of folders and sleeping sessions, the frame of the terminal.
    static let limitMuted = colour(Swatch.limitMuted)
    static let limitQuiet = colour(Swatch.limitQuiet)
    static let limitLine = colour(Swatch.limitLine)
    static let limitStrong = colour(Swatch.limitStrong)
    static let quietText = colour(Swatch.quietText)
    static let barTrack = colour(Swatch.barTrack)

    /// The box around a step that cannot be undone, and around a warning.
    static let dangerZone = colour(Swatch.dangerZone)
    static let dangerZoneLine = colour(Swatch.dangerZoneLine)
    static let cautionZone = colour(Swatch.cautionZone)
    static let cautionZoneLine = colour(Swatch.cautionZoneLine)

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

    /// The deck colours of the Office (D-476): the deck colours of the site without the three status
    /// colours, and three new ones. The last two deck colours, muted and foreground, are the tokens
    /// muted and ink. They only tell decks apart; a status never takes one of them.
    static let deckCoral = colour(Swatch.deckCoral)
    static let deckOlive = colour(Swatch.deckOlive)
    static let deckLime = colour(Swatch.deckLime)
    static let deckTeal = colour(Swatch.deckTeal)
    static let deckCyan = colour(Swatch.deckCyan)
    static let deckSky = colour(Swatch.deckSky)
    static let deckSteel = colour(Swatch.deckSteel)
    static let deckIndigo = colour(Swatch.deckIndigo)
    static let deckOrchid = colour(Swatch.deckOrchid)
    static let deckLavender = colour(Swatch.deckLavender)
    static let deckRose = colour(Swatch.deckRose)

    /// The colour of a limit in the window. The ring of the menu bar icon keeps its own colours.
    static func tone(_ tone: LimitTone) -> Color {
        switch tone {
        case .normal: return ink
        case .caution: return limitSoft
        case .critical: return limitStrong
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

    // ---- Sizes ----

    // WPF measures the shadow blur across the whole soft edge and SwiftUI from the middle out:
    // the view that draws it halves shadowBlur.
    // BEGIN tools/tokens.py: do not edit by hand (sizes)
    static let textTiny: CGFloat = 11
    static let textSmall: CGFloat = 12
    static let textBody: CGFloat = 13
    static let textTitle: CGFloat = 16
    /// The visible line of every icon at every size (D-506): the window is drawn with lines of 1 px.
    static let iconLine: CGFloat = 1
    /// The thickness of every rule between two parts of a screen: one pixel at every zoom (D-506).
    static let ruleLine: CGFloat = 1
    /// The left and right edge of a page: the bar of an Office screen, its columns, its tables and the bar and body of a document window all start their text this far from the edge.
    static let pageGutter: CGFloat = 20
    /// A bar of a page: the checklist of a card, the criteria and the cards of a release, the columns of the Plan (D-609).
    static let barThick: CGFloat = 8
    /// A bar inside a row or a small part: the criteria of a release in the months, the waves, the steps of the first run, a limit (D-609).
    static let barThin: CGFloat = 4
    /// The line height of the words of a list or a document, as a share of the size of the type: wrapped titles breathe as in the mockups.
    static let lineShare: Double = 1.45
    /// The height of a row of a list that floats over the window: a menu, a drop-down, the choice of a repeat (D-609).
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
