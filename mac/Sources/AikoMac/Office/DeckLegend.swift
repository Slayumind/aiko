import AikoKit
import SwiftUI

/// The column of decks in the Office (D-595): the decks of both environments in the order of their
/// Offices, under the name of the environment and its limit from 50 % (D-608). The column is the
/// legend of the screen: on the right of a deck its weight there, «·» for none. The pointer on a deck
/// lights its rows on the screen; a click opens the deck. The «+» of an environment makes a new deck.
/// The twin of DeckLegend.cs.
struct DeckLegend: View {
    @ObservedObject var scene: OfficeScene

    var body: some View {
        let weights = scene.screen.weights
        ScrollView {
            VStack(alignment: .leading, spacing: 0) {
                ForEach(Array(scene.stores.enumerated()), id: \.offset) { at, store in
                    LegendHead(name: store.environment, limit: scene.limit(store.environment)) { scene.newDeck(store) }
                    if at == 0, scene.noDecks { firstDeck }
                    ForEach(store.office.decks, id: \.code) { deck in
                        let id = DeckId(store.environment, deck.code)
                        LegendRow(deck: deck, weight: weights.map { DeckWeights.of($0, id) }, open: id == open) { inside in
                            light(id, inside)
                        } click: {
                            scene.go(OfficePlace(.deck, deck: deck.code, environment: store.environment))
                        }
                    }
                }
            }
            .padding(.bottom, 8)
        }
    }

    /// The deck whose screen is open.
    private var open: DeckId? {
        guard scene.place.page == .deck, let deck = scene.place.deck else { return nil }
        return DeckId(scene.storeOf(scene.place.environment).environment, deck)
    }

    /// From one deck to the next the light moves straight on: the leave of one row waits for the
    /// enter of the next.
    private func light(_ deck: DeckId, _ inside: Bool) {
        if inside {
            scene.lit = deck
        } else {
            DispatchQueue.main.async { if scene.lit == deck { scene.lit = nil } }
        }
    }

    /// «Колод пока нет…» and the pair «N новая колода» (D-602).
    private var firstDeck: some View {
        VStack(alignment: .leading, spacing: 6) {
            EmptyWords(Strings.deckColumnEmpty)
            KeyPairButton(action: scene.newDeckKey)
        }
        .padding(EdgeInsets(top: 6, leading: Theme.pageGutter, bottom: 8, trailing: 16))
    }
}

/// The name of an environment, 11 quiet, with its limit near its end, and the «+» of a new deck that
/// shows under the pointer.
private struct LegendHead: View {
    let name: String
    let limit: LimitBadge?
    let add: () -> Void

    @State private var hovered = false

    var body: some View {
        HStack(spacing: 0) {
            Text(name).foregroundStyle(Theme.quietText)
            if let limit, let words = BranchChips.percent(limit.percent) {
                let tone = LimitTint.name(BranchChips.tone(limit.percent))
                if AgentSign.has(limit.agent) {
                    AgentSign(agent: limit.agent, tone: tone).padding(.leading, 6).padding(.trailing, -2)
                }
                Text(" " + words).foregroundStyle(tone)
            }
            Spacer(minLength: 4)
            // The button takes no height: the name keeps the rhythm of the column (D-595).
            OfficeAction(icon: "plus", tip: Strings.officeNewDeck, size: .row, action: add)
                .padding(.vertical, -6)
                .opacity(hovered ? 1 : 0)
        }
        .font(Theme.mono(Theme.textTiny))
        .lineLimit(1)
        .padding(EdgeInsets(top: 12, leading: Theme.pageGutter, bottom: 4, trailing: 12))
        .contentShape(Rectangle())
        .onHoverFading { hovered = $0 }
    }
}

/// A deck: its icon in its colour, its name, its weight quiet at the right. The deck whose screen is
/// open has the one ground of the column.
private struct LegendRow: View {
    let deck: OfficeDeck
    let weight: String?
    let open: Bool
    let hover: (Bool) -> Void
    let click: () -> Void

    @State private var hovered = false

    var body: some View {
        HStack(spacing: 0) {
            OfficeLook.deckIcon(deck, .list).frame(width: 16, alignment: .leading)
            Text(deck.name)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Lit(open ? Theme.ink : Theme.muted))
                .lineLimit(1)
                .truncationMode(.tail)
                .padding(.leading, 10)
            Spacer(minLength: 0)
            if let weight {
                Text(weight).font(Theme.mono(Theme.textSmall)).foregroundStyle(Theme.quietText).fixedSize().padding(.leading, 10)
            }
        }
        .padding(.leading, Theme.pageGutter)
        .padding(.trailing, 16)
        .frame(height: 26)
        .lit(hovered)
        .background(open ? Theme.raised : Color.clear)
        .contentShape(Rectangle())
        .onHoverFading {
            hovered = $0
            hover($0)
        }
        .onTapGesture(perform: click)
        .tip(deck.name)
    }
}
