import AikoKit
import SwiftUI

/// One column of the deck screen: its name and the number of its cards over a list that builds only
/// the rows on screen (D-487) and keeps its scroll when the Office changes.
struct DeckColumnView: View {
    let status: CardStatus
    let rows: [BoardRow]
    let office: OfficeData
    let area: Bool
    @ObservedObject var model: OfficeDeckModel

    var body: some View {
        VStack(spacing: 0) {
            HStack(spacing: 8) {
                OfficeLook.tiny(OfficeLook.head(OfficeLook.columnName(status)), Theme.quietText)
                Spacer(minLength: 0)
                OfficeLook.tiny("\(rows.filter { $0.kind == .card }.count)", Theme.quietText)
            }
            .padding(EdgeInsets(top: 10, leading: 16, bottom: 6, trailing: 16))
            ScrollViewReader { reader in
                ScrollView {
                    LazyVStack(alignment: .leading, spacing: 0) {
                        ForEach(Array(rows.enumerated()), id: \.element.id) { index, row in
                            BoardRowView(status: status, index: index, row: row, rows: rows, office: office, area: area, model: model)
                        }
                        if !rows.contains(where: { $0.kind == .card }) {
                            EmptyColumnLine()
                        }
                    }
                    .background(ScrollFinder { model.places.scrollers[status] = $0 })
                }
                .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(BoardPlaces.space)) }) { model.places.lists[status] = $0 }
                .onAppear { showRelease(reader) }
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .contentShape(Rectangle())
        .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(BoardPlaces.space)) }) { model.places.columns[status] = $0 }
    }

    /// Opened from the terminal on a release: its group comes to the top.
    private func showRelease(_ reader: ScrollViewProxy) {
        guard let release = model.release, let group = rows.first(where: { $0.kind == .group && $0.group == release }) else { return }
        reader.scrollTo(group.id, anchor: .top)
    }
}

/// A row of a column in its place: it slides while a card is dragged over its column, says where it
/// stands, and a card row lifts off when it is dragged.
private struct BoardRowView: View {
    let status: CardStatus
    let index: Int
    let row: BoardRow
    let rows: [BoardRow]
    let office: OfficeData
    let area: Bool
    @ObservedObject var model: OfficeDeckModel

    var body: some View {
        let shift = model.drag.map { CGFloat($0.board.shift(status, index, aim: $0.aim)) } ?? 0
        content
            .opacity(opacity)
            .offset(y: shift)
            .animation(Motion.curve(Motion.standard, RowDragLook.slide), value: shift)
            .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(BoardPlaces.space)) }) { frame in
                model.places.rows[status, default: [:]][row.id] = frame
            }
            .onDisappear { model.places.rows[status]?[row.id] = nil }
    }

    @ViewBuilder private var content: some View {
        switch row.kind {
        case .add:
            AddCardRow(model: model)
        case .group:
            GroupRow(row: row, area: area, model: model)
        case .card:
            if let card = row.card {
                CardRow(card: card, office: office, model: model)
                    // Before the click of the row: a press that moves is a drag, one that does not is a click.
                    .highPriorityGesture(
                        DragGesture(minimumDistance: RowDragLook.start, coordinateSpace: .named(BoardPlaces.space))
                            .onChanged { change in
                                model.dragged(status, index, from: change.startLocation, to: change.location, rows: model.columns(office))
                            }
                            .onEnded { _ in model.letGo() })
            }
        }
    }

    /// The dragged card itself is pale while the pointer is over no column, and gone while the
    /// pale place stands for it.
    private var opacity: Double {
        guard let drag = model.drag, drag.board.from == status, drag.board.index == index else { return 1 }
        return drag.aim == nil ? RowDragLook.pale : 0
    }
}

/// The name of a release or a goal over its cards, and their number in this column. The name of a
/// release opens its window (D-515).
private struct GroupRow: View {
    let row: BoardRow
    let area: Bool
    @ObservedObject var model: OfficeDeckModel

    @State private var hovering = false

    var body: some View {
        HStack(spacing: 8) {
            WithChip(text: title, chip: row.release != nil && area ? Strings.officeGoal : nil)
                .onHover { hovering = $0 && row.release != nil }
                .onTapGesture {
                    if let release = row.release?.number { model.scene?.openRelease(release) }
                }
            Spacer(minLength: 0)
            OfficeLook.tiny("\(row.count)", Theme.quietText)
        }
        .padding(EdgeInsets(top: 10, leading: 16, bottom: 3, trailing: 16))
    }

    private var title: Text {
        let name = row.release?.name ?? (area ? Strings.officeNoGoal : Strings.officeNoRelease)
        return Text(name).font(Theme.mono(Theme.textTiny)).foregroundColor(hovering ? Theme.ink : Theme.muted)
    }
}

/// A card: its title, under it what kind it is when it is not a plain task, the blocker mark, and
/// the session that works on it now (D-509). A click opens its window; the right click its menu.
private struct CardRow: View {
    let card: OfficeCard
    let office: OfficeData
    @ObservedObject var model: OfficeDeckModel

    @State private var hovering = false

    var body: some View {
        CardFace(card: card, office: office)
            .background(Theme.raised.opacity(hovering ? 1 : 0))
            .contentShape(Rectangle())
            .onHover { hovering = $0 && model.drag == nil }
            .onTapGesture { model.click(card.number) }
            .contextMenu { menu }
    }

