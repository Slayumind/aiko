import AikoKit
import SwiftUI

/// The dashboard (D-549, D-550): what was done, laid by time in flat bars of deck colours. «неделя»
/// has a column per day from Monday to Sunday with a division per card closed that day, and over it
/// the line of the summary: the plan, the norm of today, the limits and who waits (D-615). «90 дней»
/// has a column per month with a division per release shipped that month. The biggest deck stands at
/// the bottom of every column, in one order for the whole window. The window rolls: ← a week or a
/// month back, → forward up to this one. A click selects a day, a division or a deck; the rest fades
/// and the panel at the right shows the selected (DashSelection); without a selection there is no
/// panel (D-595). «сделано · расход» in the head, V, turns it to Spend: the spend of the agents in
/// tokens, its cuts in the panel. The twin of OfficeDashboardView.cs.
@MainActor
final class DashScreen: OfficeScreen {
    @Published private(set) var scale = DashScale.week
    @Published private(set) var spend = false
    @Published private(set) var pick: DashPick?

    /// The environment whose shares Spend shows, and whether the journals are read now.
    @Published private(set) var spendEnvironment: String?
    @Published private(set) var reading = false

    private var back = 0
    private(set) var board: DashBoard
    private var counts: [SpendCount]?

    override init(scene: OfficeScene?) {
        board = OfficeDashboard.board([], .week, 0, OfficeStore.now)
        super.init(scene: scene)
    }

    var offices: [DashOffice] { scene?.stores.map { DashOffice($0.environment, $0.office, $0.book.archive) } ?? [] }

    var days: Int { scale == .week ? 7 : 30 }

    var spendView: SpendView { SpendBoard.view(counts ?? [], OfficeStore.today, days: days, environment: spendEnvironment) }

    /// Done in the window of each deck, or its share of the spend (D-595).
    override var weights: [DeckId: String]? {
        spend ? DeckWeights.ofSpend(SpendBoard.byDeck(counts ?? [], OfficeStore.today, days: days)) : DeckWeights.ofDashboard(board)
    }

    /// A card in the week, a release in the quarter.
    override var selected: OfficeWork? {
        guard let scene, let key = DashSelection.openable(pick) else { return nil }
        return OfficeWork(store: scene.storeOf(key.environment), kind: scale == .week ? .card : .release, number: key.number)
    }

    override func refresh() {
        board = OfficeDashboard.board(offices, scale, back, OfficeStore.now)
        if spend, counts == nil {
            counts = SpendScan.load(Store.environments().environments, OfficeStore.today)
        }
        changed()
    }

    override func clearSelection() { select(nil) }

    func select(_ picked: DashPick?) {
        pick = picked.flatMap { DashSelection.toggle(pick, $0) }
        changed()
    }

    /// The neighbour card or release of the window, day by day, set and not toggled.
    override func step(_ step: Int) {
        guard !spend else { return }
        pick = BoardStep.dash(board, pick, step)
        changed()
    }

    func rescale(_ next: DashScale) {
        guard next != scale else { return }
        scale = next
        back = 0
        pick = nil
        refresh()
    }

    /// ← and →: the window steps a week or a month, and the selection goes with the old window.
    private func roll(_ step: Int) {
        let next = OfficeDashboard.roll(back, step)
        guard next != back else { return }
        back = next
        pick = nil
        refresh()
    }

    /// Done work or spend: the selection of the other view does not come along.
    func turn(_ toSpend: Bool) {
        guard toSpend != spend else { return }
        if toSpend { readSpend() }
        spend = toSpend
        pick = nil
        refresh()
    }

    /// The journals of Claude Code read from where they stopped, off the main thread; the picture is
    /// drawn again with what came (D-556).
    private func readSpend() {
        guard !reading else { return }
        reading = true
        SpendScan.run(Store.environments()) { [weak self] in
            self?.reading = false
            self?.counts = nil
            if self?.spend == true { self?.refresh() }
        }
    }

    /// For a picture of the checks: made-up counters in place of the journals.
    func showSpendForCheck(_ counts: [SpendCount]) {
        self.counts = counts
        spend = true
        pick = nil
        changed()
    }

