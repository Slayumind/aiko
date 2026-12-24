import AikoKit
import SwiftUI

/// A mass (Keyline .kx-mass): a flat field of Pulse with a grain of square points and its lower right
/// corner cut at 45 degrees, for an empty screen or a front page. Its head stands in a hole at the lower
/// left. The twin of Theme/Mass.cs.
struct Mass: View {
    /// The height of a mass with a head on it (Mass.FullHeight).
    static let fullHeight: CGFloat = 200

    let head: Head

    /// Nil is as high as the head with its room.
    var height: CGFloat? = Mass.fullHeight

    /// The open share from the left edge, while the mass opens.
    var open: Double = 1

    var body: some View {
        head
            .padding(.horizontal, Theme.holeInset)
            .padding(.top, Theme.space10)
            .padding(.bottom, Theme.holeInsetShort)
            .background(Theme.onPulse)
            .padding(Theme.space16)
            .frame(maxWidth: .infinity, alignment: .leading)
            .frame(minHeight: height, alignment: .bottomLeading)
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
