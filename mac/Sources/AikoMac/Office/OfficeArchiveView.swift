import AikoKit
import SwiftUI

/// What the archive holds besides the Office: the search, the deck of the filter and the card
/// whose delete question is open.
@MainActor
final class OfficeArchiveModel: ObservableObject {
    weak var scene: OfficeScene?

    @Published var search = ""
    @Published var deck: String?

    /// The card whose delete question is open: its row stays lit and shows its actions.
    @Published var asked: OfficeCard?

    init(scene: OfficeScene) {
        self.scene = scene
    }

    var store: OfficeStore? { scene?.store }

    func restore(_ card: OfficeCard) {
        store?.changeBook { OfficeArchiving.restore($0, card.number) }
    }

    func delete(_ card: OfficeCard) {
        asked = nil
        store?.changeBook { OfficeArchiving.delete($0, card.number, .owner) }
    }

    func escape() -> Bool {
        guard asked != nil else { return false }
        asked = nil
        return true
    }
}

/// The archive of all decks of the environment (D-470, D-485, D-487): a register of card, deck,
/// release and the day it was archived. Newest first, cut into months; the column titles stay, and
/// the month of the top row stays over the table while it scrolls. The list builds only the rows on
/// screen, so a year of the archive (about a thousand cards) opens at once. The twin of
/// OfficeArchiveView.cs and ArchiveRowView.cs.
struct OfficeArchiveView: View {
    @ObservedObject var model: OfficeArchiveModel
    @ObservedObject var store: OfficeStore

    var body: some View {
        let office = store.office
        let archive = store.book.archive
        let codes = Set(archive.cards.compactMap { $0.deck?.lowercased() })
        let decks = office.decks.filter { codes.contains($0.code.lowercased()) }
        let deck = decks.first { $0.code.lowercased() == model.deck?.lowercased() }?.code
        let releases = Dictionary(office.releases.map { ($0.number, $0.name) }, uniquingKeysWith: { first, _ in first })
        let found = OfficeArchiving.search(archive, model.search, { releases[$0] }, deck: deck)
        let inDeck = deck == nil ? archive.cards.count : archive.cards.filter { $0.deck?.lowercased() == deck?.lowercased() }.count

        VStack(spacing: 0) {
            OfficeBar {
                HStack(spacing: 0) {
                    OfficeCrumb(scene: model.scene, icon: { Glyph("box", .medium, Theme.ink) }, name: Strings.archiveTitle)
                    Text(count(archive, found: found.count, inDeck: inDeck))
                        .font(Theme.mono(Theme.textBody))
                        .foregroundStyle(Theme.quietText)
                        .padding(.leading, 12)
                        .lineLimit(1)
                }
            } actions: {
                SearchField(text: $model.search)
                DropDown(items: [Strings.officeAllDecks] + decks.map(\.name),
                         index: deck.flatMap { code in decks.firstIndex { $0.code == code }.map { $0 + 1 } } ?? 0) { index in
                    model.deck = index == 0 ? nil : decks[index - 1].code
                }
                .frame(width: 150)
                .padding(.leading, 8)
                .padding(.trailing, 6)
                .tip(Strings.officeFilterTip)
            }
            if archive.cards.isEmpty {
                quiet(Strings.archiveEmpty)
            } else {
                ArchiveHeader()
                if found.isEmpty {
                    quiet(Strings.format(Strings.archiveNothing, model.search.trimmingCharacters(in: .whitespaces)))
                } else {
                    table(OfficeArchiving.months(found), office: office, releases: releases)
                }
            }
        }
        .frame(maxHeight: .infinity, alignment: .top)
        .officeQuestion(question(office), top: OfficeQuestion.mainTop) { model.asked = nil }
    }

