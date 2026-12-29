import AikoKit
import AppKit
import SwiftUI

/// One deck (D-554, D-588): five columns of the row, Today to Done, with their counts and no bars,
/// the cards grouped by release in roadmap order, «Без релиза» after them, and at the end of «Готово»
/// the shipped releases folded into one line each; or the months of its releases (D-595). A click
/// selects a card or a release, the rest fades and the panel at the right shows the selected. A card
/// is dragged between the columns and inside its group, or moved with Shift+←→. N types a new card at
/// the top of Later, E edits the deck, Esc clears the selection and then goes back. The twin of
/// OfficeDeckView.cs.
@MainActor
final class DeckScreen: OfficeScreen {
    let deck: String
    private let environment: String?

    @Published private(set) var scale: DeckScale
    @Published private(set) var pick: DeckPick?
    @Published private(set) var follow: String?

    /// The field of a new card's title is open at the top of Later.
    @Published private(set) var adding = false

    private(set) var board: DeckBoard?
    private(set) var months: [DeckMonthColumn] = []
    let drag = ColumnDragModel()

    init(scene: OfficeScene, place: OfficePlace) {
        deck = place.deck ?? ""
        environment = place.environment
        // A card stands only in the days.
        scale = place.card == nil ? scene.deckScale : .day
        super.init(scene: scene)
        // Opened on a card or a release (D-497, D-579): it is selected, in the panel, and comes into
        // view.
        pick = place.card.map(DeckPick.ofCard) ?? place.release.map(DeckPick.ofRelease)
        follow = pick.map(Self.key)
        drag.dropped = { [weak self] id, column, before in self?.dropped(id, column, before) }
    }

    var store: OfficeStore? { scene?.storeOf(environment) }

    override var selected: OfficeWork? {
        guard let store, let pick else { return nil }
        return OfficeWork(store: store, kind: pick.kind == .card ? .card : .release, number: pick.number)
    }

    /// The release of this month, named in the head.
    var now: OfficeRelease? {
        board?.releases.first.flatMap { OfficeReleases.columnOf($0, OfficeStore.today) == .thisMonth ? $0 : nil }
    }

    override func refresh() {
        guard let scene, let store else { return }
        board = OfficeBoard.board(store.office, deck, OfficeStore.today, scene.signs(store))
        months = DeckMonths.board(store.office, deck, OfficeStore.today)
        if board.map({ !DeckSelection.on(pick, $0) }) ?? true || (scale == .month && pick?.kind == .card) {
            pick = nil
        }
        changed()
    }

    override func clearSelection() { select(nil) }

    func select(_ picked: DeckPick?) {
        pick = picked.flatMap { DeckSelection.toggle(pick, $0) }
        changed()
    }

    /// The neighbour card of the deck, set and not toggled, so the edge keeps it.
    override func step(_ step: Int) {
        guard let board else { return }
        pick = scale == .month ? BoardStep.months(months, pick, step) : BoardStep.deck(board, pick, step)
        follow = pick.map(Self.key)
        changed()
    }

    /// Day or month (D-595): the selection of a card does not go to the months; a release stays.
    func rescale(_ next: DeckScale) {
        guard next != scale else { return }
        scale = next
        scene?.deckScale = next
        if next == .month, pick?.kind == .card { pick = nil }
        changed()
    }

    /// A release of this deck is selected in place, in the month it stands in (D-586, AIKO-654).
    override func selectRelease(_ store: OfficeStore, _ number: Int) -> Bool {
        guard store === self.store, store.office.findRelease(number)?.deck == deck else { return false }
        pick = .ofRelease(number)
        changed()
        return true
    }

    // ---- a new card ----

    func startAdding() {
        guard board != nil else { return }
        rescale(.day)
        adding = true
        // The field stands in Later, which a narrow window has past its edge.
        follow = Self.newCard
    }