    /// A click on an environment picks it, and the numbers become its shares; a click on the picked
    /// one brings both back.
    func pickSpend(_ environment: String) {
        spendEnvironment = spendEnvironment == environment ? nil : environment
    }

    // ---- the keys ----

    override var keyActions: [KeyAction] {
        if let pageKeys { return pageKeys }
        return scene?.keys(spend ? DashSelection.spendKeys() : DashSelection.keys(board, pick, session: sessionRuns)) { pair in
            KeyAction(pair) { [weak self] in self?.run(pair.key) }
        } ?? []
    }

    private func run(_ key: String) {
        switch InputMap.actionOf(key, [.toSession, .spendView, .switchView, .earlier, .later, .open, .back, .search]) {
        case .toSession: enterSession()
        case .spendView: turn(!spend)
        case .back: if spend { turn(false) } else { select(nil) }
        case .switchView: rescale(scale == .week ? .quarter : .week)
        case .earlier: roll(1)
        case .later: roll(-1)
        case .open: open()
        default: search()
        }
    }

    /// Enter opens the selected card or release on its deck (D-579).
    private func open() {
        guard let work = selected else { return }
        if work.kind == .card { scene?.openCard(work.store, work.number) } else { scene?.openRelease(work.store, work.number) }
    }
}

struct DashScreenView: View {
    /// The tallest column, and the height of one division: the most a day or a month has decides it.
    private static let tallest: CGFloat = 300
    private static let leastDivision: CGFloat = 6
    private static let dayDivision: CGFloat = 22
    private static let monthDivision: CGFloat = 30

    @ObservedObject var screen: DashScreen
    @ObservedObject var scene: OfficeScene

    var body: some View {
        ScreenSplit(
            screen: screen, pane: .dashboard, memory: scene.panes, says: screen.spend || screen.pick != nil,
            panelId: screen.spend ? "spend" : "\(String(describing: screen.pick))"
        ) {
            VStack(alignment: .leading, spacing: 0) {
                if screen.spend { spend } else { done }
            }
            .padding(PlanLook.head)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
            .emptyClick { if !screen.spend { screen.select(nil) } }
        } panel: {
            if screen.spend {
                SpendPanel(screen: screen, scene: scene, title: spendTitle)
            } else {
                DashPanel(screen: screen, scene: scene)
            }
        }
    }

    // ---- what was done ----

    @ViewBuilder private var done: some View {
        head
        if DashSummary.shown(screen.board) { summary.padding(.top, 12) }
        if screen.board.count == 0, !OfficeDashboard.started(screen.offices) {
            // An Office with nothing done yet says what comes here, not only zeros (D-602).
            EmptyWords(screen.scale == .week ? Strings.dashEmptyWeekBoard : Strings.dashEmptyQuarterBoard).padding(.top, 12)
        }
        Spacer(minLength: 16)
        columns
    }

    /// «Неделя 7–13 декабря · сделано 46» or «Выпущено за 90 дней · 16 релизов · октябрь — декабрь»,
    /// and the two choices at the right. Beside an open panel the words go on in a second line.
    private var head: some View {
        let board = screen.board
        let words: (String, String) = screen.scale == .week
            ? (Strings.format(Strings.dashWeekOf, DateWords.days(board.first, board.last)), Strings.format(Strings.dashDoneCount, board.count))
            : (Strings.dashShippedQuarter, OfficeLook.counted(board.count, Strings.dashReleasesOne, Strings.dashReleasesFew, Strings.dashReleasesMany)
                + " · " + OfficeLook.month(board.first) + " — " + OfficeLook.month(board.last))
        return HStack(alignment: .firstTextBaseline, spacing: 0) {
            WrappedText(
                Text(words.0).font(Theme.mono(Theme.textBody, weight: .medium)).foregroundColor(Theme.ink)
                    + Text("  " + words.1).foregroundColor(Theme.quietText),
                size: Theme.textBody)
            Spacer(minLength: 8)
            viewChoice
            BracketChoice(words: [Strings.dashScaleThisWeek, Strings.dashScaleQuarter], chosen: screen.scale == .week ? 0 : 1) { at in
                screen.rescale(at == 1 ? .quarter : .week)
            }
            .fixedSize()
        }
    }

