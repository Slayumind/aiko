import AikoKit
import SwiftUI

/// The panel at the right of the dashboard (D-550, D-595): it comes with a selection only, a day or a
/// month, or a deck, its list grouped by deck; a card or a release stands in the panel as itself
/// (DocumentPage, D-579). The twin of DashPanel.cs.
struct DashPanel: View {
    @ObservedObject var screen: DashScreen
    @ObservedObject var scene: OfficeScene

    private var week: Bool { screen.scale == .week }

    var body: some View {
        switch screen.pick?.kind {
        case .column: column(screen.board.columns[screen.pick?.column ?? 0])
        case .deck: deck(screen.pick?.deck ?? "")
        default: EmptyView()
        }
    }

    /// A day or a month: «вс, 6 декабря · закрыто 16» or «декабрь · 2 выпуска», and its list by deck.
    @ViewBuilder private func column(_ column: DashColumn) -> some View {
        let title = week
            ? Strings.format(Strings.dashDayClosed, OfficeLook.weekday(column.day), OfficeLook.day(column.day), column.count)
            : OfficeLook.month(column.day) + " · "
                + OfficeLook.counted(column.count, Strings.dashShippedOne, Strings.dashShippedFew, Strings.dashShippedMany)
        PanelLabel(title, first: true)
        if column.count == 0 {
            SmallText(week ? Strings.dashEmptyDay : Strings.dashEmptyMonth, Theme.muted).padding(.top, 4)
        }
        // One deck closed the whole day: the title already says its count.
        byDeck(column.groups, picked: nil, counted: column.groups.filter { !$0.items.isEmpty }.count > 1)
    }

    /// A deck: «Aiko за 7 дней» and what it did in the window.
    @ViewBuilder private func deck(_ code: String) -> some View {
        PanelLabel(Strings.format(week ? Strings.dashDeckWeek : Strings.dashDeckQuarter, scene.deckName(code)), first: true)
        byDeck([DashGroup(code, screen.board.items.filter { $0.deck == code }.sorted { $0.at < $1.at })], picked: code, counted: true)
    }

    /// The groups of a list: the head of each deck, a click selects the deck, then its lines.
    private func byDeck(_ groups: [DashGroup], picked: String?, counted: Bool) -> some View {
        ForEach(groups.filter { !$0.items.isEmpty }, id: \.deck) { group in
            DeckHeadView(
                deck: scene.deck(group.deck), name: scene.deckName(group.deck), count: counted ? group.items.count : nil,
                selected: group.deck == picked
            ) { screen.select(.ofDeck(group.deck)) }
            ForEach(group.items, id: \.key) { line($0) }
        }
    }

