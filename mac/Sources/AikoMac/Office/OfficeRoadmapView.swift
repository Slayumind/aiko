import AikoKit
import SwiftUI

/// What the Roadmap holds besides the Office: the deck of the filter, the row in the air and the
/// columns kept still while it is there.
@MainActor
final class OfficeRoadmapModel: ObservableObject {
    static let order: [RoadmapColumn] = [.thisMonth, .nextMonth, .later]

    weak var scene: OfficeScene?
    let drag = ColumnDragModel()

    /// The deck the filter keeps, or nil for all decks.
    @Published var deck: String?

    private var frozen: [[OfficeRelease]]?

    init(scene: OfficeScene) {
        self.scene = scene
        drag.dropped = { [weak self] number, column, before in
            self?.frozen = nil
            self?.scene?.store.change { OfficeReleases.plan($0, number, Self.order[column], OfficeStore.today, .owner, before: before) }
        }
    }

    /// All releases of each column in its order, the ones of other decks too: the place in
    /// "later" counts them all.
    func columns(_ office: OfficeData) -> [[OfficeRelease]] {
        if drag.dragging, let frozen {
            return frozen
        }

        let fresh = Self.order.map { OfficeReleases.column(office, $0, OfficeStore.today) }
        frozen = fresh
        return fresh
    }

    /// The releases each column shows, of the filter's deck only.
    func shown(_ office: OfficeData) -> [[OfficeRelease]] {
        let deck = office.findDeck(deck)?.code
        return columns(office).map { column in column.filter { deck == nil || $0.deck == deck } }
    }

    func columnLines(_ office: OfficeData) -> [[ColumnLine]] {
        shown(office).map { $0.map { ColumnLine(key: "release:\($0.number)", id: $0.number) } }
    }
}

/// The roadmap: this month is a promise, next month a forecast, later an intent whose order is the
/// priority (D-474, D-482). Releases and goals of all decks of the environment, each with the icon
/// and colour of its deck; a goal of an area has the goal chip. A filter keeps one deck. A release
/// is moved by dragging; a promise from a month that is over stays in this month with the moved
/// mark in caution, and the moves of a release are in the tip of that mark. A click opens the
/// window of the release, and + opens a new one (D-515). The twin of OfficeRoadmapView.cs.
struct OfficeRoadmapView: View {
    @ObservedObject var model: OfficeRoadmapModel
    @ObservedObject var drag: ColumnDragModel
    @ObservedObject var store: OfficeStore

    var body: some View {
        let office = store.office
        let today = OfficeStore.today
        let all = model.columns(office)
        let shown = model.shown(office)
        let heads = Self.heads(today)
        VStack(spacing: 0) {
            OfficeBar {
                OfficeCrumb(scene: model.scene, icon: { Glyph("flag", .medium, Theme.ink) }, name: Strings.officeRoadmap)
            } actions: {
                DeckFilter(office: office, deck: $model.deck).padding(.trailing, 6)
                OfficeAction(icon: "plus", tip: Strings.officeNewRelease) { model.scene?.newRelease(deck: office.findDeck(model.deck)?.code) }
            }
            ShareColumns(shares: [1, 1, 1]) {
                ForEach(0..<3, id: \.self) { index in
                    DragColumn(index: index, last: index == 2, drag: drag) {
                        OfficeColumnHead(heads[index].name, count: shown[index].count) {
                            OfficeHeadLine(text: heads[index].when)
                        }
                    } rows: {
                        if shown[index].isEmpty {
                            EmptyColumnLine()
                        }
                        ForEach(shown[index], id: \.number) { release in
                            let place = OfficeRoadmapModel.order[index] == .later ? all[index].firstIndex(of: release).map { $0 + 1 } : nil
                            DragRow(column: index, line: ColumnLine(key: "release:\(release.number)", id: release.number), movable: true,
                                    lines: { model.columnLines(store.office) }, open: { model.scene?.openRelease(release.number) }, drag: drag) {
                                ReleaseFace(release: release, office: office, today: today, place: place)
                            }
                        }
                    }
                }
            }
            .coordinateSpace(name: ColumnDragModel.space)
            .onGeometryChange(for: CGPoint.self, of: { $0.frame(in: .global).origin }) { drag.origin = $0 }
            .overlay(alignment: .topLeading) {
                ColumnDragLayer(drag: drag) { number in
                    if let release = office.findRelease(number) {
                        let later = all[2].firstIndex(of: release).map { $0 + 1 }
                        ReleaseFace(release: release, office: office, today: today, place: later)
                    }
                }
            }
        }
        .frame(maxHeight: .infinity, alignment: .top)
    }

