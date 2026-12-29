import AppKit

/// The font manager of the app. SwiftTerm asks it for the italics of the font of the terminal and takes
/// no font of its own for them; for a family with no italics the system gives the upright letters back,
/// and the voice of Aiko stood straight in a session. Such a font is leaned instead.
final class LeaningFontManager: NSFontManager {
    override func convert(_ font: NSFont, toHaveTrait trait: NSFontTraitMask) -> NSFont {
        let found = super.convert(font, toHaveTrait: trait)
        if !trait.contains(.italicFontMask) || traits(of: found).contains(.italicFontMask) { return found }

        let rest = trait.subtracting(.italicFontMask)
        return Theme.leaned(rest.isEmpty ? font : super.convert(font, toHaveTrait: rest))
    }
}