    private func table(_ months: [ArchiveMonth], office: OfficeData, releases: [Int: String]) -> some View {
        let decks = Dictionary(office.decks.map { ($0.code.lowercased(), $0) }, uniquingKeysWith: { first, _ in first })
        return ScrollView {
            LazyVStack(spacing: 0, pinnedViews: [.sectionHeaders]) {
                ForEach(months, id: \.month) { month in
                    Section {
                        ForEach(month.cards, id: \.number) { card in
                            ArchiveRow(
                                card: card, deck: card.deck.flatMap { decks[$0.lowercased()] },
                                release: card.release.flatMap { releases[$0] }, model: model)
                        }
                    } header: {
                        ArchiveMonthRow(month: month)
                    }
                }
            }
        }
        // A new search or filter starts at the top of the table.
        .id("\(model.search)\n\(model.deck ?? "")")
    }

    /// The number after the title: all cards, or what the search found of them.
    private func count(_ archive: OfficeArchive, found: Int, inDeck: Int) -> String {
        if archive.cards.isEmpty {
            return ""
        }
        return model.search.trimmingCharacters(in: .whitespaces).isEmpty
            ? "\(inDeck)" : Strings.format(Strings.archiveFound, found, inDeck)
    }

    private func quiet(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.quietText)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: 520, alignment: .leading)
            .padding(EdgeInsets(top: 18, leading: 20, bottom: 18, trailing: 20))
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }

    /// The question before a card goes for good (D-485): a panel over the window without a scrim,
    /// with its buttons in words.
    private func question(_ office: OfficeData) -> OfficeQuestion? {
        guard let card = model.asked else { return nil }
        let deck = office.findDeck(card.deck)?.name ?? card.deck
        return OfficeQuestion(
            title: Strings.archiveDeleteTitle,
            body: deck.map { Strings.format(Strings.archiveDeleteBody, card.title, $0) }
                ?? Strings.format(Strings.archiveDeleteBodyNoDeck, card.title),
            yes: Strings.officeDelete) { model.delete(card) }
    }
}

/// The columns of the table: card, deck, release, the day, and room for the actions.
private enum ArchiveColumns {
    static let deck: CGFloat = 130
    static let release: CGFloat = 150
    static let day: CGFloat = 60
    static let actions: CGFloat = 64
    static let between: CGFloat = 12
    static let cardHeight: CGFloat = 36
    static let monthHeight: CGFloat = 30

    static func line<Card: View, Deck: View, Release: View, Day: View, Actions: View>(
        @ViewBuilder card: () -> Card, @ViewBuilder deck: () -> Deck, @ViewBuilder release: () -> Release,
        @ViewBuilder day: () -> Day, @ViewBuilder actions: () -> Actions
    ) -> some View {
        HStack(spacing: between) {
            card().frame(maxWidth: .infinity, alignment: .leading)
            deck().frame(width: Self.deck, alignment: .leading)
            release().frame(width: Self.release, alignment: .leading)
            day().frame(width: Self.day, alignment: .trailing)
            actions().frame(width: Self.actions, alignment: .trailing)
        }
        .lineLimit(1)
        .padding(.leading, 20)
        .padding(.trailing, 12)
    }
}

/// The titles of the columns over the table.
private struct ArchiveHeader: View {
    var body: some View {
        ArchiveColumns.line {
            OfficeLook.tiny(OfficeLook.head(Strings.archiveColumnCard), Theme.quietText)
        } deck: {
            OfficeLook.tiny(OfficeLook.head(Strings.archiveColumnDeck), Theme.quietText)
        } release: {
            OfficeLook.tiny(OfficeLook.head(Strings.officeChipRelease), Theme.quietText)
        } day: {
            OfficeLook.tiny(OfficeLook.head(Strings.archiveColumnWhen), Theme.quietText)
        } actions: {
            Color.clear.frame(height: 1)
        }
        .frame(height: ArchiveColumns.monthHeight)
        .overlay(alignment: .bottom) { Rule() }
    }
}

