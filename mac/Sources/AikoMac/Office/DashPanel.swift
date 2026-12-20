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
    let title: String

    var body: some View {
        let view = screen.spendView
        SmallText(title, Theme.ink).padding(.top, 6).padding(.bottom, 4)
        PanelLabel(Strings.dashSpendEnvironments)
        ForEach(scene.stores, id: \.environment) { store in
            PanelPair(
                word: BracketChoice.bracketed(store.environment, view.environment == store.environment),
                value: weight(store.environment, view) ?? "")
                .contentShape(Rectangle())
                .onTapGesture { screen.pickSpend(store.environment) }
                .padding(.top, 4)
            AccountRows(accounts: scene.live.limits(store.environment).map { AccountView.of($0, Date()) })
        }
        if !view.isEmpty {
            let unit = " · " + (view.environment == nil ? Strings.spendUnitTokens : Strings.spendUnitShare)
            // One agent is the whole sum: its number would only repeat it.
            if view.providers.count > 1 {
                cut(Strings.spendHeadProviders + unit, view.providers.map { (AgentCatalog.find($0.name)?.name ?? $0.name, $0.weight) }, view)
            }
            PanelLabel(Strings.spendHeadDecks + unit)
            // The names are cut, not the numbers: a long deck name ends in «…». The unit stands in the
            // head of the decks; the rows carry only the number.
            rows(view.decks.map { (scene.deckName($0.deck), $0.weight) }, view)
            cut(Strings.spendHeadReleases, view.releases.map { (release($0), $0.weight) }, view)
            cut(Strings.spendHeadSkills, view.skills.map { ($0.name, $0.weight) }, view)
            cut(Strings.spendHeadAgents, view.agents.map { ($0.name, $0.weight) }, view)
        }
    }

    /// What an environment spent, in tokens whichever one is picked.
    private func weight(_ environment: String, _ view: SpendView) -> String? {
        guard let row = view.environments.first(where: { $0.name == environment }) else { return nil }
        var whole = view
        whole.environment = nil
        return SpendBoard.words(row.weight, whole)
    }

    @ViewBuilder private func cut(_ head: String, _ lines: [(String, Double)], _ view: SpendView) -> some View {
        if !lines.isEmpty {
            PanelLabel(head)
            rows(lines, view)
        }
    }

    private func rows(_ lines: [(String, Double)], _ view: SpendView) -> some View {
        ForEach(Array(lines.enumerated()), id: \.offset) { _, line in
            PanelPair(word: line.0, value: SpendBoard.short(line.1, view), wordWidth: 200).padding(.top, 4)
        }
    }

    /// «AIKO · Harness for two»: the deck and the name of the release from its Office.
    private func release(_ row: SpendRow) -> String {
        let office = scene.stores.first { $0.office.findDeck(row.deck ?? "") != nil }?.office
        return scene.deckName(row.deck) + " · " + (Int(row.name).flatMap { office?.findRelease($0)?.name } ?? row.name)
    }
}

/// The limits of the agents of one environment: «Claude  5ч  31%  2ч 10м», the week under it. The numbers
/// stand at the right, one under another.
private struct AccountRows: View {
    let accounts: [AccountView]

    var body: some View {
        Grid(alignment: .trailing, horizontalSpacing: 8, verticalSpacing: 0) {
            ForEach(Array(accounts.enumerated()), id: \.offset) { _, account in
                if account.windows.isEmpty {
                    GridRow {
                        name(account)
                        SmallText(account.note, Theme.quietText).fixedSize().gridCellColumns(3)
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
                    GridRow {
                        Color.clear.frame(height: 0)
                        SmallText(account.note, Theme.quietText).fixedSize().gridCellColumns(3)
                    }
                }
            }
        }
        .padding(.top, 2)
        .padding(.bottom, 4)
    }

    private func name(_ account: AccountView) -> some View {
        HStack(spacing: 6) {
            AgentSign(agent: account.agent, tone: Theme.muted)
            SmallText(AgentCatalog.find(account.agent)?.name ?? account.agent, Theme.muted, cut: true)
            Spacer(minLength: 0)
        }
    }

    private func tone(_ window: AccountWindow, _ account: AccountView) -> Color {
        !account.note.isEmpty ? Theme.quietText : window.step == .plain ? Theme.muted : LimitTint.name(window.step)
    }
}
