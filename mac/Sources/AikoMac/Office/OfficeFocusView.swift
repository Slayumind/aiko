import AikoKit
import SwiftUI

/// What Focus holds besides the Office: the row in the air, the lists kept still while it is
/// there, and the load of the day with the other environment.
@MainActor
final class OfficeFocusModel: ObservableObject {
    static let lists: [FocusList] = [.today, .tomorrow, .week]

    /// The Office folders of the other environments, read only for the count of both (D-491). The
    /// check gives its own.
    static var otherOffices: (OfficeStore) -> [String] = { store in
        let settings = Store.environments()
        guard let here = settings.environments.first(where: { $0.name == store.environment }) else {
            return []
        }

        return OfficeFolders.others(settings, here).compactMap(\.officeFolder)
    }

    weak var scene: OfficeScene?
    let drag = ColumnDragModel()

    /// The lines of the three lists while a row is in the air: they hold still until it lands.
    private var frozen: [[FocusLine]]?

    /// The load of the day, read again only when this Office changes.
    private var load: (office: OfficeData, load: DayLoad)?

    init(scene: OfficeScene?) {
        self.scene = scene
        drag.dropped = { [weak self] number, column, before in
            self?.frozen = nil
            self?.scene?.store.change { OfficeDay.setFocus($0, number, Self.lists[column], before: before) }
        }
    }

    var store: OfficeStore? { scene?.store }

    /// The three lists as they are drawn: Today grouped by release, the others in their order.
    func lines(_ office: OfficeData) -> [[FocusLine]] {
        if drag.dragging, let frozen {
            return frozen
        }

        let fresh = [Self.today(office), Self.list(office, .tomorrow), Self.list(office, .week)]
        frozen = fresh
        return fresh
    }

    func columnLines(_ office: OfficeData) -> [[ColumnLine]] {
        lines(office).map { $0.map(\.line) }
    }

    func dayLoad(_ office: OfficeData) -> DayLoad {
        if let load, load.office == office {
            return load.load
        }

        let folders = store.map(Self.otherOffices) ?? []
        let others = folders.compactMap { folder -> OfficeData? in
            do {
                return try OfficeDisk.read(folder, OfficeStore.today).office
            } catch {
                Log.write("office focus: \(error)")
                return nil
            }
        }
        let fresh = OfficeDay.load(office, others)
        load = (office, fresh)
        return fresh
    }

    func setMust(_ number: Int, _ must: Bool) {
        store?.change { OfficeDay.setMust($0, number, must, .owner) }
    }

    func closeDay() {
        store?.change { OfficeResult(OfficeDay.closeDay($0)) }
    }

    /// Today: the cards grouped by release or goal; a group comes where its first card stands, so
    /// the order of the day stays.
    private static func today(_ office: OfficeData) -> [FocusLine] {
        let cards = OfficeDay.list(office, .today)
        guard !cards.isEmpty else {
            return [.empty(Strings.officeFocusEmptyToday)]
        }

        var order: [Int?] = []
        var groups: [Int?: [OfficeCard]] = [:]
        for card in cards {
            let key = card.release.flatMap { office.findRelease($0) != nil ? $0 : nil }
            if groups[key] == nil {
                order.append(key)
            }
            groups[key, default: []].append(card)
        }

        return order.flatMap { key -> [FocusLine] in
            let name = key.flatMap { office.findRelease($0)?.name } ?? Strings.officeNoRelease
            let members = groups[key] ?? []
            return [.group(key, name, members.count)] + members.map { .card($0, nil) }
        }
    }

    private static func list(_ office: OfficeData, _ list: FocusList) -> [FocusLine] {
        let cards = OfficeDay.list(office, list)
        guard !cards.isEmpty else {
            return [.empty(Strings.officeFocusEmpty)]
        }
        return cards.enumerated().map { .card($1, list == .week ? $0 + 1 : nil) }
    }
}

