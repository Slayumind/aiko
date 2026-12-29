import AikoKit
import AppKit
import SwiftUI

/// One element of a column as the screen lays it out: a row with the number it drags with, or a
/// line between rows (the name of a group, an empty text) with id nil. The key is stable over a
/// reload, so the list keeps its rows.
struct ColumnLine {
    let key: String
    let id: Int?
}

/// A row of a board in the air, and where the rows stand (D-482, D-492). The twin of
/// ColumnDrag.cs, as the sessions and the cards are dragged: after 6 points a copy of the row lifts
/// off, tilted a little and with a shadow, and follows the pointer. The rows of its column close
/// up behind it; in the column under the pointer the rows slide apart where it will land, and a
/// pale place stands in the gap. Let go, the copy glides into the gap, and the screen is told the
/// row, the column and the row it now stands before. The arithmetic is ColumnDrag of the core.
@MainActor
final class ColumnDragModel: ObservableObject {
    /// The space of the columns that the pointer and the columns are measured in.
    nonisolated static let space = "office columns"

    /// The space of the rows of all columns: they keep their places there while the board scrolls.
    nonisolated static let panelSpace = "office rows"

    /// How near the edge of a list the pointer scrolls it.
    private static let edgeRoom: CGFloat = 32

    struct Lifted {
        let drag: ColumnDrag

        /// The column and the place in it of every element, by its key, as the drag started.
        let places: [String: (column: Int, at: Int)]

        /// Where the pointer took the row, from its corner, and the size of the row.
        let grab: CGSize
        let size: CGSize

        var pointer: CGPoint
        var aim: ColumnAim?

        /// Where the copy glides when it is let go; then it lies flat.
        var landing: CGPoint?

        var corner: CGPoint {
            landing ?? CGPoint(x: pointer.x - grab.width, y: pointer.y - grab.height)
        }
    }

    @Published private(set) var lifted: Lifted?

    /// Where the columns, their lists, the moving content of the lists and the elements stand. Not
    /// published: the views report it as they are laid out, and only the drag reads it.
    var columns: [Int: CGRect] = [:]
    var lists: [Int: CGRect] = [:]
    var panels: [Int: CGRect] = [:]
    var items: [Int: [String: CGRect]] = [:]
    var scrollers: [Int: () -> NSScrollView?] = [:]

    /// Whether a row may land in a column.
    var takes: (Int) -> Bool = { _ in true }

    /// The corner of the columns in the window, from its top left, for a check that drags with the
    /// mouse.
    var origin = CGPoint.zero

    /// The row was let go: its number, the column and the number of the row it now stands before.
    var dropped: ((Int, Int, Int?) -> Void)?

    /// When the last drag ended: the click of the same press must not open the row.
    private var droppedAt = Date.distantPast

    /// Esc while a row is in the air puts it back: the twin of ColumnDrag.OnKey on Windows.
    private var escWatch: Any?

    var dragging: Bool { lifted != nil }

    /// The pointer moved with the button down on the row with this number. lines: the elements of
    /// every column in their order, as the screen draws them now.
    func dragged(_ id: Int, from start: CGPoint, to pointer: CGPoint, lines: [[ColumnLine]]) {
        if lifted == nil {
            lift(id, at: start, lines: lines)
        }

        if lifted?.landing == nil {
            follow(pointer)
        }
    }

    func letGo() {
        land(drop: true)
    }

    /// A click opens the row, unless it ends a drag.
    func click(_ open: () -> Void) {
        if lifted == nil && Date().timeIntervalSince(droppedAt) > RowDragLook.land * 2 {
            open()
        }
    }

    /// How far an element stands from its place while a row is in the air.
    func shift(_ key: String) -> CGFloat {
        guard let lifted, let place = lifted.places[key] else { return 0 }
        return CGFloat(lifted.drag.shift(place.column, place.at, aim: lifted.aim))
    }

    /// The dragged row itself is gone from its list: the copy and the pale place stand for it.
    func isLifted(_ id: Int?) -> Bool {
        id != nil && lifted?.drag.id == id
    }

    /// The pale place in the gap, in the space of the columns; nil when it is out of its list.
    var gap: CGRect? {
        guard let lifted, let aim = lifted.aim, let column = columns[aim.column], let panel = panels[aim.column],
              let list = lists[aim.column] else { return nil }
        let place = CGRect(x: column.minX, y: panel.minY + aim.gap, width: column.width, height: lifted.size.height)
        return place.minY >= list.minY - 1 && place.maxY <= list.maxY + 1 ? place : nil
    }

