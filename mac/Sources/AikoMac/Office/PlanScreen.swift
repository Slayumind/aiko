import AikoKit
import SwiftUI

/// The Plan (D-549): one screen with two scales. «День» shows the cards of all environments for
/// today, tomorrow and later this week; «месяц» the releases and goals for this month, the next one
/// and later (D-474, D-492). Over each column a flat bar: a division per row in the colour of its
/// deck, brighter in steps of its progress, and over today and tomorrow the free places of the norm
/// of the day of all environments (D-491, D-551). Rows are grouped by deck in one order in every
/// column. A click selects a column, a deck or a row; the rest fades and the panel at the right shows
/// the selected (PlanSelection). A row is dragged into another column to change its day or its
/// month. The twin of OfficePlanView.cs.
@MainActor
final class PlanScreen: OfficeScreen {
    @Published private(set) var scale: PlanScale
    @Published private(set) var pick: PlanPick?

    /// The row a step selected last, for the scroll.
    @Published private(set) var follow: String?

    private(set) var day: PlanBoard
    private(set) var month: PlanBoard
    let drag = ColumnDragModel()

    override init(scene: OfficeScene?) {
        scale = scene?.planScale ?? .day
        day = OfficePlan.board([], .day, OfficeStore.today)
        month = OfficePlan.board([], .month, OfficeStore.today)
        super.init(scene: scene)
        drag.dropped = { [weak self] id, column, before in self?.dropped(id, column, before) }
    }

    var board: PlanBoard { scale == .day ? day : month }

    /// The columns the screen draws: on Sunday an empty «later this week» is not one of them.
    var shown: [PlanColumn] { board.columns.filter { !OfficePlan.hides(scale, $0, OfficeStore.today) } }

    /// How many open cards of the week the last new week sent to Later, in all environments.
    var carried: Int { scene?.stores.map(\.office.carried).reduce(0, +) ?? 0 }

    /// The cards of the week of each deck, whichever scale is shown (D-595).
    override var weights: [DeckId: String]? { DeckWeights.ofPlan(day) }

    override var selected: OfficeWork? {
        guard let scene, let pick, let key = PlanSelection.work(pick) else { return nil }
        return OfficeWork(store: scene.storeOf(key.environment), kind: pick.kind == .card ? .card : .release, number: key.number)
    }

    override func refresh() {
        guard let scene else { return }
        day = OfficePlan.board(scene.planOffices, .day, OfficeStore.today)
        month = OfficePlan.board(scene.planOffices, .month, OfficeStore.today)
        changed()
    }

    override func clearSelection() { select(nil) }

    func select(_ picked: PlanPick?) {
        pick = picked.flatMap { PlanSelection.toggle(pick, $0) }
        changed()
    }

    /// The neighbour row of the columns shown, set and not toggled, so the edge keeps it.
    override func step(_ step: Int) {
        let scale = scale
        pick = BoardStep.plan(board, pick, step) { !OfficePlan.hides(scale, $0, OfficeStore.today) }
        follow = PlanSelection.work(pick).map(Self.key)
        changed()
    }

    /// The release of the card in the panel: the Plan goes to the month scale with it selected
    /// (D-586). A release not in the months is opened on its deck.
    override func selectRelease(_ store: OfficeStore, _ number: Int) -> Bool {
        let key = PlanKey(store.environment, number)
        guard month.find(key) != nil else { return false }
        setScale(.month)
        pick = .ofRelease(key)
        changed()
        return true
    }

    func rescale(_ next: PlanScale) {
        guard next != scale else { return }
        pick = PlanSelection.rescale(pick, board)
        setScale(next)
        changed()
    }

    private func setScale(_ next: PlanScale) {
        scale = next
        scene?.planScale = next
    }

    // ---- the drag ----

    static func key(_ key: PlanKey) -> String { "\(key.environment):\(key.number)" }

    static func groupKey(_ column: PlanColumn, _ group: PlanGroup) -> String { "deck:\(column.index):\(group.deck)" }

    /// The elements of every column in their order, for the drag; a row is known by its place on the
    /// board.
    var lines: [[ColumnLine]] {
        let rows = board.rows
        return shown.map { column in
            column.groups.flatMap { group in
                [ColumnLine(key: Self.groupKey(column, group), id: nil)] + group.rows.map { row in
                    ColumnLine(key: Self.key(row.key), id: rows.firstIndex { $0.key == row.key })
                }
            }
        }
    }

    /// A row was let go in a column: a card takes that day, a release that month, above the row of
    /// its own environment it was let go before.
    private func dropped(_ id: Int, _ at: Int, _ beforeId: Int?) {
        let rows = board.rows
        guard let scene, rows.indices.contains(id), shown.indices.contains(at) else { return }
        let row = rows[id]
        let column = shown[at]
        let scale = scale
        let before = OfficePlan.before(column, row.key, beforeId.map { rows[$0].key })
        scene.change(scene.storeOf(row.key.environment)) {
            OfficePlan.move($0, scale, row.key.number, column.index, OfficeStore.now, before: before)
        }
    }