    /// Enter makes the card at the end of the backlog, and the field stays for the next one.
    func add(_ title: String) {
        guard let store, !title.trimmingCharacters(in: .whitespaces).isEmpty else { return }
        let deck = deck
        scene?.change(store) { OfficeCards.add($0, deck, title, OfficeStore.now, .owner) }
    }

    func stopAdding() {
        adding = false
        if follow == Self.newCard { follow = nil }
    }

    // ---- the drag ----

    static let newCard = "new"

    static func key(_ pick: DeckPick) -> String { (pick.kind == .card ? "card:" : "release:") + "\(pick.number)" }

    static func groupKey(_ column: DeckColumn, _ group: DeckGroup) -> String {
        "group:\(column.when.rawValue):\(group.release.map { "\($0.number)" } ?? "")"
    }

    var lines: [[ColumnLine]] {
        if scale == .month {
            return months.map { column in
                column.rows.map { ColumnLine(key: "release:\($0.release.number)", id: $0.shipped ? nil : $0.release.number) }
            }
        }
        return (board?.columns ?? []).map { column in
            column.groups.flatMap { group in
                [ColumnLine(key: Self.groupKey(column, group), id: nil)]
                    + group.cards.map { ColumnLine(key: "card:\($0.card.number)", id: $0.card.number) }
            }
        }
    }

    private func dropped(_ id: Int, _ at: Int, _ beforeId: Int?) {
        if scale == .month { droppedRelease(id, at, beforeId) } else { droppedCard(id, at, beforeId) }
    }

    /// A card was let go in a column: it takes that place of the row and stays in its group, above the
    /// card of its group it was let go before. Let go where it was, nothing changes.
    private func droppedCard(_ id: Int, _ at: Int, _ beforeId: Int?) {
        guard let store, let board, let card = board.find(id), board.columns.indices.contains(at) else { return }
        let when = OfficeBoard.row[at]
        let target = board.columns[at]
        let before = OfficeBoard.before(target, card, beforeId)
        guard when != card.card.when || before != target.nextInGroup(card) else { return }
        scene?.change(store) { OfficeBoard.drop($0, id, when, before, OfficeStore.now) }
    }

    /// A release was let go in a month: it takes that month, above the release it was let go before.
    /// Let go where it was, nothing changes. The owner moves it.
    private func droppedRelease(_ id: Int, _ at: Int, _ before: Int?) {
        guard let store, let release = store.office.findRelease(id), OfficePlan.months.indices.contains(at),
              DeckMonths.columnOf(release, OfficeStore.today) != DeckMonth.allCases[at] || before != months[at].next(id) else { return }
        scene?.change(store) { OfficeReleases.plan($0, id, OfficePlan.months[at], OfficeStore.today, .owner, before: before) }
    }

    // ---- the keys ----

    /// The pairs of the card or release in the panel, or the keys of the deck (D-579).
    override var keyActions: [KeyAction] {
        if let pageKeys { return pageKeys }
        return scene?.keys(DeckSelection.deckKeys(selected: pick != nil, area: board?.area == true, session: sessionRuns)) { pair in
            KeyAction(pair) { [weak self] in self?.run(pair.key) }
        } ?? []
    }

    private func run(_ key: String) {
        switch InputMap.actionOf(key, [.toSession, .switchView, .open, .new, .newRelease, .edit, .back, .search]) {
        case .toSession:
            // With nothing of the kind selected, a new empty session in the folder of the deck (D-565).
            if !enterSession(), let store { scene?.onDeckSession?(store, deck) }
        case .switchView: rescale(scale == .day ? .month : .day)
        case .open: openWhole()
        case .new: startAdding()
        case .newRelease: if let store { newRelease(store, deck) }
        case .edit: if let store, let deck = store.office.findDeck(deck) { scene?.editDeck(store, deck) }
        case .back: if DeckSelection.escape(selected: pick != nil, onDeck: true) == .clear { select(nil) } else { scene?.goBack() }
        default: search()
        }
    }
}

struct DeckScreenView: View {
    private static let least = PlanLook.columnMin

    @ObservedObject var screen: DeckScreen
    @ObservedObject var scene: OfficeScene