    /// The menu of a card: its status and its place in focus (D-468), "[x]" for the chosen ones
    /// (D-493).
    @ViewBuilder private var menu: some View {
        ForEach(CardStatus.allCases, id: \.self) { status in
            Button(mark(card.status == status) + OfficeLook.columnName(status)) { model.move(card.number, to: status) }
        }
        Divider()
        ForEach([FocusList.today, .tomorrow, .week], id: \.self) { list in
            Button(mark(card.focus?.list == list) + focusWord(list)) { model.focus(card.number, list) }
                .disabled(card.status == .done)
        }
        if card.focus != nil {
            Button(Strings.officeMenuUnfocus) { model.focus(card.number, nil) }
        }
    }

    private func mark(_ chosen: Bool) -> String {
        chosen ? "[x] " : "[ ] "
    }

    private func focusWord(_ list: FocusList) -> String {
        switch list {
        case .today: return Strings.officeMenuToday
        case .tomorrow: return Strings.officeMenuTomorrow
        case .week: return Strings.officeMenuWeek
        }
    }
}

/// What a card row shows, also as the pale place of a drag.
struct CardFace: View {
    let card: OfficeCard
    let office: OfficeData

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(card.title)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.ink)
                .fixedSize(horizontal: false, vertical: true)
            if !marks.isEmpty {
                HStack(spacing: 8) {
                    ForEach(marks, id: \.self) { mark in
                        switch mark {
                        case .type(let word): OfficeLook.tiny(word, Theme.quietText)
                        case .blocker: BlockerMark(word: Strings.officeTypeBlocker)
                        case .blocked: BlockerMark(word: Strings.officeBlockedMark)
                        }
                    }
                }
                .padding(.top, 1)
            }
            if let holder = OfficeSessions.holderOf(office, card.number) {
                HStack(spacing: 6) {
                    Glyph("square-terminal", .small, Theme.quietText)
                    OfficeLook.tiny(Strings.format(Strings.officeInSession, holder.session), Theme.quietText)
                        .lineLimit(1)
                        .truncationMode(.tail)
                }
                .padding(.top, 1)
            }
        }
        .padding(.horizontal, 16)
        .padding(.vertical, 6)
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private enum Mark: Hashable {
        case type(String)
        case blocker
        case blocked
    }

    /// The type when it is not a task (a blocker as its mark), then the mark of a card that waits.
    private var marks: [Mark] {
        var marks: [Mark] = []
        if card.type == .blocker {
            marks.append(.blocker)
        } else if card.type != .task {
            marks.append(.type(OfficeLook.typeWord(card.type)))
        }
        if OfficeBoard.isBlocked(office, card.number) {
            marks.append(.blocked)
        }
        return marks
    }
}

/// The "+" row of the backlog, or the field of the new card's title while one is typed.
private struct AddCardRow: View {
    @ObservedObject var model: OfficeDeckModel

    @State private var hovering = false
    @FocusState private var focused: Bool

    var body: some View {
        if model.adding {
            TextField("", text: $model.addText)
                .textFieldStyle(.plain)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.ink)
                .focused($focused)
                .onSubmit { model.addCard() }
                .padding(.horizontal, 8)
                .padding(.vertical, 4)
                .background(Theme.background)
                .hairlineFrame()
                .padding(.horizontal, 8)
                .padding(.vertical, 3)
                .onAppear { focused = true }
                // A field that is left empty ends; the field is drawn anew after a card is made.
                .onChange(of: focused) { _, now in
                    if !now && model.addText.trimmingCharacters(in: .whitespaces).isEmpty { model.stopAdding() }
                }
        } else {
            HStack(spacing: 8) {
                Glyph("plus", .small, Theme.quietText)
                Text(Strings.officeNewCard)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.quietText)
            }
            .padding(.horizontal, 16)
            .padding(.vertical, 6)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(Theme.raised.opacity(hovering ? 1 : 0))
            .contentShape(Rectangle())
            .onHover { hovering = $0 }
            .onTapGesture { model.startAdding() }
        }
    }
}

/// What a drag draws over the columns: the light over a column whose group is not on screen, the
/// pale place in the gap and the tilted copy with the shadow of cards.
struct DeckDragLayer: View {
    @ObservedObject var model: OfficeDeckModel
    let office: OfficeData

    var body: some View {
        if let drag = model.drag {
            ZStack(alignment: .topLeading) {
                if let lit = drag.lit, let column = model.places.columns[lit] {
                    Rectangle()
                        .fill(Theme.hoverLayer)
                        .frame(width: column.width, height: column.height)
                        .offset(x: column.minX, y: column.minY)
                }
                if let aim = drag.aim, let top = drag.gapTop, let column = model.places.columns[aim.to] {
                    CardFace(card: drag.card, office: office)
                        .frame(width: drag.size.width, height: drag.size.height, alignment: .topLeading)
                        .opacity(RowDragLook.pale)
                        .offset(x: column.minX, y: top)
                        .animation(Motion.curve(Motion.standard, RowDragLook.slide), value: top)
                        .id(aim.to)
                }
                copy(drag)
            }
            .allowsHitTesting(false)
        }
    }

    /// The copy shows the title only, on the Raised ground, as on Windows.
    private func copy(_ drag: DeckDrag) -> some View {
        Text(drag.card.title)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(Theme.ink)
            .fixedSize(horizontal: false, vertical: true)
            .padding(.horizontal, 16)
            .padding(.vertical, 6)
            .frame(width: drag.size.width, height: drag.size.height, alignment: .topLeading)
            .background(Theme.raised)
            .floatingPanel()
            .rotationEffect(.degrees(drag.landing == nil && !Motion.reduceMotion ? RowDragLook.tilt : 0))
            .offset(x: drag.corner.x, y: drag.corner.y)
    }
}