    // ---- the keys ----

    /// The pairs of the card or release in the panel, or the keys of the Plan (D-579).
    override var keyActions: [KeyAction] {
        if let pageKeys { return pageKeys }
        guard let scene else { return [] }
        let goal = newReleaseDeck.flatMap { scene.deck($0) }?.kind == .area
        return scene.keys(PlanSelection.keys(scale, pick, goal: goal, session: sessionRuns)) { pair in
            KeyAction(pair) { [weak self] in self?.run(pair.key) }
        }
    }

    private func run(_ key: String) {
        switch InputMap.actionOf(key, [.toSession, .switchView, .open, .newRelease, .back, .search]) {
        case .toSession: enterSession()
        case .switchView: rescale(scale == .day ? .month : .day)
        case .open: openSelected()
        case .newRelease: newRelease()
        case .back: select(nil)
        default: search()
        }
    }

    /// The deck a new release goes to: the selected deck, or the deck of the selected release.
    private var newReleaseDeck: String? { scale == .month ? PlanSelection.deckOf(pick, month) : nil }

    /// R in the month scale, as on a deck (D-567): in the selected deck and its environment, or with
    /// the deck to choose in the first environment.
    private func newRelease() {
        guard let scene, scale == .month else { return }
        let deck = newReleaseDeck
        let store = pick?.item.map { scene.storeOf($0.environment) }
            ?? deck.flatMap { code in scene.stores.first { $0.office.findDeck(code) != nil } } ?? scene.stores[0]
        newRelease(store, deck)
    }

    /// Enter opens a deck selected in the Plan on its own screen; a card or a release is in the panel
    /// already (D-579).
    private func openSelected() {
        guard let scene, let deck = PlanSelection.opens(pick),
              let owner = scene.stores.first(where: { $0.office.findDeck(deck) != nil }) else { return }
        scene.go(OfficePlace(.deck, deck: deck, environment: owner.environment))
    }
}

struct PlanScreenView: View {
    /// D-595 says 220; 218 lets the three columns fit the window of 1000 as on the mockup.
    private static let least: CGFloat = 218

    @ObservedObject var screen: PlanScreen
    @ObservedObject var scene: OfficeScene

    var body: some View {
        let own = screen.pick.map { $0.kind == .deck || $0.kind == .column } ?? false
        ScreenSplit(screen: screen, pane: .plan, memory: scene.panes, says: own, panelId: "\(String(describing: screen.pick))") {
            VStack(spacing: 0) {
                if let notice = scene.notice {
                    Quote(words: notice, tone: Theme.muted, size: Theme.textBody)
                        .frame(maxWidth: 760, alignment: .leading)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .padding(EdgeInsets(top: 18, leading: Theme.pageGutter, bottom: 0, trailing: Theme.pageGutter))
                }
                head
                board.id(screen.scale)
            }
        } panel: {
            PlanPanel(screen: screen, scene: scene)
        }
    }

    /// «Взято на неделю · 20 карточек · обе среды» or «Релизы и цели · 22 · декабрь и дальше», and the
    /// scale at the right.
    private var head: some View {
        let count = screen.board.rows.count
        let words: (String, String) = screen.scale == .day
            ? (Strings.planTakenForWeek, OfficeLook.cards(count) + (scene.stores.count > 1 ? " · " + Strings.planBothEnvironments : ""))
            : (Strings.planReleasesAndGoals, "\(count) · " + Strings.format(Strings.planMonthAndOn, OfficeLook.month(ahead: 0)))
        return HStack(alignment: .firstTextBaseline, spacing: 14) {
            Text(words.0).font(Theme.mono(Theme.textBody, weight: .medium)).foregroundStyle(Theme.ink).lineLimit(1).fixedSize()
            SmallText(words.1, Theme.quietText, size: Theme.textBody, cut: true)
            Spacer(minLength: 0)
            BracketChoice(words: [Strings.planScaleDay, Strings.planScaleMonth], chosen: screen.scale == .day ? 0 : 1) { at in
                screen.rescale(at == 1 ? .month : .day)
            }
            .fixedSize()
        }
        .padding(PlanLook.head)
        .emptyClick { screen.select(nil) }
    }

    private var board: some View {
        let shown = screen.shown
        return BoardStage(
            count: shown.count, least: Self.least, headBottom: 20, drag: screen.drag, follow: screen.follow,
            cleared: { screen.select(nil) }
        ) { at in
            columnHead(shown[at])
        } rows: { at in
            columnRows(shown[at], at)
        } face: { id in
            let rows = screen.board.rows
            if rows.indices.contains(id) { row(rows[id], lit: true, selected: true) }
        }
    }