    var body: some View {
        ScreenSplit(screen: screen, pane: .deck, memory: scene.panes, says: false) {
            VStack(spacing: 0) {
                head
                if let board = screen.board {
                    if screen.scale == .month { months.id("months") } else { days(board).id("days") }
                }
            }
            .frame(maxHeight: .infinity, alignment: .top)
        } panel: {
            EmptyView()
        }
    }

    /// «[icon] Aiko  продукт · 85 карточек · Harness for two 14 из 28» and «[день] месяц» at the right
    /// (D-595). The release of this month selects it, as a click on its row does. A long name is cut
    /// first; the words, the release and the scale keep their letters (StageTop).
    private var head: some View {
        StageTop {
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                DeckIcon(deck: scene.deck(screen.deck))
                Text(screen.board?.deck.name ?? screen.deck)
                    .font(Theme.mono(Theme.textBody, weight: .medium)).foregroundStyle(Theme.ink)
                    .lineLimit(1).truncationMode(.tail)
            }
            .stageTop(.cut)
            if let board = screen.board {
                SmallText((board.area ? Strings.decksArea : Strings.decksProduct) + " · " + OfficeLook.cards(board.total),
                          Theme.quietText, size: Theme.textBody, cut: true)
                    .stageTop(.grow)
                if let now = screen.now { nowRelease(now) }
            }
            BracketChoice(words: [Strings.deckScaleDay, Strings.deckScaleMonth], chosen: screen.scale == .day ? 0 : 1) { at in
                screen.rescale(at == 1 ? .month : .day)
            }
            .fixedSize()
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(PlanLook.head)
        .emptyClick { screen.select(nil) }
    }

    private func nowRelease(_ release: OfficeRelease) -> some View {
        let selected = screen.pick == .ofRelease(release.number)
        return ClickRow(click: { screen.select(.ofRelease(release.number)) }) {
            HStack(alignment: .firstTextBaseline, spacing: 0) {
                SmallText(BracketChoice.bracketed(release.name, selected), selected ? Theme.ink : Theme.muted, size: Theme.textBody, cut: true)
                SmallText(" " + ProgressWords.of(release.criteria, \.done), Theme.quietText, size: Theme.textBody).fixedSize()
            }
        }
    }

    // ---- the days ----

    private func days(_ board: DeckBoard) -> some View {
        BoardStage(
            count: board.columns.count, least: Self.least, drag: screen.drag, follow: screen.follow, cleared: { screen.select(nil) }
        ) { at in
            let column = board.columns[at]
            // Today counts its done cards of the day too: «2 из 6». Done has no bar: a bar is the work in hand.
            headed(OfficeLook.when(column.when), column.when == .today && column.count > 0
                ? PlanLook.countOf(column.done, column.count) : "\(column.total)", nil, column.when == .done ? nil : column.bar)
        } rows: { at in
            rows(board, board.columns[at], at)
        } face: { id in
            if let card = board.find(id) { row(card, lit: true, selected: true) }
        }
    }

    @ViewBuilder private func rows(_ board: DeckBoard, _ column: DeckColumn, _ at: Int) -> some View {
        let adding = column.when == .later && screen.adding
        if adding { NewCardField(screen: screen).followed(DeckScreen.newCard) }
        if column.count == 0 && column.shipped.isEmpty && !adding {
            EmptyWords(InputMap.fill(Self.empty(board, column.when)), step: PlanLook.headStep)
        }
        ForEach(column.groups, id: \.release?.number) { group in
            let key = DeckScreen.groupKey(column, group)
            groupHead(board, group)
                .modifier(ColumnPlace(column: at, line: ColumnLine(key: key, id: nil), drag: screen.drag))
                .followed(group.release.map { "release:\($0.number)" } ?? key)
            ForEach(group.cards, id: \.card.number) { card in
                let lit = DeckSelection.lit(screen.pick, card)
                let key = "card:\(card.card.number)"
                DragRow(
                    column: at, line: ColumnLine(key: key, id: card.card.number), movable: true, lines: { screen.lines },
                    open: { screen.select(.ofCard(card.card.number)) }, drag: screen.drag
                ) {
                    row(card, lit: lit, selected: screen.pick != nil && lit)
                }
                .followed(key)
            }
        }
        if !column.shipped.isEmpty {
            GroupName(name: Strings.decksShipped, meta: "\(column.shipped.count)", selected: false)
            ForEach(column.shipped, id: \.release.number) { shippedLine($0) }
        }
    }