    /// The middle of a row in the space of the columns.
    func middle(of id: Int, lines: [[ColumnLine]]) -> CGPoint? {
        for (column, inColumn) in lines.enumerated() {
            guard let line = inColumn.first(where: { $0.id == id }), let frame = items[column]?[line.key],
                  let panel = panels[column], let area = columns[column] else { continue }
            return CGPoint(x: area.midX, y: panel.minY + frame.midY)
        }
        return nil
    }

    private func lift(_ id: Int, at start: CGPoint, lines: [[ColumnLine]]) {
        var columns: [[ColumnItem]] = []
        var places: [String: (column: Int, at: Int)] = [:]
        for (column, inColumn) in lines.enumerated() {
            var items: [ColumnItem] = []
            for line in inColumn {
                guard let frame = self.items[column]?[line.key] else { continue }
                places[line.key] = (column, items.count)
                items.append(ColumnItem(id: line.id, top: frame.minY, height: frame.height))
            }
            columns.append(items)
        }

        guard let drag = ColumnDrag.of(columns, id: id), let panel = panels[drag.from],
              let area = self.columns[drag.from] else { return }
        let row = columns[drag.from][drag.index]
        let corner = CGPoint(x: area.minX, y: panel.minY + row.top)
        lifted = Lifted(
            drag: drag, places: places,
            grab: CGSize(width: start.x - corner.x, height: start.y - corner.y),
            size: CGSize(width: area.width, height: row.height),
            pointer: start)
        escWatch = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
            guard let self, self.dragging, KeyNames.of(event) == InputMap.key(.back) else { return event }
            self.land(drop: false)
            return nil
        }
    }

    private func follow(_ pointer: CGPoint) {
        guard var moved = lifted else { return }
        moved.pointer = pointer
        moved.aim = nil
        if let column = columns.first(where: { $0.value.minX <= pointer.x && pointer.x < $0.value.maxX })?.key, takes(column),
           let panel = panels[column] {
            scrollNearEdge(column, pointer)
            let middle = pointer.y - moved.grab.height + moved.size.height / 2 - panel.minY
            moved.aim = moved.drag.aim(column, middle: Double(middle))
        }
        lifted = moved
    }

    /// The copy glides into the gap, or back to its own place when the drag was lost, and goes;
    /// then the drop is told and the rows take their new order without a slide.
    private func land(drop: Bool) {
        guard var landed = lifted, landed.landing == nil else { return }
        if !drop {
            landed.aim = nil
        }

        let spot: CGPoint?
        if let place = gap, landed.aim != nil {
            spot = place.origin
        } else {
            landed.aim = nil
            let from = landed.drag.from
            spot = panels[from].flatMap { panel in
                columns[from].map { CGPoint(x: $0.minX, y: panel.minY + landed.drag.columns[from][landed.drag.index].top) }
            }
        }

        guard let spot, !Motion.reduceMotion else {
            finish(landed)
            return
        }

        lifted = landed
        withAnimation(.easeOut(duration: RowDragLook.land)) {
            lifted?.landing = spot
        } completion: { [weak self] in
            self?.finish(landed)
        }
    }

    private func finish(_ landed: Lifted) {
        var still = Transaction()
        still.disablesAnimations = true
        if let escWatch {
            NSEvent.removeMonitor(escWatch)
            self.escWatch = nil
        }

        withTransaction(still) {
            lifted = nil
            droppedAt = Date()
            if let aim = landed.aim {
                dropped?(landed.drag.id, aim.column, aim.before)
            }
        }
    }

    /// Near the top or the bottom edge of a list the list scrolls towards the pointer.
    private func scrollNearEdge(_ column: Int, _ pointer: CGPoint) {
        guard let list = lists[column], let scroll = scrollers[column]?(), let document = scroll.documentView else { return }
        let fromTop = pointer.y - list.minY
        let fromBottom = list.maxY - pointer.y
        let step = fromTop >= 0 && fromTop < Self.edgeRoom ? -(Self.edgeRoom - fromTop)
            : fromBottom >= 0 && fromBottom < Self.edgeRoom ? Self.edgeRoom - fromBottom : 0
        guard step != 0 else { return }

        let clip = scroll.contentView
        let most = max(0, document.frame.height - clip.bounds.height)
        var origin = clip.bounds.origin
        origin.y = min(max(origin.y + (document.isFlipped ? step : -step), 0), most)
        clip.scroll(to: origin)
        scroll.reflectScrolledClipView(clip)
    }
}

