import AppKit
import SwiftUI

/// Mixing two colours in OKLab, as CSS color-mix(in oklab) does: the steps of brightness of the
/// mockups come out the same. SwiftUI has it only from macOS 15. The twin of Oklab in FlatBar.cs.
enum Oklab {
    /// share of the second colour, 0 to 1.
    static func mix(_ from: Color, _ to: Color, _ share: Double) -> Color {
        let (a, b) = (lab(from), lab(to))
        let mixed = zip(a, b).map { $0 + ($1 - $0) * min(max(share, 0), 1) }
        let l = pow(mixed[0] + 0.3963377774 * mixed[1] + 0.2158037573 * mixed[2], 3)
        let m = pow(mixed[0] - 0.1055613458 * mixed[1] - 0.0638541728 * mixed[2], 3)
        let s = pow(mixed[0] - 0.0894841775 * mixed[1] - 1.2914855480 * mixed[2], 3)
        return Color(
            .sRGB,
            red: gamma(4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s),
            green: gamma(-1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s),
            blue: gamma(-0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s))
    }

    private static func lab(_ colour: Color) -> [Double] {
        let parts = NSColor(colour).usingColorSpace(.sRGB) ?? .black
        let (r, g, b) = (linear(parts.redComponent), linear(parts.greenComponent), linear(parts.blueComponent))
        let l = cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
        let m = cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
        let s = cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b)
        return [
            0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s,
        ]
    }

    private static func linear(_ c: Double) -> Double { c <= 0.04045 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4) }

    private static func gamma(_ linear: Double) -> Double {
        let c = min(max(linear, 0), 1)
        return c <= 0.0031308 ? c * 12.92 : 1.055 * pow(c, 1 / 2.4) - 0.055
    }
}