    private func row(_ card: DeckCard, lit: Bool, selected: Bool) -> some View {
        PlanRowView(sign: card.sign, title: card.card.title, done: card.card.done, meta: card.meta, lit: lit, selected: selected)
            .padding(.vertical, 2)
    }

    /// The head of a group: the name of its release and «13/28» of its criteria. A click selects the
    /// release.
    @ViewBuilder private func groupHead(_ board: DeckBoard, _ group: DeckGroup) -> some View {
        let name = GroupName(
            name: group.release?.name ?? (board.area ? Strings.officeNoGoal : Strings.officeNoRelease), meta: group.meta,
            selected: DeckSelection.selected(screen.pick, group))
        if let release = group.release {
            ClickRow(click: { screen.select(.ofRelease(release.number)) }) { name }
        } else {
            name
        }
    }

    /// «[x] Terminal: Shells & Sessions · v0.6.0   27»: a shipped release folded, with its cards.
    private func shippedLine(_ shipped: DeckShipped) -> some View {
        let version = shipped.release.toVersion ?? ""
        let name = version.isEmpty ? shipped.release.name : shipped.release.name + " · " + version
        return HStack(alignment: .firstTextBaseline, spacing: PlanLook.signGap) {
            SignCell(sign: .done)
            SmallText(name, Theme.quietText, cut: true)
            Spacer(minLength: 0)
            SmallText("\(shipped.cards)", Theme.quietText).fixedSize()
        }
        .padding(.vertical, 2)
        .tip(name)
    }

    /// Why a column is empty and what to do (AIKO-623, D-588). A deck without a single card says it
    /// once, in Later, where a new card goes.
    private static func empty(_ board: DeckBoard, _ when: Horizon) -> String {
        switch when {
        case .today: Strings.deckEmptyToday
        case .tomorrow: Strings.officeEmptyTomorrow
        case .week: Strings.deckEmptyWeek
        case .later: board.total == 0 ? Strings.deckEmptyDeck : Strings.deckEmptyLater
        case .done: Strings.deckEmptyDone
        }
    }

    /// A head of the set and its count, and the bar of the column under them, as over a column of the Plan.
    private func headed(_ name: String, _ count: String, _ above: String?, _ bar: [BarBlock]?) -> some View {
        VStack(alignment: .leading, spacing: Theme.space10) {
            Headline(name: name, count: count, above: above)
            if let bar {
                let colour = OfficeLook.deckColour(screen.board?.deck.color)
                FlatBar(divisions: FlatDivision.from(bar, { _ in colour }))
            } else {
                // Done and Shipped have no bar, only its room: their heads stand on the line of the others.
                Color.clear.frame(height: Theme.barThick)
            }
        }
    }

    // ---- the months (D-595) ----