    /// «[сделано] расход» left of the scale (D-595): V turns it.
    private var viewChoice: some View {
        BracketChoice(words: [Strings.dashViewDone, Strings.dashViewSpend], chosen: screen.spend ? 1 : 0) { at in
            screen.turn(at == 1)
        }
        .fixedSize()
        .padding(.trailing, 28)
    }

    /// «в плане 41   сегодня взято 14, свободно 6   Personal 31%   ждёт ответа ? 1» (D-615). A limit
    /// takes the colour of its step, a day past the norm the colour of waiting. A click on who waits
    /// opens that session.
    private var summary: some View {
        let sessions = scene.live.sessions()
        let plan = OfficePlan.board(scene.planOffices, .day, OfficeStore.today)
        let parts = DashSummary.parts(plan, scene.stores.map { ($0.environment, scene.limit($0.environment)?.percent) }, sessions)
        return Flow(gap: 22) {
            ForEach(Array(parts.enumerated()), id: \.offset) { _, part in
                if part.kind == .waiting {
                    ClickRow(click: { if let first = sessions.firstWaiting { scene.onSession?(first) } }) {
                        HStack(spacing: 4) {
                            SmallText(part.words, Theme.muted).fixedSize()
                            CountedSign(sign: StateSigns.ofSession(.waiting), count: Int(part.value) ?? 0)
                        }
                    }
                } else {
                    let limit = part.environment.flatMap { scene.limit($0) }
                    let tone = part.over ? Theme.caution : LimitTint.name(BranchChips.tone(part.percent))
                    HStack(spacing: 0) {
                        SmallText(part.words + " ", Theme.muted).fixedSize()
                        if let limit, AgentSign.has(limit.agent) { AgentSign(agent: limit.agent, tone: tone).padding(.trailing, 4) }
                        SmallText(part.value, tone).fixedSize()
                    }
                    .tip(part.environment.map { DashWaiting.limit($0, limit, Date()).text } ?? "")
                }
            }
        }
    }

