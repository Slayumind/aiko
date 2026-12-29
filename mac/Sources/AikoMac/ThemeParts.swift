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

    static let chevron = "M0,0 L4,4 L8,0"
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
            .liftShadow()
    }

    /// The one shadow of Aiko, under the whole view. SwiftUI would cast one from every part, and each
    /// part would lie in the shadow of the next.
    func liftShadow() -> some View {
        compositingGroup()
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
                FrameLabels(left: Self.titleLeft, gap: Self.gap) {
                    title()
                        .lineLimit(1)
                        .truncationMode(.tail)
                        .onGeometryChange(for: CGSize.self, of: \.size) { titleSize = $0 }
                    // An empty label is measured as 10 by 10 and would cut the line.
                    if Aside.self != EmptyView.self {
                        aside()
                            .onGeometryChange(for: CGSize.self, of: \.size) { asideSize = $0 }
                            .onDisappear { asideSize = .zero }
                    }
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

/// The title at the left end of the top line of a frame and the second label, if there is one, at its
/// right end. Each stands in the middle of the band of the taller one, so the two read on one line.
private struct FrameLabels: Layout {
    let left: CGFloat
    let gap: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let sizes = proposals(subviews, proposal.width ?? .infinity).enumerated().map { subviews[$0.offset].sizeThatFits($0.element) }
        let own = sizes.map(\.width).reduce(2 * left, +) + (sizes.count > 1 ? 2 * gap : 0)
        return CGSize(width: proposal.width ?? own, height: sizes.map(\.height).max() ?? 0)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        for (at, room) in proposals(subviews, bounds.width).enumerated() {
            let size = subviews[at].sizeThatFits(room)
            let x = at == 0 ? bounds.minX + left : bounds.maxX - left - size.width
            subviews[at].place(at: CGPoint(x: x, y: bounds.minY + ((bounds.height - size.height) / 2).rounded()), proposal: room)
        }
    }

    /// The room of each label: whole while both fit, else shared (frameTitleWidth).
    private func proposals(_ subviews: Subviews, _ width: CGFloat) -> [ProposedViewSize] {
        let whole = subviews.map { $0.sizeThatFits(.unspecified).width }
        let title = whole.first ?? 0, aside = whole.count > 1 ? whole[1] : 0
        let room = max(0, width - 2 * left - (whole.count > 1 ? 2 * gap : 0))
        guard title + aside > room else { return whole.map { _ in .unspecified } }
        let first = CGFloat(frameTitleWidth(title: Double(title), aside: Double(aside), room: Double(room)))
        return [first, max(0, room - first)].prefix(whole.count).map { ProposedViewSize(width: $0, height: nil) }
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