    /// A line of a list: the title muted, ink under the mouse, and quiet when it was done: the time of
    /// a card, the day and the cards of a release. A click selects it.
    private func line(_ item: DashItem) -> some View {
        let when = week ? OfficeLook.time(item.at) : OfficeLook.day(item.at) + " · " + OfficeLook.cards(cards(item.key))
        return ClickRow(click: { screen.select(.ofItem(item.key)) }) {
            VStack(alignment: .leading, spacing: 0) {
                DashLine(title: week ? item.title : releaseTitle(item), when: when)
                if let changed = item.changed { SmallText(changed, Theme.quietText) }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .padding(.top, 6)
    }

    /// The name of a release with its version when it has one.
    private func releaseTitle(_ item: DashItem) -> String {
        guard let version = scene.storeOf(item.key.environment).office.findRelease(item.key.number)?.toVersion, !version.isEmpty else {
            return item.title
        }
        return item.title + " " + version
    }

    private func cards(_ release: PlanKey) -> Int {
        screen.offices.first { $0.environment == release.environment }.map { OfficeDashboard.cardsOf($0, release.number).count } ?? 0
    }
}

/// «Title 19:22»: the words wrap as one text, the title one step brighter under the mouse.
private struct DashLine: View {
    let title: String
    let when: String

    @Environment(\.hoverLit) private var lit

    var body: some View {
        WrappedText(
            Text(title).foregroundColor(lit ? Theme.ink : Theme.muted) + Text(" " + when).foregroundColor(Theme.quietText),
            size: Theme.textSmall)
    }
}

/// The cuts of the spend (mock-sp): the environments, a click picks one and turns the numbers into its
/// shares, and under each the limits of its agents (AIKO-716); then the agents, the decks, the releases,
/// the skills and the subagents.
struct SpendPanel: View {
    @ObservedObject var screen: DashScreen
    @ObservedObject var scene: OfficeScene

    /// The panel of Spend (D-595, release Cyberlution): the environments with the limits of their
    /// agents, then the agents, the decks and the releases with the icon of their deck, the skills and
    /// the subagents. Names on the left, numbers on the right. The head of the stage names the window,
    /// so the panel does not repeat it.
    var body: some View {
        let view = screen.spendView
        section(Strings.dashSpendEnvironments, first: true)
        ForEach(scene.stores, id: \.environment) { store in
            let picked = view.environment == store.environment
            CutRow(name: BracketChoice.bracketed(store.environment, picked), value: weight(store.environment, view) ?? "", tone: BracketChoice.tone(picked), slot: false)
                .contentShape(Rectangle())
                .onTapGesture { screen.pickSpend(store.environment) }
            AccountRows(accounts: scene.live.limits(store.environment).map { AccountView.of($0, Date()) })
        }
        if !view.isEmpty {
            let unit = " · " + (view.environment == nil ? Strings.spendUnitTokens : Strings.spendUnitShare)
            // One agent is the whole sum: its number would only repeat it.
            if view.providers.count > 1 {
                section(Strings.spendHeadProviders + unit)
                ForEach(view.providers, id: \.name) { agent in
                    CutRow(icon: AnyView(AgentSign(agent: agent.name, tone: Theme.muted)), name: AgentCatalog.find(agent.name)?.name ?? agent.name, value: SpendBoard.short(agent.weight, view))
                }
            }
            section(Strings.spendHeadDecks + unit)
            ForEach(Array(view.decks.enumerated()), id: \.offset) { _, deck in
                CutRow(icon: AnyView(DeckIcon(deck: scene.deck(deck.deck), rest: Theme.barTrack)), name: scene.deckName(deck.deck), value: SpendBoard.short(deck.weight, view))
            }
            // A release is one row with the icon of its own deck (hole 18 of the mockup).
            if !view.releases.isEmpty {
                section(Strings.spendHeadReleases)
                ForEach(Array(view.releases.enumerated()), id: \.offset) { _, row in
                    let named = release(row)
                    CutRow(icon: AnyView(DeckIcon(deck: scene.deck(named.1), rest: Theme.barTrack)), name: named.0, value: SpendBoard.short(row.weight, view))
                }
            }
            cut(Strings.spendHeadSkills, view.skills, view)
            cut(Strings.spendHeadAgents, view.agents, view)
        }
    }

    /// The quiet head of a cut: Space16 over it, Space6 under it; the first one has nothing over it.
    private func section(_ words: String, first: Bool = false) -> some View {
        PanelLabel(words, first: true).padding(.top, first ? 0 : Theme.space16).padding(.bottom, Theme.space6)
    }

    /// What an environment spent, in tokens whichever one is picked.
    private func weight(_ environment: String, _ view: SpendView) -> String? {
        guard let row = view.environments.first(where: { $0.name == environment }) else { return nil }
        var whole = view
        whole.environment = nil
        return SpendBoard.words(row.weight, whole)
    }

    @ViewBuilder private func cut(_ head: String, _ rows: [SpendRow], _ view: SpendView) -> some View {
        if !rows.isEmpty {
            section(head)
            ForEach(Array(rows.enumerated()), id: \.offset) { _, row in
                CutRow(name: row.name, value: SpendBoard.short(row.weight, view))
            }
        }
    }

    /// The name of a release and its own deck, from the Office of its environment; the deck that spent
    /// most on it when the Office has no such release.
    private func release(_ row: SpendRow) -> (String, String?) {
        let found = scene.stores.first { $0.environment == row.environment }.flatMap { store in Int(row.name).flatMap { store.office.findRelease($0) } }
        return (found?.name ?? row.name, found?.deck ?? row.deck)
    }
}

/// A row of a cut (the mockup .cutrow): the icon in a column of 14, the name muted and cut short with
/// its whole text in the tip, the number in ink at the right edge. A row with no icon keeps the column
/// empty, so all names start at one line; a row of an environment has no such column. The twin of
/// DashPanel.CutRow.
private struct CutRow: View {
    var icon: AnyView?
    let name: String
    let value: String
    var tone = Theme.muted
    var slot = true

    var body: some View {
        HStack(spacing: Theme.space8) {
            if slot {
                (icon ?? AnyView(Color.clear)).frame(width: GlyphSize.list.rawValue, alignment: .leading)
            }
            SmallText(name, tone, size: Theme.textBody, cut: true).tip(name)
            Spacer(minLength: 0)
            SmallText(value, Theme.ink, size: Theme.textBody).fixedSize()
        }
        .padding(.vertical, Theme.space2)
    }
}

/// The limits of the agents of one environment: «Claude  5ч  31%  2ч 10м», the week under it. The numbers
/// stand at the right, one under another. A row with only a note stands outside the columns: a wide
/// note in three of them would take the room of the name.
private struct AccountRows: View {
    let accounts: [AccountView]

    var body: some View {
        Grid(alignment: .trailing, horizontalSpacing: 8, verticalSpacing: 0) {
            ForEach(Array(accounts.enumerated()), id: \.offset) { _, account in
                if account.windows.isEmpty {
                    HStack(spacing: 8) {
                        name(account)
                        SmallText(account.note, Theme.quietText).fixedSize()
                    }
                }
                ForEach(Array(account.windows.enumerated()), id: \.offset) { at, window in
                    GridRow {
                        if at == 0 { name(account) } else { Color.clear.frame(height: 0) }
                        SmallText(window.name, Theme.quietText).fixedSize()
                        SmallText(window.percent, tone(window, account)).fixedSize()
                        SmallText(window.resets, Theme.quietText).fixedSize()
                    }
                }
                if !account.windows.isEmpty, !account.note.isEmpty {
                    SmallText(account.note, Theme.quietText).fixedSize()
                }
            }
        }
        .padding(.top, 2)
        .padding(.bottom, 4)
    }

    private func name(_ account: AccountView) -> some View {
        let words = SmallText(AgentCatalog.find(account.agent)?.name ?? account.agent, Theme.muted, cut: true)
        // In a narrow panel the sign goes and the name stays whole.
        return ViewThatFits(in: .horizontal) {
            HStack(spacing: 6) {
                AgentSign(agent: account.agent, tone: Theme.muted)
                words.fixedSize()
            }
            words
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func tone(_ window: AccountWindow, _ account: AccountView) -> Color {
        !account.note.isEmpty ? Theme.quietText : window.step == .plain ? Theme.muted : LimitTint.name(window.step)
    }
}