/// An element of a column in its place: it tells the drag where it stands in its list and slides
/// while a row is in the air. The dragged row itself is gone while the copy stands for it.
struct ColumnPlace: ViewModifier {
    let column: Int
    let line: ColumnLine
    @ObservedObject var drag: ColumnDragModel

    func body(content: Content) -> some View {
        content
            .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(ColumnDragModel.panelSpace)) }) { frame in
                drag.items[column, default: [:]][line.key] = frame
            }
            .onDisappear { drag.items[column]?[line.key] = nil }
            .offset(y: drag.shift(line.key))
            .animation(Motion.curve(Motion.standard, RowDragLook.slide), value: drag.shift(line.key))
            .opacity(drag.isLifted(line.id) ? 0 : 1)
    }
}

/// A row that drags: a press that moves 6 points lifts it off, one that does not is a click. A row
/// that may not move, such as a shipped release, is only clicked.
struct DragRow<Face: View>: View {
    let column: Int
    let line: ColumnLine
    let movable: Bool
    let lines: () -> [[ColumnLine]]
    let open: () -> Void
    @ObservedObject var drag: ColumnDragModel
    @ViewBuilder let face: () -> Face

    @State private var hovering = false

    var body: some View {
        let row = face()
            .frame(maxWidth: .infinity, alignment: .leading)
            .lit(hovering)
            .contentShape(Rectangle())
            .onHoverFading { hovering = $0 && !drag.dragging }
            .onTapGesture { drag.click(open) }
            .modifier(ColumnPlace(column: column, line: line, drag: drag))
        if movable, let id = line.id {
            row.highPriorityGesture(
                DragGesture(minimumDistance: RowDragLook.start, coordinateSpace: .named(ColumnDragModel.space))
                    .onChanged { change in drag.dragged(id, from: change.startLocation, to: change.location, lines: lines()) }
                    .onEnded { _ in drag.letGo() })
        } else {
            row
        }
    }
}

/// What a drag draws over the columns: the pale place in the gap and the tilted copy on the
/// Raised ground with the shadow of what floats.
struct ColumnDragLayer<Face: View>: View {
    @ObservedObject var drag: ColumnDragModel
    @ViewBuilder let face: (Int) -> Face

    var body: some View {
        if let lifted = drag.lifted {
            ZStack(alignment: .topLeading) {
                if let gap = drag.gap {
                    face(lifted.drag.id)
                        .frame(width: gap.width, height: gap.height, alignment: .topLeading)
                        .opacity(RowDragLook.pale)
                        .offset(x: gap.minX, y: gap.minY)
                        .animation(Motion.curve(Motion.standard, RowDragLook.slide), value: gap.minY)
                }
                face(lifted.drag.id)
                    .frame(width: lifted.size.width, height: lifted.size.height, alignment: .topLeading)
                    .background(Theme.raised)
                    .floatingPanel()
                    .rotationEffect(.degrees(lifted.landing == nil && !Motion.reduceMotion ? RowDragLook.tilt : 0))
                    .offset(x: lifted.corner.x, y: lifted.corner.y)
            }
            .allowsHitTesting(false)
        }
    }
}

/// Finds the scroll view a list stands in, so a drag can scroll it near its edge.
struct ScrollFinder: NSViewRepresentable {
    let found: (@escaping () -> NSScrollView?) -> Void

    func makeNSView(context: Context) -> NSView {
        let view = FinderView()
        found { [weak view] in view?.enclosingScrollView }
        return view
    }

    func updateNSView(_ view: NSView, context: Context) {}

    private final class FinderView: NSView {
        override func hitTest(_ point: NSPoint) -> NSView? { nil }
    }
}

/// The columns of a board (D-554, D-595): the heads in their own row over a hairline, the rows under
/// it in one scroll. A column never gets narrower than least: past that the board is wider than its
/// room and scrolls sideways, heads and rows together. The rows drag between the columns.
struct BoardStage<Head: View, Rows: View, Face: View>: View {
    let count: Int
    let least: CGFloat
    var headBottom: CGFloat = 16
    @ObservedObject var drag: ColumnDragModel
    /// The row a step selected: it comes into sight.
    let follow: String?
    /// Whether a row may land in a column: a shipped release has no place to be dropped into.
    var takes: (Int) -> Bool = { _ in true }
    /// A click on empty space.
    let cleared: () -> Void
    @ViewBuilder let head: (Int) -> Head
    @ViewBuilder let rows: (Int) -> Rows
    @ViewBuilder let face: (Int) -> Face

    @State private var scrolled: CGFloat = 0

    private var gaps: CGFloat { PlanLook.columnGap * CGFloat(max(0, count - 1)) }

