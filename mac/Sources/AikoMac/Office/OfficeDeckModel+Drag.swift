import AikoKit
import AppKit
import SwiftUI

/// A card in the air on the deck screen: where it came from, where it would land, and where the
/// pointer holds it. The arithmetic is BoardDrag of the core; this keeps what the screen draws.
struct DeckDrag {
    let board: BoardDrag
    let card: OfficeCard

    /// The rows as they were when the card lifted off: the list holds still until it lands.
    let rows: [CardStatus: [BoardRow]]

    /// Where the pointer took the card, from the corner of its row, and the size of the row.
    let grab: CGSize
    let size: CGSize

    var pointer: CGPoint
    var aim: BoardAim?

    /// The top of the pale place in the gap, when the gap is on screen.
    var gapTop: CGFloat?

    /// The column of another status whose group is not on screen: it lights up instead.
    var lit: CardStatus?

    /// Where the copy glides when it is let go; then it lies flat.
    var landing: CGPoint?

    /// The corner of the copy in the space of the columns.
    var corner: CGPoint {
        landing ?? CGPoint(x: pointer.x - grab.width, y: pointer.y - grab.height)
    }
}

/// Where the rows and the lists of the deck screen stand, in the space of the columns. The rows
/// write it as SwiftUI lays them out; only the drag reads it.
@MainActor
final class BoardPlaces {
    /// The space of the columns that every place here is measured in.
    nonisolated static let space = "office board"

    /// The place of each row on screen, without its slide, by the id of the row.
    var rows: [CardStatus: [String: CGRect]] = [:]

    /// Each column whole, and the list under its name.
    var columns: [CardStatus: CGRect] = [:]
    var lists: [CardStatus: CGRect] = [:]

    /// The scroll view of each list, for the scroll near its edge.
    var scrollers: [CardStatus: () -> NSScrollView?] = [:]

    /// The corner of the columns in the window, from its top left, for a check that drags with
    /// the mouse.
    var origin = CGPoint.zero

    /// A column as the drag sees it: its rows, the spans of the rows on screen and its list.
    func column(_ status: CardStatus, _ rows: [BoardRow]) -> BoardColumn {
        var spans: [Int: BoardSpan] = [:]
        for (at, row) in rows.enumerated() {
            if let frame = self.rows[status]?[row.id] {
                spans[at] = BoardSpan(top: frame.minY, height: frame.height)
            }
        }

        let list = lists[status] ?? .zero
        return BoardColumn(status: status, rows: rows, spans: spans, listTop: list.minY, listBottom: list.maxY)
    }

    /// The column under a point, if any.
    func status(at point: CGPoint) -> CardStatus? {
        columns.first { $0.value.minX <= point.x && point.x < $0.value.maxX && $0.value.minY <= point.y && point.y <= $0.value.maxY }?.key
    }
}

/// Dragging a card between the columns and inside its group (D-468), the twin of
/// OfficeDeckView.Drag.cs: after 6 points the card lifts off, tilted a little and with a shadow, and
/// follows the pointer. The cards of its column close up behind it; where it would land, the cards
/// slide apart and a pale place stands in the gap. Let go, the copy glides into the gap.
extension OfficeDeckModel {
    /// How near the edge of a list the pointer scrolls it.
    private static let edgeRoom: CGFloat = 32

    /// The pointer moved with the button down on the row at this place of a column.
    func dragged(_ status: CardStatus, _ index: Int, from start: CGPoint, to pointer: CGPoint, rows: [CardStatus: [BoardRow]]) {
        if drag == nil {
            lift(status, index, at: start, rows: rows)
        }

        if drag?.landing == nil {
            follow(pointer)
        }
    }

    func letGo() {
        land(drop: true)
    }