/// The name of a month and how many cards it holds: a line of the table, and the same line held
/// over the top of the table while it scrolls.
private struct ArchiveMonthRow: View {
    let month: ArchiveMonth

    var body: some View {
        HStack(spacing: 8) {
            OfficeLook.tiny(name, Theme.muted)
            Spacer(minLength: 0)
            OfficeLook.tiny("\(month.cards.count)", Theme.quietText)
        }
        .padding(EdgeInsets(top: 8, leading: 20, bottom: 4, trailing: 20))
        .frame(height: ArchiveColumns.monthHeight)
        .background(Theme.background)
        .overlay(alignment: .bottom) { Rectangle().fill(Theme.rowLine).frame(height: 1) }
    }

    private var name: String {
        guard month.month != .minValue else { return "—" }
        return OfficeCalendar.monthYear(month.month, russian: OfficeLook.russian)
    }
}

/// One card of the table. Under the mouse, and while its delete question is open, the row is lit
/// and shows its actions: restore and delete.
private struct ArchiveRow: View {
    let card: OfficeCard
    let deck: OfficeDeck?
    let release: String?
    @ObservedObject var model: OfficeArchiveModel

    @State private var hovering = false

    var body: some View {
        let lit = hovering || model.asked?.number == card.number
        ArchiveColumns.line {
            Text(card.title)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.ink)
                .truncationMode(.tail)
                .tip(card.title)
        } deck: {
            HStack(spacing: 10) {
                OfficeLook.deckIcon(deck, .medium)
                quiet(deck?.name ?? card.deck ?? "—")
            }
        } release: {
            quiet(release ?? "—")
        } day: {
            quiet(card.archivedAt.map { OfficeCalendar.shortDay($0.day, russian: OfficeLook.russian) } ?? "—")
        } actions: {
            HStack(spacing: 0) {
                ArchiveAction(icon: "rotate-left", tip: Strings.archiveRestoreTip, hoverTone: Theme.muted) { model.restore(card) }
                ArchiveAction(icon: "trash", tip: Strings.archiveDeleteTip, hoverTone: Theme.destructive) { model.asked = card }
            }
            .opacity(lit ? 1 : 0)
        }
        .frame(height: ArchiveColumns.cardHeight)
        .overlay(alignment: .bottom) { Rectangle().fill(Theme.rowLine).frame(height: 1) }
        .background(lit ? Theme.raised : Theme.background)
        .contentShape(Rectangle())
        .onHover { hovering = $0 }
    }

    private func quiet(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(Theme.quietText)
            .truncationMode(.tail)
            .tip(text)
    }
}

/// An icon button of a row, 28 by 28 with the light layer under the mouse.
private struct ArchiveAction: View {
    let icon: String
    let tip: String
    let hoverTone: Color
    let action: () -> Void

    @State private var hovering = false

    var body: some View {
        Button(action: action) {
            Glyph(icon, .medium, hovering ? hoverTone : Theme.muted)
                .frame(width: 28, height: 28)
                .hoverLayer(hovering)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { hovering = $0 }
        .tip(tip)
    }
}

/// The search of the archive: a field of 220 by 30 in a hairline frame that turns grey while it
/// has the keyboard, with the magnifier and the hint.
private struct SearchField: View {
    @Binding var text: String

    @FocusState private var focused: Bool

    var body: some View {
        HStack(spacing: 8) {
            Glyph("search", .small, Theme.quietText)
            TextField("", text: $text)
                .textFieldStyle(.plain)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.ink)
                .officeEntry(Strings.archiveSearch, empty: text.isEmpty, size: Theme.textSmall)
                .focused($focused)
        }
        .padding(.horizontal, 8)
        .frame(width: 220, height: 30)
        .background(Theme.background)
        .hairlineFrame(focused ? Theme.muted : Theme.hairline)
        .contentShape(Rectangle())
        .onTapGesture { focused = true }
    }
}
