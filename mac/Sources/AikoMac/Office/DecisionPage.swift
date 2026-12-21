import AikoKit
import SwiftUI

/// A decision in the panel, opened from the words of a card (D-644): the quiet line «Aiko · решение
/// D-12» with the deck of the decision, its title as a small head in its own case as a card and a
/// release have it (Cyberlution), its day and what the log says. Its words lead on as those of a card do. It is read only: the log
/// is a file of the project. The twin of OfficeDecisionPage.cs.
@MainActor
final class DecisionPage: DocumentPage {
    let id: String
    let deck: OfficeDeck?

    init(host: DocumentHost, store: OfficeStore, deck: OfficeDeck?, id: String) {
        self.id = id
        self.deck = deck
        super.init(host: host, store: store)
    }

    var sources: DeckSources { DeckProjects.get(deck) { [weak self] in self?.changed() } }

    override var place: String { (deck?.name ?? store.environment) + " · " + Strings.format(Strings.officeWindowDecision, id) }

    override var keys: [DocumentKey] { DocumentKeys.decision }

    func open(_ link: CardLink) {
        if link.kind != .decision || link.target != id { openLink(deck, link) }
    }
}

struct DecisionPageView: View {
    @ObservedObject var page: DecisionPage

    var body: some View {
        let sources = page.sources
        if let decision = sources.decision(page.id) {
            VStack(alignment: .leading, spacing: 10) {
                Head(text: decision.title, small: true, plain: true)
                if let day = decision.day { SmallText(DateWords.dayMonth(day), Theme.quietText) }
                ForEach(Array(decision.body.components(separatedBy: "\n").enumerated()), id: \.offset) { _, paragraph in
                    LinkedText(pieces: CardLinks.split(paragraph, page.store.office, card: nil, sources), open: page.open)
                }
            }
        }
    }
}