/// One element of a list of Focus: the name of a group with its count, a card with its place in
/// "later this week", or the text of an empty list.
enum FocusLine {
    case group(Int?, String, Int)
    case card(OfficeCard, Int?)
    case empty(String)

    var line: ColumnLine {
        switch self {
        case .group(let release, _, _): return ColumnLine(key: "group:\(release.map(String.init) ?? "none")", id: nil)
        case .card(let card, _): return ColumnLine(key: "card:\(card.number)", id: card.number)
        case .empty: return ColumnLine(key: "empty", id: nil)
        }
    }
}

/// Focus: Today is a promise, Tomorrow a forecast, later this week an intent without a day; the
/// order there is the priority (D-484, D-492). Cards of all decks of the environment, each with the
/// icon and colour of its deck. Over Today: done of taken against the norm of this environment, and
/// taken in both environments against the sum of their norms (D-491). A card is moved by
/// dragging; a click opens it; the must chip is the owner's and is set from the menu of a card. The
/// finish flag closes the day (D-489); the terminal icon starts a session that plans the day with
/// the agent (D-484). The twin of OfficeFocusView.cs.
struct OfficeFocusView: View {
    @ObservedObject var model: OfficeFocusModel
    @ObservedObject var drag: ColumnDragModel
    @ObservedObject var store: OfficeStore

    var body: some View {
        let office = store.office
        let today = OfficeStore.today
        let lines = model.lines(office)
        VStack(spacing: 0) {
            OfficeBar {
                OfficeCrumb(scene: model.scene, icon: { Glyph("location-crosshairs", .medium, Theme.ink) }, name: Strings.officeFocus)
            } actions: {
                OfficeAction(icon: "square-terminal", tip: Strings.officePlanDayTip) { model.scene?.planDay() }
                OfficeAction(icon: "finish-flag", tip: Strings.officeCloseDayTip) { model.closeDay() }
            }
            ShareColumns(shares: [1.2, 1, 1]) {
                column(0, lines, office) { todayHead(office, today) }
                column(1, lines, office) {
                    head(Strings.officeTomorrow,
                         OfficeCalendar.fill(Strings.officeFocusDay, [Strings.officeForecast, OfficeCalendar.weekdayDayMonth(today.addingDays(1), russian: OfficeLook.russian)]),
                         count: OfficeDay.list(office, .tomorrow).count)
                }
                column(2, lines, office) {
                    head(Strings.officeLaterThisWeek,
                         OfficeCalendar.fill(Strings.officeFocusUntil, [Strings.officeIntent, OfficeCalendar.weekdayDayMonth(OfficeDay.weekStart(today).addingDays(6), russian: OfficeLook.russian)]),
                         count: OfficeDay.list(office, .week).count)
                }
            }
            .coordinateSpace(name: ColumnDragModel.space)
            .onGeometryChange(for: CGPoint.self, of: { $0.frame(in: .global).origin }) { drag.origin = $0 }
            .overlay(alignment: .topLeading) {
                ColumnDragLayer(drag: drag) { number in
                    if let card = office.findCard(number) {
                        FocusCardFace(card: card, office: office, place: place(of: number, lines))
                    }
                }
            }
        }
        .frame(maxHeight: .infinity, alignment: .top)
    }

    private func column<Head: View>(_ index: Int, _ lines: [[FocusLine]], _ office: OfficeData, @ViewBuilder head: @escaping () -> Head) -> some View {
        DragColumn(index: index, last: index == 2, drag: drag, head: head) {
            ForEach(lines[index], id: \.line.key) { line in
                row(index, line, office)
            }
        }
    }