    /// The columns side by side, standing on one line at the bottom of the stage. The tallest one
    /// fills 300 at most, a division is 6 to 22 high in days and to 30 in months.
    private var columns: some View {
        let most = max(1, screen.board.columns.map(\.count).max() ?? 1)
        let fit = ((Self.tallest - Theme.barGap * CGFloat(most - 1)) / CGFloat(most)).rounded(.down)
        let division = max(Self.leastDivision, min(screen.scale == .week ? Self.dayDivision : Self.monthDivision, fit))
        return HStack(alignment: .bottom, spacing: PlanLook.columnGap) {
            ForEach(screen.board.columns, id: \.index) { column in
                let picked = screen.pick == .ofColumn(column.index)
                VStack(alignment: .leading, spacing: 0) {
                    SmallText(DashSelection.countText(screen.pick, column), picked ? Theme.ink : Theme.muted).padding(.bottom, 4)
                    bar(column, division)
                    label(column, picked)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        }
    }

    /// The divisions of a column from the bottom up: the biggest deck lowest. An empty column is a
    /// grey line.
    @ViewBuilder private func bar(_ column: DashColumn, _ division: CGFloat) -> some View {
        if column.count == 0 {
            FlatBar(divisions: [], thickness: Theme.ruleLine)
        } else {
            let items = column.items
            let divisions = column.bar.map { block in
                var made = FlatDivision(
                    colour: OfficeLook.deckColour(scene.deck(block.group)?.color), level: block.level, width: Double(block.width),
                    dim: !DashSelection.lit(screen.pick, column, block), tag: block, group: block.group)
                made.tip = OfficeDashboard.tip(block.items.map { items[$0].title }, scene.deckName(block.group))
                return made
            }
            FlatBar(divisions: divisions.reversed(), down: true, spot: scene.lit?.code) { division in
                if let block = division.tag { screen.select(DashSelection.ofBlock(column, block)) }
            }
            .frame(height: CGFloat(column.count) * division + Theme.barGap * CGFloat(divisions.count - 1))
        }
    }

    /// «вс 30» or «декабрь · идёт»: quiet, today muted, the selected in brackets and ink. A click
    /// selects the column; a day that has not come has nothing to select.
    @ViewBuilder private func label(_ column: DashColumn, _ picked: Bool) -> some View {
        let words = screen.scale == .week ? OfficeLook.weekdayDay(column.day)
            : column.now ? Strings.format(Strings.planMonthNow, OfficeLook.month(column.day)) : OfficeLook.month(column.day)
        let text = SmallText(BracketChoice.bracketed(words, picked), picked ? Theme.ink : column.now ? Theme.muted : Theme.quietText, cut: true)
            // Beside an open panel «[чт 10]» is wider than its column: it goes on into the gap.
            .padding(.trailing, screen.scale == .week ? -PlanLook.columnGap : 0)
            .padding(.top, 6)
        if column.ahead { text } else { ClickRow(click: { screen.select(.ofColumn(column.index)) }) { text } }
    }

    // ---- the spend ----

    private var spendTitle: String { screen.scale == .week ? Strings.dashSpendWeek : Strings.dashSpendMonth }

    /// The head with the same two choices, and the tokens of the agents by day (AIKO-602).
    @ViewBuilder private var spend: some View {
        let view = screen.spendView
        HStack(alignment: .firstTextBaseline, spacing: 0) {
            Text(spendTitle).font(Theme.mono(Theme.textBody, weight: .medium)).foregroundStyle(Theme.ink).lineLimit(1)
            Spacer(minLength: 8)
            viewChoice
            BracketChoice(words: [Strings.dashScaleWeek, Strings.dashSpendScaleMonth], chosen: screen.scale == .week ? 0 : 1) { at in
                screen.rescale(at == 1 ? .quarter : .week)
            }
            .fixedSize()
        }
        if view.isEmpty {
            EmptyWords(screen.reading ? Strings.spendReading : Strings.dashSpendEmpty).padding(.top, 12)
            Spacer(minLength: 0)
        } else {
            Spacer(minLength: 16)
            spendColumns(view)
        }
    }

    /// The days side by side: over each the weight of the day, the bar of its decks from the bottom up,
    /// the biggest deck lowest, and the day under it. «30 дней» names only Mondays and today; the
    /// number and the day may stand wider than a narrow column: they overhang it.
    private func spendColumns(_ view: SpendView) -> some View {
        let most = max(view.days.map(\.total).max() ?? 1, 1)
        let week = screen.days == 7
        return HStack(alignment: .bottom, spacing: week ? PlanLook.columnGap : 4) {
            ForEach(Array(view.days.enumerated()), id: \.offset) { at, day in
                let last = at == view.days.count - 1
                let named = week || last || day.day.isoWeekday == 1
                VStack(alignment: .leading, spacing: 0) {
                    overhang(day.total > 0 && (week || last) ? SpendBoard.short(day.total, view) : " ", Theme.muted).padding(.bottom, 4)
                    FlatBar(divisions: day.parts.reversed().map { division($0, view) }, down: true, spot: scene.lit?.code)
                        .frame(height: day.total <= 0 ? Theme.ruleLine : max(Theme.ruleLine, (Self.tallest * day.total / most).rounded()))
                    overhang(named ? (week ? OfficeLook.weekdayDay(day.day) : "\(day.day.day)") : " ", last ? Theme.muted : Theme.quietText)
                        .padding(.top, 6)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        }
    }

    private func overhang(_ words: String, _ tone: Color) -> some View {
        SmallText(words, tone, cut: true).fixedSize().frame(width: 0, alignment: .leading)
    }

    private func division(_ part: SpendPart, _ view: SpendView) -> FlatDivision {
        var made = FlatDivision(
            colour: part.deck.map { OfficeLook.deckColour(scene.deck($0)?.color) } ?? Theme.muted, level: StepBars.levels - 1,
            width: part.weight, group: part.deck)
        made.tip = scene.deckName(part.deck) + " · " + SpendBoard.words(part.weight, view)
        return made
    }
}