    /// The heads of the three columns, as in focus: "This month" with "promise · November" under
    /// it, "Next month" with "forecast · December", and "Later" with "intent".
    private static func heads(_ today: DateOnly) -> [(name: String, when: String)] {
        let next = today.month % 12 + 1
        return [
            (Strings.officeRoadmapThisMonth, OfficeCalendar.fill(Strings.officeRoadmapWhen, [
                Strings.officePromise, OfficeCalendar.monthName(today.month, genitive: false, russian: OfficeLook.russian),
            ])),
            (Strings.officeRoadmapNextMonth, OfficeCalendar.fill(Strings.officeRoadmapWhen, [
                Strings.officeForecast, OfficeCalendar.monthName(next, genitive: false, russian: OfficeLook.russian),
            ])),
            (Strings.officeRoadmapLater, Strings.officeIntent),
        ]
    }
}

/// A release: the icon of its deck, the name with the goal chip for an area, the place, the deck
/// and the criteria under it, and the moved mark.
struct ReleaseFace: View {
    let release: OfficeRelease
    let office: OfficeData
    let today: DateOnly
    let place: Int?

    var body: some View {
        let deck = office.findDeck(release.deck)
        HStack(alignment: .top, spacing: 8) {
            DeckMark(deck: deck)
            VStack(alignment: .leading, spacing: 0) {
                ChipTitle(title: release.name, chip: deck?.kind == .area ? Strings.officeGoal : nil)
                sub(deck)
                    .font(Theme.mono(Theme.textTiny))
                    .lineLimit(1)
                    .truncationMode(.tail)
                if let moved = OfficeLook.movedFrom(release, today) {
                    MovedMark(words: moved, tip: release.moves.isEmpty ? "" : OfficeLook.moves(release))
                }
            }
        }
        .padding(OfficeRows.padding)
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    /// The place, the deck and "criteria N of N", in quiet text; the criteria in Positive when all
    /// are ticked (OfficeReleases.criteriaClosed), as the Span of Windows.
    private func sub(_ deck: OfficeDeck?) -> Text {
        var parts: [String] = []
        if let place {
            parts.append("\(place)")
        }
        parts.append(deck?.name ?? release.deck)
        var line = Text(parts.joined(separator: " · ")).foregroundColor(Theme.quietText)
        if !release.criteria.isEmpty {
            let done = release.criteria.filter(\.done).count
            let all = release.criteria.count
            let tone = OfficeReleases.criteriaClosed(done, all) ? Theme.positive : Theme.quietText
            line = line + Text(" · ").foregroundColor(Theme.quietText)
                + Text(Strings.format(Strings.officeCriteriaCount, done, all)).foregroundColor(tone)
        }
        return line
    }
}

/// "all decks" in the shared drop-down of the archive, 150 wide; the deck picked stays on the
/// screen alone. The twin of the filter of OfficeRoadmapView.cs.
private struct DeckFilter: View {
    let office: OfficeData
    @Binding var deck: String?

    var body: some View {
        let decks = office.decks
        DropDown(items: [Strings.officeAllDecks] + decks.map(\.name),
                 index: deck.flatMap { code in decks.firstIndex { $0.code == code }.map { $0 + 1 } } ?? 0) { index in
            deck = index == 0 ? nil : decks[index - 1].code
        }
        .frame(width: 150)
        .tip(Strings.officeFilterTip)
    }
}