    @ViewBuilder private func row(_ column: Int, _ line: FocusLine, _ office: OfficeData) -> some View {
        switch line {
        case .group(_, let name, let count):
            HStack(spacing: 8) {
                OfficeLook.tiny(name, Theme.muted).lineLimit(1).truncationMode(.tail)
                Spacer(minLength: 0)
                OfficeLook.tiny("\(count)", Theme.quietText)
            }
            .padding(EdgeInsets(top: 10, leading: 16, bottom: 3, trailing: 16))
            .modifier(ColumnPlace(column: column, line: line.line, drag: drag))
        case .card(let card, let place):
            DragRow(column: column, line: line.line, movable: card.status != .done,
                    lines: { model.columnLines(store.office) }, open: { model.scene?.openCard(card.number) }, drag: drag) {
                FocusCardFace(card: card, office: office, place: place)
            }
            .contextMenu {
                if card.status != .done {
                    let must = card.focus?.must == true
                    Button(must ? Strings.officeMustOff : Strings.officeMustOn) { model.setMust(card.number, !must) }
                }
            }
        case .empty(let text):
            Text(text)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.quietText)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: 380, alignment: .leading)
                .padding(EdgeInsets(top: 10, leading: 16, bottom: 10, trailing: 16))
                .modifier(ColumnPlace(column: column, line: line.line, drag: drag))
        }
    }

    /// The name of a column, its kind and day under it, and on the right how many cards it holds.
    private func head<Below: View>(_ name: String, _ when: String, count: Int?, @ViewBuilder below: () -> Below = { EmptyView() }) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 8) {
                Text(name)
                    .font(Theme.mono(Theme.textBody, weight: .medium))
                    .foregroundStyle(Theme.ink)
                Spacer(minLength: 0)
                if let count, count > 0 {
                    OfficeLook.tiny("\(count)", Theme.quietText)
                }
            }
            OfficeLook.tiny(when, Theme.quietText).padding(.top, 2)
            below()
        }
        .lineLimit(1)
        .padding(EdgeInsets(top: 12, leading: 16, bottom: 6, trailing: 16))
    }

    private func todayHead(_ office: OfficeData, _ today: DateOnly) -> some View {
        let load = model.dayLoad(office)
        return head(Strings.officeToday, OfficeCalendar.fill(Strings.officeFocusDay, [Strings.officePromise, OfficeCalendar.weekdayDayMonth(today, russian: OfficeLook.russian)]), count: nil) {
            OfficeLook.tiny(Strings.format(Strings.officeFocusCount, load.done, load.taken, load.norm), load.over ? Theme.caution : Theme.quietText)
                .padding(.top, 6)
            if load.hasOthers {
                OfficeLook.tiny(Strings.format(Strings.officeFocusBoth, load.bothTaken, load.bothNorm), load.bothOver ? Theme.caution : Theme.quietText)
            }
        }
    }

    private func place(of number: Int, _ lines: [[FocusLine]]) -> Int? {
        for case .card(let card, let place) in lines.joined() where card.number == number {
            return place
        }
        return nil
    }
}

/// A card of Focus: the icon of its deck, the place in "later this week", a tick when done, the
/// title with the must chip, and the type under it.
struct FocusCardFace: View {
    let card: OfficeCard
    let office: OfficeData
    let place: Int?

    var body: some View {
        let done = card.status == .done
        HStack(alignment: .top, spacing: 8) {
            DeckMark(deck: office.findDeck(card.deck))
            VStack(alignment: .leading, spacing: 0) {
                OfficeLook.wrappedWithChip(
                    card.title, chip: card.focus?.must == true && !done ? Strings.officeMust : nil,
                    tone: done ? Theme.quietText : Theme.ink, before: marks(done))
                    .lineSpacing(3)
                    .fixedSize(horizontal: false, vertical: true)
                if card.type != .task {
                    OfficeLook.typeTag(card.type).padding(.top, 2)
                }
            }
        }
        .padding(EdgeInsets(top: 5, leading: 16, bottom: 5, trailing: 16))
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func marks(_ done: Bool) -> [(String, Color)] {
        var marks: [(String, Color)] = []
        if let place {
            marks.append(("\(place). ", Theme.quietText))
        }
        if done {
            marks.append(("✓ ", Theme.positive))
        }
        return marks
    }
}
