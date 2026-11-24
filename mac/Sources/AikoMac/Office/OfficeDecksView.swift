import AikoKit
import SwiftUI

/// What the register of decks holds besides the Office: the panel of a new deck while it is open.
@MainActor
final class OfficeDecksModel: ObservableObject {
    weak var scene: OfficeScene?

    @Published private(set) var panel: OfficeDeckPanelModel?

    init(scene: OfficeScene) {
        self.scene = scene
    }

    func openPanel() {
        guard panel == nil, let store = scene?.store else { return }
        let made = OfficeDeckPanelModel(store: store)
        made.onClosed = { [weak self] in self?.closePanel() }
        panel = made
    }

    func closePanel() {
        panel = nil
    }

    func escape() -> Bool {
        guard panel != nil else { return false }
        closePanel()
        return true
    }
}

/// The register of all decks, the first screen of the Office (D-475, D-476): one row per deck with
/// its nearest release or goal, the criteria of it, the cards to do, the cards of today and the open
/// blockers. A click on a row opens the deck. The bar has focus, the roadmap, the archive and a new
/// deck (D-483). The twin of OfficeDecksView.cs.
struct OfficeDecksView: View {
    @ObservedObject var model: OfficeDecksModel
    @ObservedObject var store: OfficeStore

    var body: some View {
        VStack(spacing: 0) {
            OfficeBar {
                OfficeTitle(text: Strings.officeDecks, count: store.office.decks.count)
            } actions: {
                OfficeAction(icon: "location-crosshairs", tip: Strings.officeFocus) { go(OfficePlace(.focus)) }
                OfficeAction(icon: "flag", tip: Strings.officeRoadmap) { go(OfficePlace(.roadmap)) }
                OfficeAction(icon: "box", tip: Strings.archiveTitle) { go(OfficePlace(.archive)) }
                OfficeAction(icon: "plus", tip: Strings.officeNewDeck) { model.openPanel() }
            }
            if store.office.decks.isEmpty {
                empty
            } else {
                ScrollView {
                    LazyVStack(spacing: 0) {
                        DeckTable.head
                        ForEach(OfficeDecks.register(store.office, OfficeStore.today), id: \.deck.code) { row in
                            DeckRowView(row: row) { go(OfficePlace(.deck, deck: row.deck.code)) }
                        }
                    }
                }
            }
        }
        .frame(maxHeight: .infinity, alignment: .top)
        .deckPanel(model.panel) { model.closePanel() }
    }

    private var empty: some View {
        Text(Strings.officeDecksEmpty)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.quietText)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: 420, alignment: .leading)
            .padding(.horizontal, 20)
            .padding(.vertical, 18)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }

    private func go(_ place: OfficePlace) {
        model.scene?.go(place)
    }
}

/// The six columns of the table as in the mockup: 196, the rest, 60, 68, 60 and 60, with 12
/// between them and 20 on each side, and the faint line of a table under every row.
@MainActor
private enum DeckTable {
    static func row<Cells: View>(height: CGFloat, @ViewBuilder _ cells: () -> Cells) -> some View {
        VStack(spacing: 0) {
            HStack(spacing: 12) { cells() }
                .padding(.horizontal, 20)
                .frame(height: height)
            Rectangle().fill(Theme.rowLine).frame(height: 1)
        }
    }

    /// The names of the columns in small quiet words with a capital letter (D-518), the numbers
    /// on the right.
    static var head: some View {
        row(height: 33) {
            name(Strings.officeDecks).frame(width: 196, alignment: .leading)
            name(Strings.officeDecksNext).frame(maxWidth: .infinity, alignment: .leading)
            name(Strings.officeDecksCriteria).number(0)
            name(Strings.officeStatusTodo).number(1)
            name(Strings.officeFocusToday).number(2)
            name(Strings.officeDecksBlockers).number(3)
        }
    }

    private static func name(_ text: String) -> some View {
        OfficeLook.tiny(OfficeLook.head(text), Theme.quietText)
            .lineLimit(1)
            .truncationMode(.tail)
    }
}

extension View {
    /// A cell of the four number columns of the deck table: 60, 68, 60 and 60, on the right.
    fileprivate func number(_ column: Int) -> some View {
        frame(width: [60, 68, 60, 60][column], alignment: .trailing)
    }
}

/// One deck of the register: a row that lights up under the mouse and opens the deck.
private struct DeckRowView: View {
    let row: DeckRow
    let open: () -> Void

    @State private var hovering = false

    var body: some View {
        DeckTable.row(height: 41) {
            HStack(spacing: 10) {
                OfficeLook.deckIcon(row.deck, .medium)
                words(row.deck.name, Theme.ink)
                    .lineLimit(1)
                    .truncationMode(.tail)
            }
            .frame(width: 196, alignment: .leading)
            next.frame(maxWidth: .infinity, alignment: .leading)
            criteria.number(0)
            (row.todo > 0 ? words("\(row.todo)", Theme.ink) : words("0", Theme.quietText)).number(1)
            (row.today > 0 ? words("\(row.today)", Theme.ink) : words("·", Theme.quietText)).number(2)
            blockers.number(3)
        }
        .background(Theme.raised.opacity(hovering ? 1 : 0))
        .contentShape(Rectangle())
        .onHover { inside in
            withAnimation(Motion.curve(Motion.standard, Motion.hover)) { hovering = inside }
        }
        .onTapGesture(perform: open)
    }

    @ViewBuilder private var next: some View {
        if let next = row.next {
            WithChip(text: words(next.name, Theme.muted), chip: row.deck.kind == .area ? Strings.officeGoal : nil)
        } else {
            words("—", Theme.quietText)
        }
    }

    /// An empty cell is an empty text, so the cells after it keep their columns.
    @ViewBuilder private var criteria: some View {
        if row.next != nil {
            let complete = row.criteriaAll > 0 && row.criteriaDone == row.criteriaAll
            words("\(row.criteriaDone)/\(row.criteriaAll)", complete ? Theme.positive : Theme.quietText)
        } else {
            words("", Theme.quietText)
        }
    }

    @ViewBuilder private var blockers: some View {
        if row.blockers > 0 {
            HStack(spacing: 0) {
                Barrier()
                words("\(row.blockers)", Theme.caution)
            }
        } else {
            words("", Theme.quietText)
        }
    }

    private func words(_ text: String, _ tone: Color) -> Text {
        Text(text).font(Theme.mono(Theme.textBody)).foregroundColor(tone)
    }
}