    private func columnHead(_ column: PlanColumn) -> some View {
        let selected = screen.pick == .ofColumn(column.index)
        let name = OfficeLook.planHeads(screen.scale)[column.index]
        let count = screen.scale == .day && column.index == 0 ? PlanLook.countOf(column.done, column.count) : "\(column.count)"
        // Over a day that holds more than its norm the norm is named, so the colour of the count has its reason.
        // A month names itself over its count, quiet, as the norm does over a day.
        let above = screen.scale == .month
            ? OfficeLook.planMonth(column.index)
            : column.over ? column.norm.map { Strings.format(Strings.planNorm, $0) } : nil
        return VStack(alignment: .leading, spacing: Theme.space10) {
            ClickRow(click: { screen.select(.ofColumn(column.index)) }) {
                Headline(
                    name: BracketChoice.bracketed(name, selected), count: count,
                    countTone: column.over ? Theme.caution : Theme.muted, above: above)
            }
            FlatBar(
                divisions: FlatDivision.from(column.bar, { OfficeLook.deckColour(scene.deck($0)?.color) }, lit: { block in
                    PlanSelection.lit(screen.pick, column, block, screen.scale)
                }),
                spot: scene.lit?.code)
        }
    }

    @ViewBuilder private func columnRows(_ column: PlanColumn, _ at: Int) -> some View {
        if column.count == 0 {
            EmptyWords(PlanLook.emptyWords(
                screen.scale, column.index, carried: screen.carried, noDecks: scene.noDecks, noCards: scene.noCards))
        }
        ForEach(column.groups, id: \.deck) { group in
            VStack(alignment: .leading, spacing: 0) {
                DeckHeadView(
                    deck: scene.deck(group.deck), name: scene.deckName(group.deck), count: group.rows.count,
                    selected: screen.pick == .ofDeck(group.deck)
                ) { screen.select(.ofDeck(group.deck)) }
                    .shaded(!PlanSelection.lit(screen.pick, group, screen.scale))
                    .modifier(ColumnPlace(column: at, line: ColumnLine(key: PlanScreen.groupKey(column, group), id: nil), drag: screen.drag))
                ForEach(group.rows, id: \.key) { item in
                    let lit = PlanSelection.lit(screen.pick, item, screen.scale)
                    let key = PlanScreen.key(item.key)
                    DragRow(
                        column: at, line: ColumnLine(key: key, id: screen.board.rows.firstIndex { $0.key == item.key }), movable: true,
                        lines: { screen.lines }, open: { screen.select(PlanSelection.ofRow(item, screen.scale)) }, drag: screen.drag
                    ) {
                        row(item, lit: lit, selected: screen.pick != nil && lit)
                    }
                    .id(key)
                }
            }
            .veiled(scene.lit != nil && scene.lit?.code != group.deck)
        }
    }

    private func row(_ row: PlanRow, lit: Bool, selected: Bool) -> some View {
        PlanRowView(
            sign: row.sign, title: row.title, done: row.done, meta: PlanLook.meta(row, screen.scale), lit: lit, selected: selected)
            .padding(.vertical, 2)
    }
}

/// The panel at the right of the Plan for a deck or a column selected. A card or a release stands in
/// the panel as itself (DocumentPage, D-579). The twin of PlanPanel.cs.
private struct PlanPanel: View {
    @ObservedObject var screen: PlanScreen
    @ObservedObject var scene: OfficeScene

    var body: some View {
        switch screen.pick?.kind {
        case .deck: deck(screen.pick?.deck ?? "")
        case .column: column(screen.pick?.column ?? 0)
        default: EmptyView()
        }
    }

    /// A deck: its rows by the columns of the scale.
    @ViewBuilder private func deck(_ code: String) -> some View {
        PanelLabel(Strings.format(screen.scale == .day ? Strings.planDeckWeek : Strings.planDeckMonths, scene.deckName(code)), first: true)
        ForEach(screen.board.columns, id: \.index) { column in
            let rows = column.rows.filter { $0.deck == code }
            if !rows.isEmpty {
                PanelLabel(OfficeLook.planColumns(screen.scale)[column.index] + " · \(rows.count)")
                ForEach(rows, id: \.key) { line($0) }
            }
        }
    }

    /// A column: its rows by deck.
    @ViewBuilder private func column(_ index: Int) -> some View {
        let column = screen.board.columns[index]
        PanelLabel(OfficeLook.planColumns(screen.scale)[index] + " · \(column.count)", first: true)
        if column.count == 0 {
            SmallText(PlanLook.emptyWords(screen.scale, index, carried: screen.carried), Theme.muted).padding(.top, 4)
        }
        ForEach(column.groups, id: \.deck) { group in
            DeckHeadView(deck: scene.deck(group.deck), name: scene.deckName(group.deck), count: group.rows.count, selected: false) {
                screen.select(.ofDeck(group.deck))
            }
            ForEach(group.rows, id: \.key) { line($0) }
        }
    }

    private func line(_ row: PlanRow) -> some View {
        PanelLine(sign: screen.scale == .day ? row.sign : nil, mark: PlanLook.ratio(row), title: row.title) {
            screen.select(PlanSelection.ofRow(row, screen.scale))
        }
    }
}