    var body: some View {
        GeometryReader { room in
            let width = max(least * CGFloat(count) + gaps, room.size.width - 2 * Theme.pageGutter)
            let column = ((width - gaps) / CGFloat(max(1, count))).rounded(.down)
            VStack(spacing: 0) {
                // The heads stand on the foot of their row: a month over a count lifts none of them.
                columns(column, foot: true) { head($0) }
                    .padding(.horizontal, Theme.pageGutter)
                    .padding(.bottom, headBottom)
                    .offset(x: scrolled)
                    .frame(width: room.size.width, alignment: .leading)
                    .clipped()
                Rule()
                GeometryReader { below in
                    scroll(column, below.size)
                        .scrollEdges(offset: -scrolled, viewport: below.size.width, extent: width + 2 * Theme.pageGutter)
                }
            }
        }
    }

    private func columns<Content: View>(_ width: CGFloat, foot: Bool = false, @ViewBuilder _ content: @escaping (Int) -> Content) -> some View {
        HStack(alignment: foot ? .bottom : .top, spacing: PlanLook.columnGap) {
            ForEach(0..<count, id: \.self) { at in
                VStack(alignment: .leading, spacing: 0) { content(at) }.frame(width: width, alignment: foot ? .bottomLeading : .topLeading)
            }
        }
    }

    private func scroll(_ column: CGFloat, _ room: CGSize) -> some View {
        ScrollViewReader { reader in
            ScrollView([.horizontal, .vertical]) {
                columns(column) { rows($0) }
                    .overlay(alignment: .topLeading) { places(column) }
                    .coordinateSpace(name: ColumnDragModel.panelSpace)
                    .padding(EdgeInsets(top: 10, leading: Theme.pageGutter, bottom: 16, trailing: Theme.pageGutter))
                    .frame(minWidth: room.width, minHeight: room.height, alignment: .topLeading)
                    .background(ScrollFinder { found in (0..<count).forEach { drag.scrollers[$0] = found } })
                    .emptyClick(cleared)
                    .onGeometryChange(for: CGFloat.self, of: { $0.frame(in: .named(ColumnDragModel.space)).minX }) { scrolled = $0 }
            }
            .onChange(of: follow, initial: true) { _, row in
                if let row { DispatchQueue.main.async { reader.scrollTo(row) } }
            }
        }
        .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(ColumnDragModel.space)) }) { frame in
            (0..<count).forEach { drag.lists[$0] = frame }
        }
        .coordinateSpace(name: ColumnDragModel.space)
        .onGeometryChange(for: CGPoint.self, of: { $0.frame(in: .global).origin }) { drag.origin = $0 }
        .overlay(alignment: .topLeading) { ColumnDragLayer(drag: drag, face: face) }
        .clipped()
    }

    /// Where each column stands under the pointer: as tall as the tallest one.
    private func places(_ column: CGFloat) -> some View {
        HStack(spacing: PlanLook.columnGap) {
            ForEach(0..<count, id: \.self) { at in
                Color.clear
                    .frame(width: column)
                    .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(ColumnDragModel.space)) }) { frame in
                        drag.columns[at] = frame
                        drag.panels[at] = frame
                    }
            }
        }
        .allowsHitTesting(false)
        .onAppear { drag.takes = takes }
    }
}

extension View {
    /// The name BoardStage brings a row into sight by. It takes the gutters of the page with it: by the row
    /// alone, a stage narrower than a column stopped with its words at the very edge.
    func followed(_ key: String) -> some View {
        background { Color.clear.id(key).padding(.horizontal, -Theme.pageGutter) }
    }
}

/// The head of a column of the Plan (Keyline .kx-headline), the twin of OfficeParts.Headline: the
/// name of the horizon as a head of the set, small while the column is narrower than 300, its count
/// at the right in the title size, and over the count a quiet reason such as the norm of an
/// over-full day. The two stand on one bottom line.
struct Headline: View {
    let name: String
    let count: String
    var countTone = Theme.muted
    var above: String?

    @State private var width: CGFloat = 0

    var body: some View {
        HStack(alignment: .bottom, spacing: Theme.space12) {
            Head(text: name, small: width < 300)
            Spacer(minLength: 0)
            VStack(alignment: .trailing, spacing: 0) {
                if let above {
                    SmallText(above, Theme.quietText).fixedSize()
                }
                SmallText(count, countTone, size: Theme.textTitle).fixedSize()
            }
        }
        .background(GeometryReader { place in
            Color.clear.onAppear { width = place.size.width }.onChange(of: place.size.width) { _, now in width = now }
        })
    }
}