    private var months: some View {
        // The heads of the Plan: the first two months name themselves over the count.
        let names = OfficeLook.planHeads(.month) + [Strings.decksShipped]
        return BoardStage(
            count: screen.months.count, least: Self.least, drag: screen.drag, follow: screen.follow,
            takes: { screen.months[$0].when != .shipped }, cleared: { screen.select(nil) }
        ) { at in
            headed(names[at], "\(screen.months[at].rows.count)", OfficeLook.planMonth(at), screen.months[at].when == .shipped ? nil : screen.months[at].bar)
        } rows: { at in
            let column = screen.months[at]
            // Nothing is dragged into Shipped, so an empty one says nothing.
            if column.rows.isEmpty, column.when != .shipped { EmptyWords(Strings.deckMonthEmpty, step: PlanLook.releaseStep) }
            ForEach(column.rows, id: \.release.number) { row in
                let number = row.release.number
                let key = "release:\(number)"
                DragRow(
                    column: at, line: ColumnLine(key: key, id: row.shipped ? nil : number), movable: !row.shipped,
                    lines: { screen.lines }, open: { screen.select(.ofRelease(number)) }, drag: screen.drag
                ) {
                    release(row)
                }
                .simultaneousGesture(TapGesture(count: 2).onEnded {
                    if let store = screen.store { scene.openWhole(store, number) }
                })
                .followed(key)
            }
        } face: { id in
            if let row = screen.months.flatMap(\.rows).first(where: { $0.release.number == id }) { release(row, inAir: true) }
        }
    }

    /// One release: its name, «критерии 14 из 28 · карточки 34 из 44» and the bar of its criteria; a
    /// shipped one «[x] name» and the day it shipped. It is a row as the others are: the selected one
    /// stands on the plate of Raised, the others go under the veil of the light (D-609, D-628). In the
    /// air it is bright and on the plate, as a card is.
    private func release(_ row: DeckMonthRow, inAir: Bool = false) -> some View {
        let selected = inAir || screen.pick == .ofRelease(row.release.number)
        return PlanRowView(
            sign: row.shipped ? .done : nil, title: row.release.name, done: false,
            lit: screen.pick == nil || selected, selected: selected, under: AnyView(underRelease(row)), signs: row.shipped)
    }

    /// What a release says under its name: the line and the bar of its criteria.
    private func underRelease(_ row: DeckMonthRow) -> some View {
        let line = row.shipped
            ? Strings.format(Strings.deckReleaseShipped, row.shippedOn.map(OfficeLook.day) ?? "")
            : Strings.format(Strings.deckReleaseLine, row.ticked, row.criteria, row.cardsDone, row.cards)
        return VStack(alignment: .leading, spacing: 0) {
            SmallText(line, Theme.quietText)
            if !row.bar.isEmpty {
                let colour = OfficeLook.deckColour(screen.board?.deck.color)
                FlatBar(divisions: FlatDivision.from(row.bar, { _ in colour }), thickness: row.ticked == 0 ? Theme.ruleLine : Theme.barThin)
                    .padding(.top, Theme.space6)
            }
        }
    }
}

/// A name over its rows and a quiet count at the right; selected, the name is in brackets.
private struct GroupName: View {
    let name: String
    let meta: String?
    let selected: Bool

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 8) {
            SmallText(BracketChoice.bracketed(name, selected), selected ? Theme.ink : Theme.muted, cut: true)
            Spacer(minLength: 0)
            if let meta { SmallText(meta, Theme.quietText).fixedSize() }
        }
        .padding(.top, PlanLook.headStep)
        .padding(.bottom, 4)
        .tip(name)
    }
}

/// The field of the new card's title with its quiet hint. Enter makes the card and the field stays;
/// Esc or leaving an empty field ends it.
private struct NewCardField: View {
    let screen: DeckScreen

    @State private var title = ""
    @FocusState private var focused: Bool

    var body: some View {
        TextField("", text: $title)
            .textFieldStyle(.plain)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.ink)
            .officeEntry(Strings.officeNewCard, empty: title.isEmpty, size: Theme.textSmall)
            .focused($focused)
            .onSubmit {
                screen.add(title)
                title = ""
                DispatchQueue.main.async { focused = true }
            }
            .onExitCommand(perform: screen.stopAdding)
            .onChange(of: focused) { _, now in
                DispatchQueue.main.async { if !now, !focused, title.isEmpty { screen.stopAdding() } }
            }
            .onAppear { DispatchQueue.main.async { focused = true } }
            .padding(.horizontal, 8)
            .padding(.vertical, 6)
            .hairlineFrame()
            .padding(.top, 8)
            .padding(.bottom, 4)
    }
}
