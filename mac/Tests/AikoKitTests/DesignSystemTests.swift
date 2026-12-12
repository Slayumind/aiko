import Foundation
import Testing

/// The rules of the design system, read from the source of the Mac app: the twin of
/// DesignSystemTests.cs. A screen names tokens and shared parts, so a change of the look is made
/// in one place and nothing old stays behind.
struct DesignSystemTests {
    private static let app: URL = {
        var folder = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
        while !FileManager.default.fileExists(atPath: folder.appendingPathComponent("Aiko.slnx").path) {
            folder.deleteLastPathComponent()
        }
        return folder.appendingPathComponent("mac/Sources/AikoMac")
    }()

    /// Every Swift file of the app, by its path inside AikoMac, without its comments.
    private static let sources: [String: String] = {
        var files: [String: String] = [:]
        let walker = FileManager.default.enumerator(at: app, includingPropertiesForKeys: nil)
        while let file = walker?.nextObject() as? URL {
            guard file.pathExtension == "swift", let text = try? String(contentsOf: file, encoding: .utf8) else { continue }
            let name = String(file.path.dropFirst(app.path.count + 1))
            files[name] = text.replacingOccurrences(of: #"(?m)^\s*//.*$"#, with: "", options: .regularExpression)
        }
        return files
    }()

    private static func filesMatching(_ pattern: String, allowed: Set<String> = []) -> [String] {
        sources
            .filter { !allowed.contains($0.key) && $0.value.range(of: pattern, options: .regularExpression) != nil }
            .map(\.key)
            .sorted()
    }

    /// The colours of the window are numbers only in Theme.swift, and a token is not made weaker on
    /// a screen: a fraction of one is a new colour. The terminal draws with the ANSI palette of
    /// TerminalColors, the face and the icon of the menu bar are pictures of their own (D-213), and
    /// a self test may paint what it checks.
    @Test
    func coloursAreWrittenOnlyAmongTheTokens() {
        let found = Self.filesMatching(
            #"Rgba\(\s*0x|Color\(\s*\.sRGB|Color\(\s*red:|NSColor\(\s*(srgbRed|calibratedRed|red|white):|Color\.white|NSColor\.white|Theme\.\w+\.opacity\(\s*0\."#,
            allowed: ["Theme.swift", "Terminal/ShellBlocksView.swift", "BadgePaint.swift", "FacePaint.swift", "Terminal/EditorCheck.swift"])
        #expect(found.isEmpty, "colours outside the tokens: \(found)")
    }

    /// Theme.swift falls back to the system mono font of a token size when Geist Mono is missing.
    @Test
    func textSizesComeFromTokens() {
        let found = Self.filesMatching(#"Theme\.mono\(\s*[0-9]|monoFont\(\s*[0-9]|\.system\(size:"#, allowed: ["Theme.swift"])
        #expect(found.isEmpty, "text sizes outside the tokens: \(found)")
    }

    /// The badge on the icon of the menu bar is a pill, as on the tray icon of Windows: it is a
    /// picture of the icon, not a part of the window.
    @Test
    func cornersAreNeverRounded() {
        let found = Self.filesMatching(#"cornerRadius|RoundedRectangle|Capsule\(|roundedRect"#, allowed: ["BadgePaint.swift"])
        #expect(found.isEmpty, "rounded corners: \(found)")
    }

    /// The marks come from the icon set of the site, as SiteIcons and Marks on Windows.
    @Test
    func marksComeFromTheIconSet() {
        let found = Self.filesMatching(#"systemName:"#)
        #expect(found.isEmpty, "system symbols: \(found)")
    }

    /// An icon of the set in the title bar is 12, as the hand-made marks beside it (D-512). The
    /// gear is drawn like an icon of the set from its own path, and is 12 too. A name may come from a
    /// variable, as the icon of a section.
    @Test
    func iconsOfTheSetInTheTitleBarAreSmall() throws {
        let bar = try #require(Self.sources["Terminal/TitleBarView.swift"])
        let sizes = bar.matches(of: /Glyph\((?:"[\w-]+"|[\w.]+|path:[^)]*?"[\w-]+"),\s*\.(\w+)/).map { String($0.output.1) }
        #expect(sizes.count >= 2)
        #expect(sizes.allSatisfy { $0 == "small" }, "icons in the title bar: \(sizes)")
    }

    /// Every line of a mark, a frame or an icon is the token Theme.iconLine, 1 point (D-506). A
    /// thickness typed as a number is refused, as StrokeThickness on Windows. BarMarks keeps the
    /// thin line of the marks of the bar as its own token, the twin of Marks.cs. The terminal
    /// output draws its own blocks, as it does its own colours.
    @Test
    func lineThicknessComesFromTheToken() {
        let found = Self.filesMatching(
            #"lineWidth:\s*[\d.]|lineWidth\s*=\s*[\d.]|lineWidth:\s*CGFloat\s*=\s*[\d.]|setLineWidth\(\s*[\d.]"#,
            allowed: ["Theme.swift", "Glyph.swift", "Terminal/BarMarks.swift", "Terminal/ShellBlocksView.swift"])
        #expect(found.isEmpty, "line thickness typed as a number: \(found)")
    }

    /// A chip is drawn by officeChipFace and nowhere else (D-494): 18 high on the Raised ground.
    @Test
    func everyChipWearsTheOneFace() {
        let found = Self.filesMatching(
            #"\.frame\(height:\s*18\)\s*\.background\(Theme\.raised\)"#, allowed: ["Office/OfficeLook.swift"])
        #expect(found.isEmpty, "chips drawn on their own: \(found)")
    }

    /// The Office screens show a deck colour and the blocker mark only through OfficeLook (D-476,
    /// D-486), so two screens cannot draw them in two ways.
    @Test
    func deckColoursAndTheBlockerMarkAreNamedInOnePlace() {
        let colours = Self.filesMatching(
            #"Theme\.deck(Coral|Olive|Lime|Teal|Cyan|Sky|Steel|Indigo|Orchid|Lavender|Rose)\b"#,
            allowed: ["Office/OfficeLook.swift", "Theme.swift"])
        #expect(colours.isEmpty, "deck colours outside OfficeLook: \(colours)")
        let barrier = Self.filesMatching(#""road-barrier""#, allowed: ["Office/OfficeLook.swift", "IconSet.swift"])
        #expect(barrier.isEmpty, "the blocker mark outside OfficeLook: \(barrier)")
    }

    /// An icon of the set is drawn by Glyph alone, at one of its three sizes (D-506).
    @Test
    func iconsOfTheSetAreDrawnByGlyph() {
        let found = Self.filesMatching(#"IconSet\.paths"#, allowed: ["Glyph.swift", "IconSet.swift"])
        #expect(found.isEmpty, "icons of the set drawn outside Glyph: \(found)")
    }

    /// The columns of the Office come from OfficeParts (D-518), as on Windows: the screens with
    /// columns draw their heads with OfficeColumnHead, a line between columns is the line of a
    /// table and never the hover token, and no page of the Office types the old edges again.
    @Test
    func officeColumnsComeFromOnePlace() {
        for screen in ["Office/OfficeDeckRows.swift", "Office/OfficeTodayView.swift", "Office/OfficeRoadmapView.swift"] {
            let text = Self.sources[screen] ?? ""
            #expect(text.contains("OfficeColumnHead("), "\(screen) draws its column heads on its own")
            #expect(!text.contains("Theme.textBody, weight: .medium"), "\(screen) draws a column name on its own")
        }
        let hover = Self.filesMatching(#"Theme\.hoverLayer\)\.frame\((width|height):\s*1\)"#)
        #expect(hover.isEmpty, "a line in the hover token: \(hover)")
        let edges = Self.filesMatching(#"leading:\s*(14|16|22),[^)]*trailing:\s*\1\)"#)
        #expect(edges.isEmpty, "an old page edge: \(edges)")
    }

    /// An icon action takes its square from the tokens through ActionSize (ActionBar 38, ActionRow
    /// 28, ActionTitle 40), as IconAction on Windows: no screen types the size of one again.
    @Test
    func iconActionsTakeTheirSquareFromTheTokens() {
        let typed = Self.filesMatching(#"OfficeAction(Off)?\([^\n]*\b(width|height):"#)
        #expect(typed.isEmpty, "an icon action with a size of its own: \(typed)")
        let squares = Self.filesMatching(
            #"\.frame\(width:\s*(38|40),\s*height:\s*(38|40|DocumentBar)"#, allowed: ["Theme.swift"])
        #expect(squares.isEmpty, "a square of a bar action typed as a number: \(squares)")
        let own = Self.filesMatching(#"struct ArchiveAction\b"#)
        #expect(own.isEmpty, "a row action of its own: \(own)")
    }

    /// What the mouse changes fades in and out (D-161): a state set straight from onHover snaps.
    /// onHoverFading sets it inside the hover animation.
    @Test
    func hoverNeverSnaps() {
        let found = Self.filesMatching(#"\.onHover\s*\{\s*\w+\s*=\s*\$0"#)
        #expect(found.isEmpty, "a hover that snaps: \(found)")
    }

    /// The one hover (D-540), the twin of Hover_never_lays_a_ground: under the mouse words and icons
    /// grow brighter through Lit, and nothing lays a ground. A ground means "chosen".
    @Test
    func hoverNeverLaysAGround() {
        let grounds = Self.filesMatching(#"\b(hoverLayer|HoverLayer|nsHoverLayer)\b|Theme\.(raised|softFill)\.opacity\((hovering|hovered)\b"#)
        #expect(grounds.isEmpty, "a ground under the mouse: \(grounds)")
        let own = Self.filesMatching(#"easeOut\(duration:\s*0\.12\)"#)
        #expect(own.isEmpty, "a hover with a time of its own: \(own)")
    }

    /// Brightness says "under the mouse" (D-540), so a state is never told by a brighter icon.
    @Test
    func iconActionsKeepOneTone() {
        let found = Self.filesMatching(#"action\("[\w-]+",[^\n]*tone:\s*Theme\.ink"#)
        #expect(found.isEmpty, "an action told apart by Ink: \(found)")
    }

    @Test
    func everyTokenIsInUse() throws {
        let theme = try #require(Self.sources["Theme.swift"])
        let names = theme.matches(of: /static (?:let|var|func) (\w+)/).map { String($0.output.1) }
        let everything = Self.sources.values.joined(separator: "\n")
        let whole = NSRange(everything.startIndex..., in: everything)
        let unused = try Set(names).filter { name in
            try NSRegularExpression(pattern: "(?<![\\w])\(name)(?![\\w])").numberOfMatches(in: everything, range: whole) < 2
        }
        #expect(unused.isEmpty, "unused tokens: \(unused.sorted())")
    }
}
