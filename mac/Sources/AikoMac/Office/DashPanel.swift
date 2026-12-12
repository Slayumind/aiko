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

/// The cuts of the spend (mock-sp): the environments with their limit, a click picks one and turns the
/// numbers into its shares; then the decks, the releases, the skills and the subagents.
struct SpendPanel: View {
    @ObservedObject var screen: DashScreen
    @ObservedObject var scene: OfficeScene
    let title: String

    var body: some View {
        let view = screen.spendView
        SmallText(title, Theme.ink).padding(.top, 6).padding(.bottom, 4)
        PanelLabel(Strings.dashSpendEnvironments)
        ForEach(scene.stores, id: \.environment) { store in
            let limit = DashWaiting.limit(store.environment, scene.live.limits(store.environment), Date()).text
            PanelPair(
                word: BracketChoice.bracketed(store.environment, view.environment == store.environment),
                value: [weight(store.environment, view) ?? "", limit].filter { !$0.isEmpty }.joined(separator: " · "))
                .contentShape(Rectangle())
                .onTapGesture { screen.pickSpend(store.environment) }
                .padding(.top, 4)
        }
        if !view.isEmpty {
            PanelLabel(Strings.spendHeadDecks + " · " + (view.environment == nil ? Strings.spendUnitTokens : Strings.spendUnitShare))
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
