import AikoKit
import SwiftUI

/// What a new release holds before it is made: its deck, the words typed and the criteria so far.
/// The deck comes from the "+" that opened the window, or is chosen by its chip.
@MainActor
final class NewReleaseDraft: ObservableObject {
    let deckGiven: Bool
    @Published var deck: String?
    @Published var name = ""
    @Published var goal = ""
    @Published var criteria: [String] = []

    init(deck: String?) {
        deckGiven = deck != nil
        self.deck = deck
    }

    /// Makes the release in "later", last, and gives its number. Without a deck it says why; without
    /// a name it waits for one.
    func create(_ store: OfficeStore, _ state: OfficeDocumentState) -> Int? {
        guard let deck else {
            state.said = Strings.officeReleaseNoDeck
            return nil
        }
        guard !name.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return nil }

        let result = state.change(store) { OfficeReleases.add($0, deck, name, goal, criteria, .owner) }
        return result.done ? result.number : nil
    }
}

/// The window of a new release or goal (D-515): the page of a release with empty fields, and Cancel
/// and Create. Create makes the release and opens its own window in place of this one. The twin of
/// OfficeReleasePage.cs without a number.
struct OfficeNewReleasePage: View {
    @ObservedObject var store: OfficeStore
    @ObservedObject var state: OfficeDocumentState
    @ObservedObject var draft: NewReleaseDraft
    let create: () -> Void
    let close: () -> Void

    var body: some View {
        let office = store.office
        let chosen = office.findDeck(draft.deck)
        let area = chosen?.kind == .area
        VStack(spacing: 0) {
            DocumentBar(deck: chosen, words: barWords(chosen, area)) {
                OfficeAction(icon: "cross", tip: Strings.officeCardCloseTip, width: 40, height: DocumentBar<EmptyView>.height, action: close)
            }
            ScrollView {
                VStack(alignment: .leading, spacing: 0) {
                    DraftField(text: $draft.name, size: Theme.textTitle, weight: .medium,
                               placeholder: area ? Strings.officeGoalName : Strings.officeReleaseName, focusedAtStart: true)
                    ChipFlow {
                        PropertyChip(key: Strings.officeChipDeck, value: chosen?.name ?? Strings.officeChipChoose,
                                     quiet: chosen == nil, choices: draft.deckGiven ? nil : { deckChoices(office) })
                        // A new release goes to "later", last: the owner puts it into a month afterwards.
                        PropertyChip(key: Strings.officeChipMonth, value: Strings.officeLater)
                    }
                    .padding(.top, 14)
                    if let said = state.said {
                        SaidLine(words: said).padding(.top, 6)
                    }
                    DraftField(text: $draft.goal, tone: Theme.muted,
                               placeholder: area ? Strings.officeGoalGoalHint : Strings.officeReleaseGoalHint)
                        .padding(.top, 14)
                    criteria
                    buttons.padding(.top, 14)
                }
                .padding(EdgeInsets(top: 18, leading: Theme.pageGutter, bottom: 18, trailing: Theme.pageGutter))
            }
        }
        .background(Theme.background)
        .officeFloatLayer(state.float)
    }

    private func barWords(_ deck: OfficeDeck?, _ area: Bool) -> String {
        let kind = (area ? Strings.officeNewGoal : Strings.officeNewRelease).lowercased()
        return deck.map { "\($0.name) · \(kind)" } ?? kind
    }

    private func deckChoices(_ office: OfficeData) -> [OfficeChoice] {
        office.decks.map { candidate in
            OfficeChoice(text: candidate.name, chosen: candidate.code == draft.deck) {
                draft.deck = candidate.code
                state.said = nil
            }
        }
    }

    /// The criteria typed so far: the cross takes one out; they are ticked only once made.
    @ViewBuilder
    private var criteria: some View {
        if !draft.criteria.isEmpty {
            CriteriaHead(done: 0, all: draft.criteria.count)
            ForEach(Array(draft.criteria.enumerated()), id: \.offset) { index, text in
                TickRow(done: false, text: text, removeTip: Strings.officeCriterionDelete, tick: {}) {
                    draft.criteria.remove(at: index)
                }
            }
        }
        NewTickRow(hint: Strings.officeCriterionNew) { text in
            draft.criteria.append(text.trimmingCharacters(in: .whitespacesAndNewlines))
        }
        .padding(.top, draft.criteria.isEmpty ? 14 : 0)
    }

    private var buttons: some View {
        HStack(spacing: 8) {
            Spacer()
            WindowButton(title: Strings.cancel, press: close)
            WindowButton(title: Strings.create, look: .main, press: create)
        }
    }
}
