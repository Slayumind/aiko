import AikoKit
import AppKit
import SwiftUI

/// The shared parts of the new look, the twins of the files in Theme/ on Windows: a rule, a
/// floating panel, a frame with a title in its line and the mark of a state.
/// A look that a second screen repeats becomes a part here, not a copy.

/// The icons of the slayumind icon set that the marks use, the same path data as SiteIcons.cs.
/// Each is a filled shape in a box of 24, so its lines stay thin at any size.
enum SiteIcons {
    static let check = BarMarks.check

    static let copy =
        "m16,18.5v1c0,2.481-2.019,4.5-4.5,4.5h-7c-2.481,0-4.5-2.019-4.5-4.5v-7c0-2.481,2.019-4.5,4.5-4.5h1"
        + "c.276,0,.5.224.5.5s-.224.5-.5.5h-1c-1.93,0-3.5,1.57-3.5,3.5v7c0,1.93,1.57,3.5,3.5,3.5h7"
        + "c1.93,0,3.5-1.57,3.5-3.5v-1c0-.276.224-.5.5-.5s.5.224.5.5Zm8-14v7c0,2.481-2.019,4.5-4.5,4.5h-7"
        + "c-2.481,0-4.5-2.019-4.5-4.5v-7c0-2.481,2.019-4.5,4.5-4.5h7c2.481,0,4.5,2.019,4.5,4.5Zm-1,0"
        + "c0-1.93-1.57-3.5-3.5-3.5h-7c-1.93,0-3.5,1.57-3.5,3.5v7c0,1.93,1.57,3.5,3.5,3.5h7"
        + "c1.93,0,3.5-1.57,3.5-3.5v-7Z"
}

extension NSBezierPath {
    /// A rectangle with its corners cut at 45 degrees, each by its own size; a size of 0 leaves the
    /// corner square. The island and its landing strip have this shape (D-448). The corner named top
    /// is at minY, so it wants a place where y grows downwards.
    static func cutCorners(_ rect: NSRect, _ corners: Corners) -> NSBezierPath {
        let (topLeft, topRight) = (CGFloat(corners.topLeft), CGFloat(corners.topRight))
        let (bottomRight, bottomLeft) = (CGFloat(corners.bottomRight), CGFloat(corners.bottomLeft))
        let path = NSBezierPath()
        path.move(to: NSPoint(x: rect.minX + topLeft, y: rect.minY))
        path.line(to: NSPoint(x: rect.maxX - topRight, y: rect.minY))
        path.line(to: NSPoint(x: rect.maxX, y: rect.minY + topRight))
        path.line(to: NSPoint(x: rect.maxX, y: rect.maxY - bottomRight))
        path.line(to: NSPoint(x: rect.maxX - bottomRight, y: rect.maxY))
        path.line(to: NSPoint(x: rect.minX + bottomLeft, y: rect.maxY))
        path.line(to: NSPoint(x: rect.minX, y: rect.maxY - bottomLeft))
        path.line(to: NSPoint(x: rect.minX, y: rect.minY + topLeft))
        path.close()
        return path
    }
}

/// A mark drawn as lines in its own box of units, as a Path with a Width and a Height on Windows:
/// a plus, a chevron, a tick, a cross. Nothing is stretched, so the marks of one size line up.
struct PathMark: View {
    let data: String
    let box: CGSize
    var lineWidth: CGFloat = Theme.iconLine
    var tone: Color = Theme.muted

    var body: some View {
        BarMarks.path(data)
            .stroke(Lit(tone), style: StrokeStyle(lineWidth: lineWidth, lineCap: .round, lineJoin: .round))
            .frame(width: box.width, height: box.height)
    }

    static let plus = "M5,0 L5,10 M0,5 L10,5"
    static let chevron = "M0,0 L4,4 L8,0"
    static let saved = "M0,4 L3,7 L9,1"
}

/// A thin line that divides two parts of a screen: across by default, down when asked.
struct Rule: View {
    var down = false

    var body: some View {
        if down {
            Rectangle().fill(Theme.hairline).frame(width: 1)
        } else {
            Rectangle().fill(Theme.hairline).frame(height: 1)
        }
    }
}

extension View {
    /// What floats over the window: a menu, a list, a question. The ground, the line and the one
    /// shadow of Aiko are set here, so every floating thing looks the same (FloatingPanel.cs).
    func floatingPanel() -> some View {
        background(Theme.background)
            .hairlineFrame()
            .shadow(color: .black.opacity(Theme.shadowOpacity), radius: Theme.shadowBlur / 2, y: Theme.shadowOffset)
    }
}

/// A thin frame with a title in a gap of its top line, and an optional second label at the right
/// end of that line. The terminal, the editor and the floating panels use it (D-437, D-441).
struct TitledFrame<Title: View, Aside: View, Content: View>: View {
    var padding = EdgeInsets(top: 8, leading: 12, bottom: 10, trailing: 12)
    var line = Theme.hairline
    @ViewBuilder let title: () -> Title
    @ViewBuilder let aside: () -> Aside
    @ViewBuilder let content: () -> Content

    @State private var titleSize = CGSize.zero
    @State private var asideSize = CGSize.zero

    private static var titleLeft: CGFloat { 14 }
    private static var gap: CGFloat { 6 }

    var body: some View {
        let labelHeight = max(titleSize.height, asideSize.height)
        content()
            .padding(padding)
            .padding(.top, labelHeight)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
            .background(alignment: .topLeading) {
                GeometryReader { box in
                    frameLine(in: box.size, top: labelHeight / 2)
                        .fill(line)
                }
            }
            .overlay(alignment: .topLeading) {
                title()
                    .fixedSize()
                    .onGeometryChange(for: CGSize.self, of: \.size) { titleSize = $0 }
                    .offset(x: Self.titleLeft)
            }
            .overlay(alignment: .topTrailing) {
                // An empty label is measured as 10 by 10 and would cut the line.
                if Aside.self != EmptyView.self {
                    aside()
                        .fixedSize()
                        .onGeometryChange(for: CGSize.self, of: \.size) { asideSize = $0 }
                        .offset(x: -Self.titleLeft)
                }
            }
    }

    /// The four lines as thin filled strips, with gaps where the labels stand.
    private func frameLine(in size: CGSize, top: CGFloat) -> Path {
        var path = Path()
        let bottom = size.height - 1
        let right = size.width - 1
        var from: CGFloat = 0

        func across(_ start: CGFloat, _ end: CGFloat, _ y: CGFloat) {
            if end > start { path.addRect(CGRect(x: start, y: y, width: end - start, height: 1)) }
        }

        if titleSize.width > 0 {
            across(from, Self.titleLeft - Self.gap, top)
            from = Self.titleLeft + titleSize.width + Self.gap
        }
        if asideSize.width > 0 {
            across(from, size.width - Self.titleLeft - asideSize.width - Self.gap, top)
            from = size.width - Self.titleLeft + Self.gap
        }
        across(from, size.width, top)
        across(0, size.width, bottom)
        path.addRect(CGRect(x: 0, y: top, width: 1, height: bottom - top + 1))
        path.addRect(CGRect(x: right, y: top, width: 1, height: bottom - top + 1))
        return path
    }
}

extension TitledFrame where Aside == EmptyView {
    init(
        padding: EdgeInsets = EdgeInsets(top: 8, leading: 12, bottom: 10, trailing: 12),
        line: Color = Theme.hairline,
        @ViewBuilder title: @escaping () -> Title,
        @ViewBuilder content: @escaping () -> Content
    ) {
        self.init(padding: padding, line: line, title: title, aside: { EmptyView() }, content: content)
    }
}
