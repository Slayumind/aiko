import AikoKit
import SwiftUI

/// What the deck screen holds besides the Office: the field of a new card, the note of a refused
/// change, the deck panel and a card in the air. The twin of the state of OfficeDeckView.cs.
@MainActor
final class OfficeDeckModel: ObservableObject {
    weak var scene: OfficeScene?
    let deck: String

    /// The release whose group is shown first, when the deck was opened from the terminal (D-497).
    let release: Int?

    @Published private(set) var adding = false
    @Published var addText = ""

    /// What the screen says after a refused change, until the next thing the person does.
    @Published var note: String?

    @Published private(set) var panel: OfficeDeckPanelModel?

    /// A card in the air (OfficeDeckModel+Drag.swift).
    @Published var drag: DeckDrag?

    /// Where the rows and the lists stand, for the drag. Not published: the rows report it as they
    /// are laid out, and nothing on screen follows it.
    let places = BoardPlaces()

    /// When the last drag ended: the click of the same press must not open the card.
    var droppedAt = Date.distantPast

    init(scene: OfficeScene, deck: String, release: Int?) {
        self.scene = scene
        self.deck = deck
        self.release = release
    }

    var store: OfficeStore? { scene?.store }

    /// The rows of the three columns as the Office is now; a card in the air keeps them still
    /// until it lands.
    func columns(_ office: OfficeData) -> [CardStatus: [BoardRow]] {
        if let drag {
            return drag.rows
        }

        var columns: [CardStatus: [BoardRow]] = [:]
        for status in CardStatus.allCases {
            columns[status] = OfficeBoard.rows(office, deck, status, OfficeStore.today)
        }
        return columns
    }

    func escape() -> Bool {
        if panel != nil {
            closePanel()
            return true
        }

        if adding {
            stopAdding()
            return true
        }

        return false
    }

    // ---- the card window, the "+" row and the menu ----

    /// A click on a card opens its window, unless the click ends a drag.
    func click(_ number: Int) {
        if Date().timeIntervalSince(droppedAt) > RowDragLook.land * 2 {
            scene?.openCard(number)
        }
    }

    func startAdding() {
        note = nil
        adding = true
    }

    func stopAdding() {
        adding = false
        addText = ""
    }

    /// Enter makes the card at the end of the backlog, and the field stays for the next one.
    func addCard() {
        let title = addText
        guard !title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
        note = nil
        addText = ""
        change { OfficeCards.add($0, deck, title, OfficeStore.now, .owner) }
    }

    func move(_ number: Int, to status: CardStatus) {
        change { OfficeCards.place($0, number, status, OfficeStore.now, actor: .owner) }
    }

    func focus(_ number: Int, _ list: FocusList?) {
        if let list {
            change { OfficeDay.setFocus($0, number, list, actor: .owner) }
        } else {
            change { OfficeDay.clearFocus($0, number, actor: .owner) }
        }
    }

    /// One change by the person: a refusal is said in the header until the next change.
    func change(_ change: (OfficeData) -> OfficeResult) {
        note = nil
        if let result = store?.change(change) {
            note = OfficeLook.refusal(result)
        }
    }

    // ---- the pencil: the deck panel on this deck (D-513) ----

    func openPanel() {
        guard panel == nil, let store, let found = store.office.findDeck(deck) else { return }
        let made = OfficeDeckPanelModel(store: store, editing: found)
        made.onClosed = { [weak self] in self?.closePanel() }
        panel = made
    }

    func closePanel() {
        panel = nil
    }
}