    /// For a picture of the checks: the card lifts off as if it were pressed in its middle and the
    /// pointer moved by this much, and stays there. False when the card is not on screen.
    func holdForCheck(_ number: Int, by: CGSize, office: OfficeData) -> Bool {
        let rows = columns(office)
        for (status, column) in rows {
            guard let index = column.firstIndex(where: { $0.card?.number == number }),
                  let frame = places.rows[status]?[column[index].id] else { continue }
            let middle = CGPoint(x: frame.midX, y: frame.midY)
            dragged(status, index, from: middle, to: CGPoint(x: middle.x + by.width, y: middle.y + by.height), rows: rows)
            return drag != nil
        }
        return false
    }

    private func lift(_ status: CardStatus, _ index: Int, at start: CGPoint, rows: [CardStatus: [BoardRow]]) {
        guard let column = rows[status], let board = BoardDrag.of(places.column(status, column), index: index),
              let card = column[index].card, let frame = places.rows[status]?[column[index].id] else { return }
        note = nil
        drag = DeckDrag(
            board: board, card: card, rows: rows,
            grab: CGSize(width: start.x - frame.minX, height: start.y - frame.minY), size: frame.size,
            pointer: start)
    }

    private func follow(_ pointer: CGPoint) {
        guard var moved = drag else { return }
        moved.pointer = pointer
        moved.aim = nil
        moved.gapTop = nil
        moved.lit = nil
        if let status = places.status(at: pointer), let rows = moved.rows[status] {
            scrollNearEdge(status, pointer)
            let column = places.column(status, rows)
            let aim = moved.board.aim(column, middle: pointer.y - moved.grab.height + moved.board.height / 2)
            moved.aim = aim
            moved.gapTop = moved.board.gapTop(column, aim: aim).map { CGFloat($0) }
            if moved.gapTop == nil && status != moved.board.from {
                moved.lit = status
            }
        }
        drag = moved
    }

    /// The copy glides into the gap, or back to its own place when the drag was lost, and goes;
    /// then the card is placed and the rows take their new order without a slide.
    private func land(drop: Bool) {
        guard var landed = drag, landed.landing == nil else { return }
        if !drop {
            landed.aim = nil
            landed.gapTop = nil
            landed.lit = nil
        }

        let home = places.rows[landed.board.from]?[BoardRow.card(landed.card, in: landed.board.group).id]?.origin
        let spot: CGPoint?
        if let aim = landed.aim, let top = landed.gapTop, let left = places.columns[aim.to]?.minX {
            spot = CGPoint(x: left, y: top)
        } else {
            spot = landed.aim == nil ? home : nil
        }

        // A card let go over a column where its group is not on screen goes there without a glide.
        guard let spot, !Motion.reduceMotion else {
            finish(landed, drop: drop)
            return
        }

        drag = landed
        withAnimation(.easeOut(duration: RowDragLook.land)) {
            drag?.landing = spot
        } completion: { [weak self] in
            self?.finish(landed, drop: drop)
        }
    }

    private func finish(_ landed: DeckDrag, drop: Bool) {
        var still = Transaction()
        still.disablesAnimations = true
        withTransaction(still) {
            drag = nil
            droppedAt = Date()
            if drop, let aim = landed.aim, let rows = landed.rows[aim.to],
               landed.board.changes(aim, places.column(aim.to, rows)) {
                change { OfficeBoard.drop($0, landed.card.number, aim.to, aim.before, OfficeStore.now) }
            }
        }
    }

    /// Near the top or the bottom edge of a list the list scrolls towards the pointer.
    private func scrollNearEdge(_ status: CardStatus, _ pointer: CGPoint) {
        guard let list = places.lists[status], let scroll = places.scrollers[status]?(),
              let document = scroll.documentView else { return }
        let fromTop = pointer.y - list.minY
        let fromBottom = list.maxY - pointer.y
        let step = fromTop < Self.edgeRoom ? -(Self.edgeRoom - fromTop) : fromBottom < Self.edgeRoom ? Self.edgeRoom - fromBottom : 0
        guard step != 0 else { return }

        let clip = scroll.contentView
        let most = max(0, document.frame.height - clip.bounds.height)
        var origin = clip.bounds.origin
        origin.y = min(max(origin.y + (document.isFlipped ? step : -step), 0), most)
        clip.scroll(to: origin)
        scroll.reflectScrolledClipView(clip)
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
