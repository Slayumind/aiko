import AikoKit
import SwiftUI

/// A mass (Keyline .kx-mass): a flat field of Pulse with a grain of square points and its lower right
/// corner cut at 45 degrees. Aiko has one, on the last page of the first run (D-665): it is a feast,
/// never a message, and a problem is a strip of its state. It says one word in a hole and is low, with
/// the same room around the letters and around the hole. The twin of Theme/Mass.cs.
struct Mass: View {
    let word: String

    /// The width of the window, for the size of the word.
    var windowWidth: CGFloat = 1000

    /// The open share from the left edge, while the mass opens.
    var open: Double = 1

    var body: some View {
        // A letter brings some room of its own at its sides, so the sides of the hole have holeInset.
        Hole(over: Theme.space10) { Head(text: word, trimmed: true, windowWidth: windowWidth) }
            .padding(Theme.space10)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background {
                ZStack {
                    CutCorner(cut: Theme.cut).fill(Theme.pulse)
                    Grain(period: Theme.grain)
                        .fill(Theme.background.opacity(Theme.grainShare))
                        .clipShape(CutCorner(cut: Theme.cut))
                }
            }
            .clipShape(OpenPart(share: open))
    }
}

/// The place of words on a mass (Keyline .kx-hole): a block of OnPulse, holeInset left and right of the
/// words and holeInsetShort over and under. The twin of Hole in Theme/Mass.cs.
struct Hole<Words: View>: View {
    var over = Theme.holeInsetShort
    @ViewBuilder let words: () -> Words

    var body: some View {
        words()
            .padding(.horizontal, Theme.holeInset)
            .padding(.vertical, over)
            .background(Theme.onPulse)
    }
}

/// A rectangle with its lower right corner cut by this much.
private struct CutCorner: Shape {
    let cut: CGFloat

    func path(in rect: CGRect) -> Path {
        let cut = min(cut, min(rect.width, rect.height))
        var path = Path()
        path.addLines([
            CGPoint(x: rect.minX, y: rect.minY),
            CGPoint(x: rect.maxX, y: rect.minY),
            CGPoint(x: rect.maxX, y: rect.maxY - cut),
            CGPoint(x: rect.maxX - cut, y: rect.maxY),
            CGPoint(x: rect.minX, y: rect.maxY),
        ])
        path.closeSubpath()
        return path
    }
}

/// The grain: in each square of this period, its upper left and lower right quarters.
private struct Grain: Shape {
    let period: CGFloat

    func path(in rect: CGRect) -> Path {
        let half = period / 2
        var path = Path()
        for y in stride(from: rect.minY, to: rect.maxY, by: period) {
            for x in stride(from: rect.minX, to: rect.maxX, by: period) {
                path.addRect(CGRect(x: x, y: y, width: half, height: half))
                path.addRect(CGRect(x: x + half, y: y + half, width: half, height: half))
            }
        }
        return path
    }
}

/// The left part of a thing that opens from its edge.
private struct OpenPart: Shape {
    let share: Double

    func path(in rect: CGRect) -> Path {
        Path(CGRect(x: rect.minX, y: rect.minY, width: (rect.width * share).rounded(), height: rect.height))
    }
}
