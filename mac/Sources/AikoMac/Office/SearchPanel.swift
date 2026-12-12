import AikoKit
import AppKit
import SwiftUI

/// The panel at the right of the search (D-555): without a selection, how many each group found; with
/// one, the selected: a card of the archive with its checklist and last comment, or a conversation. A
/// card or a release stands in the panel as itself (DocumentPage, D-579). The red strip of a delete
/// stands at the archived card, under its pairs. The twin of SearchPanel.cs.
struct SearchPanel: View {
    @ObservedObject var screen: SearchScreen
    @ObservedObject var scene: OfficeScene

    var body: some View {
        if let returned = screen.returned {
            card(returned)
        } else if let item = screen.picked {
            switch item.group {
            case .archive: archived(item)
            case .conversations: conversation(item)
            default: EmptyView()
            }
        } else if !screen.found.groups.isEmpty {
            summary
        }
    }

    /// «Найдено 4 · обе среды» and the count of each group; without a query «Недавние и архив 12».
    @ViewBuilder private var summary: some View {
        let found = screen.found
        let words = found.empty ? OfficeLook.capital(Strings.format(Strings.searchRecent, found.count)) : Strings.format(Strings.searchFoundTitle, found.count)
        PanelLabel(scene.stores.count > 1 ? words + " · " + Strings.planBothEnvironments : words, first: true)
        ForEach(found.empty ? [SearchGroup.conversations, .archive] : SearchGroup.allCases, id: \.self) { group in
            pair(SearchWords.group(group), "\(found.countOf(group))")
        }
    }

    /// A card of the archive: «Garden Planner App · архив», when it was archived, its column, its
    /// comments, the red strip when asked, the checklist and the last comment.
    @ViewBuilder private func archived(_ item: SearchItem) -> some View {
        if let card = scene.storeOf(item.key.environment).book.archive.cards.first(where: { $0.number == item.key.number }) {
            head(card.deck, Strings.format(Strings.searchArchivedHead, scene.deckName(card.deck)))
            title(card.title)
            cardBody(card, archivedAt: card.archivedAt, strip: screen.strip)
        }
    }

    /// A card just returned: where it is now and the words of its return, then the same as in the
    /// archive.
    @ViewBuilder private func card(_ returned: SearchReturn) -> some View {
        let store = scene.storeOf(returned.key.environment)
        if let card = store.office.findCard(returned.key.number) {
            let column = OfficeLook.when(card.when)
            let time = OfficeLook.time(returned.at)
            head(card.deck, scene.deckName(card.deck) + " · " + column)
            title(card.title)
            SmallText(store.office.findDeck(card.deck ?? "").map { Strings.format(Strings.searchReturned, column, $0.name, time) }
                ?? Strings.format(Strings.searchReturnedNoDeck, column, time), Theme.quietText)
                .padding(.bottom, 6)
            cardBody(card, archivedAt: returned.archived.archivedAt, strip: nil)
        }
    }

    /// The pairs, the strip, the checklist and the last comment of a card of the archive.
    @ViewBuilder private func cardBody(_ card: OfficeCard, archivedAt: OfficeMoment?, strip: DocumentPage.Strip?) -> some View {
        if let archivedAt { pair(Strings.searchRemoved, OfficeLook.day(archivedAt)) }
        pair(Strings.officePropWhen, OfficeLook.whenWord(card.when))
        pair(Strings.searchComments, "\(card.comments.count)")
        if let strip { HoldStrip(hold: strip.hold, words: strip.words, names: [strip.name]).padding(.top, 14) }
        let items = Checklist.items(card.description)
        if !items.isEmpty {
            PanelLabel(Strings.format(Strings.searchChecklist, items.filter(\.done).count, items.count))
            ForEach(items, id: \.index) { item in
                TickedLine(done: item.done, text: item.text, tone: Theme.ink).padding(.top, 3)
            }
        }
        if let last = card.comments.max(by: { $0.at < $1.at }) {
            PanelLabel(Strings.format(Strings.searchLastComment, OfficeLook.day(last.at)))
            SmallText(last.body, Theme.quietText).padding(.top, 4)
        }
    }

    /// A conversation: «Work · kodiaks · разговор», its name, when it was used last, the state of its
    /// session, where it was started when not in Aiko, the place of the first message that matched, and
    /// what Enter does.
    @ViewBuilder private func conversation(_ item: SearchItem) -> some View {
        let hit = screen.conversation?.hit
        SmallText(Strings.format(Strings.searchConversationHead, item.key.environment, item.folder ?? ""), Theme.muted).padding(.top, 8)
        title(item.title.map(\.text).joined())
        if let when = item.when { pair(Strings.searchLast, OfficeLook.day(when)) }
        if let sign = item.sign { pair(Strings.searchState, StateSigns.word(sign)) }
        if let source = hit?.source { pair(Strings.searchStarted, Self.word(source)) }
        if let snippet = hit?.snippet, !snippet.isEmpty {
            PanelLabel(Strings.searchFirstMessage)
            MatchedTitle(parts: snippet, tone: Theme.quietText, wraps: true).padding(.top, 4)
        }
        SmallText(Strings.searchContinue, Theme.quietText).padding(.top, 8)
    }

    private static func word(_ source: ConversationSource) -> String {
        switch source {
        case .terminal: Strings.terminalSourceTerminal
        case .vsCode: "VS Code"
        case .desktop: "Claude Desktop"
        case .other: Strings.terminalSourceOther
        }
    }

    /// The head of a selected card: the icon of its deck and muted words.
    private func head(_ deck: String?, _ words: String) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 8) {
            DeckIcon(deck: scene.deck(deck))
            SmallText(words, Theme.muted)
        }
        .padding(.top, 8)
    }

    private func title(_ words: String) -> some View {
        SmallText(words, Theme.ink).padding(.top, 7).padding(.bottom, 4)
    }

    private func pair(_ word: String, _ value: String) -> some View {
        PanelPair(word: word, value: value, wordWidth: Self.wordWidth).padding(.top, 4)
    }

    /// The column of the words of the pairs, 7.5em of the panel type as on the mockup. A language with
    /// a longer word, as "Conversations", widens it, so every value keeps its gap of 14.
    private static var wordWidth: CGFloat {
        let words = SearchGroup.allCases.map(SearchWords.group)
            + [Strings.searchRemoved, Strings.officePropWhen, Strings.searchComments, Strings.searchLast, Strings.searchState]
        let letter = Theme.monoFont(Theme.textBody).maximumAdvancement.width
        return max(108, ceil(letter * CGFloat(words.map(\.count).max() ?? 0)) + 14)
    }
}
