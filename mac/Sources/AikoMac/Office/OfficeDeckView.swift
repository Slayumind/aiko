import AikoKit
import SwiftUI

/// One deck: three columns of statuses, and in each column the cards grouped by releases and goals
/// in the order of the roadmap, then the cards without a release; Done ends with the shipped
/// releases from the newest (D-477, D-478). A card opens in its own window on a click, moves by drag
/// or by its menu, and a new one starts from the "+" row of the backlog (D-468). The twin of
/// OfficeDeckView.cs.
struct OfficeDeckView: View {
    @ObservedObject var model: OfficeDeckModel
    @ObservedObject var store: OfficeStore

    var body: some View {
        let office = store.office
        let found = office.findDeck(model.deck)
        let columns = model.columns(office)
        VStack(spacing: 0) {
            header(found)
            HStack(spacing: 0) {
                ForEach(CardStatus.allCases, id: \.self) { status in
                    DeckColumnView(status: status, rows: columns[status] ?? [], office: office, area: found?.kind == .area, model: model)
                        .overlay(alignment: .leading) {
                            if status != .backlog { Rule(down: true) }
                        }
                }
            }
            .coordinateSpace(name: BoardPlaces.space)
            .onGeometryChange(for: CGPoint.self, of: { $0.frame(in: .global).origin }) { model.places.origin = $0 }
            .overlay(alignment: .topLeading) { DeckDragLayer(model: model, office: office) }
        }
        .frame(maxHeight: .infinity, alignment: .top)
        .deckPanel(model.panel) { model.closePanel() }
    }

    /// "Decks / [icon] Aiko" on the left, the note of a refusal, the archive, the pencil of the deck
    /// and a new card on the right (the mockup of D-477).
    private func header(_ deck: OfficeDeck?) -> some View {
        OfficeBar {
            HStack(spacing: 0) {
                OfficeCrumb(scene: model.scene, icon: { OfficeLook.deckIcon(deck, .medium) }, name: deck?.name ?? model.deck)
                    .layoutPriority(1)
                if let note = model.note {
                    Text(note)
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(Theme.caution)
                        .lineLimit(1)
                        .truncationMode(.tail)
                        .padding(.leading, 16)
                        .padding(.trailing, 12)
                        .tip(note)
                }
            }
        } actions: {
            OfficeAction(icon: "box", tip: Strings.archiveTitle) { model.scene?.go(OfficePlace(.archive)) }
            if deck != nil {
                OfficeAction(icon: "pencil", tip: Strings.officeEditDeck) { model.openPanel() }
                OfficeAction(icon: "plus", tip: Strings.officeNewCard) { model.startAdding() }
            }
        }
    }
}
