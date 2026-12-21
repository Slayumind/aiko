import AikoKit
import AppKit
import SwiftUI

/// A card returned from the archive on this screen: where it is now, the copy the archive had, and
/// when it came back.
struct SearchReturn {
    let key: SearchKey
    let archived: OfficeCard
    let at: OfficeMoment
}

/// The search of the title bar (D-555): the magnifier turns the screen into it. The query line, the
/// filter row under a hairline, and what was found in groups: conversations, releases, cards and the
/// archive last, the match brighter in the titles. The panel at the right shows the selected or, with
/// nothing selected, how many each group found. A card of the archive is returned to its column with R
/// or deleted with Del after the red strip. Esc clears the selection, then the query, then goes back.
/// The core finds and decides the keys (SearchFinding, SearchMoves); this draws and listens. The twin
/// of OfficeSearchView.cs.
@MainActor
final class SearchScreen: OfficeScreen {
    @Published private(set) var query = ""
    @Published private(set) var only: SearchGroup?
    @Published private(set) var pick: SearchKey?
    @Published private(set) var strip: DocumentPage.Strip?
    @Published private(set) var returned: SearchReturn?
    private(set) var found: SearchFound

    private var conversations: [String: SearchConversation] = [:]

    init(scene: OfficeScene, only: SearchGroup?) {
        found = SearchFinding.find("", [], [])
        super.init(scene: scene)
        self.only = only
    }

    private var asking: Bool { strip != nil }

    /// A card or a release of the Office; a conversation and a card of the archive have no session to
    /// go into here. A card just returned says its return first.
    override var selected: OfficeWork? {
        guard let scene, let pick, !asking, returned == nil, pick.group == .cards || pick.group == .releases else { return nil }
        return OfficeWork(store: scene.storeOf(pick.environment), kind: pick.group == .cards ? .card : .release, number: pick.number)
    }

    var picked: SearchItem? { pick.flatMap { key in found.groups.flatMap(\.items).first { $0.key == key } } }

    var conversation: SearchConversation? { pick.flatMap { $0.group == .conversations ? conversations[$0.id] : nil } }

    override func refresh() {
        guard let scene else { return }
        let heard = scene.findConversations(query)
        conversations = Dictionary(heard.map { ($0.hit.id, $0) }) { first, _ in first }
        found = SearchFinding.find(query, scene.stores.map {
            SearchOffice($0.environment, $0.office, $0.book.archive, sessions: scene.signs($0))
        }, heard)
        only = SearchMoves.filter(found, only)
        pick = SearchMoves.keep(SearchMoves.shown(found, only), pick) ?? (returned?.key == pick ? pick : nil)
        if !SearchMoves.archived(pick) { strip = nil }
        changed()
    }

    override func clearSelection() { select(nil) }

    func select(_ key: SearchKey?) {
        pick = key
        strip = nil
        if returned?.key != key { returned = nil }
        changed()
    }

    func narrow(_ group: SearchGroup?) {
        only = group
        pick = SearchMoves.keep(SearchMoves.shown(found, only), pick)
        strip = nil
        changed()
    }

    private func type(_ query: String) {
        self.query = query
        returned = nil
        refresh()
    }

    override func step(_ step: Int) {
        pick = SearchMoves.step(SearchMoves.shown(found, only), pick, step)
        strip = nil
        changed()
    }

    /// Enter: a conversation goes on in its environment; a card or a release opens on its deck (D-579).
    /// A card of the archive has its panel only.
    func open() {
        guard let scene, let pick else { return }
        let store = scene.storeOf(pick.environment)
        switch pick.group {
        case .conversations: scene.onConversation?(pick.id)
        case .releases: scene.openRelease(store, pick.number)
        case .cards: scene.openCard(store, pick.number)
        case .archive: break
        }
    }

    private func archived() -> (store: OfficeStore, card: OfficeCard)? {
        guard let scene, let pick, SearchMoves.archived(pick) else { return nil }
        let store = scene.storeOf(pick.environment)
        return store.book.archive.cards.first { $0.number == pick.number }.map { (store, $0) }
    }

    /// R: the card goes back to the column it stood in before the archive (D-555), and stays selected
    /// in the cards. A card that is in the Office already (a move that stopped halfway left it in both
    /// files) only leaves the archive, so it opens on its deck: the person sees where it is.
    private func restore() {
        guard let scene, let (store, card) = archived() else { return }
        let there = store.office.findCard(card.number) != nil
        guard scene.changeBook(store, { OfficeArchiving.restore($0, card.number) }).done else { return }
        if there {
            scene.openCard(store, card.number)
            return
        }
        let key = SearchKey(.cards, store.environment, "\(card.number)")
        returned = SearchReturn(key: key, archived: card, at: OfficeStore.now)
        pick = key
        refresh()
    }

    /// Del: the red strip in the panel asks; Space held for half a second deletes for good.
    func ask() {
        guard let (store, card) = archived() else { return }
        let hold = HoldModel()
        hold.confirmed = { [weak self] in
            self?.strip = nil
            self?.pick = nil
            self?.scene?.changeBook(store) { OfficeArchiving.delete($0, card.number, .owner) }
            self?.refresh()
        }
        let words = card.comments.isEmpty ? Strings.searchDeleteBare
            : Strings.searchDelete.replacingOccurrences(of: "{1}", with: OfficeLook.comments(card.comments.count))
        strip = DocumentPage.Strip(hold: hold, words: words, name: Strings.format(Strings.searchQuoted, card.title))
        changed()
    }

    private func esc() {
        switch SearchMoves.esc(asking: asking, pick, query) {
        case .cancel:
            strip?.hold.release()
            strip = nil
            changed()
        case .clearSelection: select(nil)
        case .clearQuery: type("")
        case .back: scene?.goBack()
        }
    }

    // ---- the keys ----

    /// The search keeps its own keys line also with a card or a release in the panel: letters type the
    /// query here, so the letters of the card do not act (D-579). A question keeps its own line.
    override var keyActions: [KeyAction] {
        let pairs = SearchMoves.keys(pick, asking: asking, session: sessionRuns)
        let act: (KeyPair) -> KeyAction = { pair in
            let release: @MainActor () -> Void = { [weak self] in self?.strip?.hold.release() }
            return KeyAction(pair, { [weak self] in self?.run(pair) }, release: pair.holds ? release : nil)
        }
        return asking ? pairs.map(act) : scene?.keys(pairs, act) ?? []
    }

    private func run(_ pair: KeyPair) {
        if pair.holds {
            strip?.hold.press()
            return
        }
        switch InputMap.actionOf(pair.key, [.toSession, .pick, .open, .switchView, .restore, .delete, .back]) {
        case .toSession: enterSession()
        case .pick: step(1)
        case .open: open()
        case .switchView: narrow(SearchMoves.nextFilter(found, only))
        case .restore: restore()
        case .delete: ask()
        default: esc()
        }
    }

    /// A letter typed anywhere on the screen goes into the query, Backspace edits it. A held key of a
    /// question takes no letters.
    override func key(_ event: NSEvent) -> Bool {
        let name = KeyNames.ofPair(event)
        if asking {
            if name == InputMap.key(.hold) {
                if !event.isARepeat { strip?.hold.press() }
            } else if name == InputMap.key(.back) {
                esc()
            }
            return true
        }
        switch name {
        case InputMap.key(.pick): step(KeyNames.step(event))
        case InputMap.key(.toSession): enterSession()
        case InputMap.key(.switchView): narrow(SearchMoves.nextFilter(found, only))
        case InputMap.key(.open): open()
        case InputMap.key(.back): esc()
        case InputMap.key(.restore) where SearchMoves.archived(pick): restore()
        case InputMap.key(.delete) where SearchMoves.archived(pick): ask()
        case InputMap.key(.delete): type(String(query.dropLast()))
        case "Alt+Del", "Cmd+Del": type(withoutLastWord)
        case InputMap.key(.paste): paste()
        default: return typed(event)
        }
        return true
    }

    private func typed(_ event: NSEvent) -> Bool {
        guard event.modifierFlags.isDisjoint(with: [.command, .control]), let letters = event.characters,
              !letters.isEmpty, letters.unicodeScalars.allSatisfy({ $0.value >= 32 && !(0xF700...0xF8FF).contains($0.value) }) else { return false }
        type(query + letters)
        return true
    }

    private func paste() {
        if let text = NSPasteboard.general.string(forType: .string) { type(query + TextMatch.oneLine(text)) }
    }

    private var withoutLastWord: String {
        let text = query.trimmingCharacters(in: .whitespaces)
        return text.lastIndex(of: " ").map { String(text[...$0]) } ?? ""
    }

    override func keyUp(_ event: NSEvent) -> Bool {
        guard asking, KeyNames.of(event) == InputMap.key(.hold) else { return false }
        strip?.hold.release()
        return true
    }
}

struct SearchScreenView: View {
    /// The columns of a row, as on the mockup of Cyberlution: the signs, the title, the deck at most 132
    /// wide with its name cut and its icon kept, and when: at least 7ch, wider for «на неделе».
    private static let signColumn: CGFloat = 30
    private static let placeColumn: CGFloat = 132
    private static let dateColumn: CGFloat = 50
    private static let gap: CGFloat = 10

    @ObservedObject var screen: SearchScreen
    @ObservedObject var scene: OfficeScene

    var body: some View {
        ScreenSplit(screen: screen, pane: .search, memory: scene.panes, says: true, panelId: "\(String(describing: screen.pick))") {
            VStack(alignment: .leading, spacing: 0) {
                queryLine.padding(PlanLook.head)
                if !screen.found.groups.isEmpty {
                    filters.padding(.horizontal, Theme.pageGutter).padding(.bottom, 16)
                    Rule()
                }
                rows
            }
            .emptyClick { screen.select(nil) }
        } panel: {
            SearchPanel(screen: screen, scene: scene)
        }
    }

    /// «› 3D▌  найдено 4 · обе среды»; with an empty query «в архиве 1 · обе среды»; when nothing is
    /// found, only the query.
    private var queryLine: some View {
        let found = screen.found
        let words = Strings.format(found.empty ? Strings.searchRecent : Strings.searchFound, found.count)
        return HStack(spacing: 0) {
            SmallText("›", Theme.muted, size: Theme.textBody).fixedSize().padding(.trailing, 6)
            SmallText(screen.query, Theme.ink, size: Theme.textBody, weight: .medium, cut: true)
            Rectangle().fill(Theme.ink).frame(width: 7, height: 14).padding(.leading, 1)
            if found.count > 0 {
                SmallText(scene.stores.count > 1 ? words + " · " + Strings.planBothEnvironments : words, Theme.quietText,
                          size: Theme.textBody, cut: true)
                    .padding(.leading, 14)
            }
            Spacer(minLength: 0)
        }
    }

    /// «[все] 4  разговоры 1  релизы 1 …».
    private var filters: some View {
        Flow(gap: 18) {
            filter(Strings.searchFilterAll, screen.found.count, nil)
            ForEach(SearchMoves.groups(screen.found), id: \.self) { group in
                filter(SearchWords.group(group).lowercased(), screen.found.countOf(group), group)
            }
        }
    }

    private func filter(_ label: String, _ count: Int, _ group: SearchGroup?) -> some View {
        let chosen = screen.only == group
        return ClickRow(click: { screen.narrow(group) }) {
            HStack(spacing: 6) {
                SmallText(BracketChoice.bracketed(label, chosen), chosen ? Theme.ink : Theme.muted).fixedSize()
                SmallText("\(count)", Theme.muted).fixedSize()
            }
        }
    }

    /// The groups and their rows, or the one line of nothing found.
    private var rows: some View {
        ScrollViewReader { reader in
            ScrollView {
                VStack(alignment: .leading, spacing: 0) {
                    if screen.found.groups.isEmpty {
                        EmptyWords(screen.found.empty ? Strings.archiveEmpty : scene.stores.count > 1 ? Strings.searchNothing : Strings.searchNothingOne)
                    }
                    let shown = screen.found.groups.filter { screen.only == nil || $0.group == screen.only }
                    ForEach(Array(shown.enumerated()), id: \.element.group) { at, group in
                        HStack(spacing: 8) {
                            SmallText(SearchWords.group(group.group), Theme.muted).fixedSize()
                            SmallText("\(group.total)", Theme.quietText).fixedSize()
                        }
                        .padding(.top, at == 0 ? 8 : 14)
                        .padding(.bottom, 4)
                        let rows = group.rows(alone: screen.only != nil)
                        ForEach(rows, id: \.key) { row($0).id($0.key) }
                        if group.total > rows.count {
                            SmallText(Strings.format(Strings.searchMore, group.total - rows.count), Theme.quietText)
                                .padding(.leading, Self.signColumn + Self.gap)
                                .padding(.vertical, 3)
                        }
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(EdgeInsets(top: 10, leading: Theme.pageGutter, bottom: 16, trailing: Theme.pageGutter))
            }
            .onChange(of: screen.pick) { _, key in if let key { reader.scrollTo(key) } }
        }
    }

    /// A row as on the Plan (Cyberlution): the sign, the title with the match in ink, which wraps and
    /// takes all the room, a release's «13/28» quiet at its right, the deck with its icon and when, both
    /// on the first line of the title: the month of a release, the horizon of a card, the day of what is
    /// archived and of a conversation. A row not chosen while another is goes under the veil. A
    /// double click opens it.
    private func row(_ item: SearchItem) -> some View {
        let selected = item.key == screen.pick
        return ClickRow(click: { screen.select(selected ? nil : item.key) }) {
            HStack(alignment: .firstTextBaseline, spacing: Self.gap) {
                SignCell(sign: item.sign).frame(width: Self.signColumn)
                HStack(alignment: .firstTextBaseline, spacing: Self.gap) {
                    MatchedTitle(parts: item.title, tone: selected ? Theme.ink : Theme.muted, wraps: true)
                        .fixedSize(horizontal: false, vertical: true)
                    Spacer(minLength: 0)
                    if let count = item.count { SmallText(count, Theme.quietText).fixedSize() }
                }
                .frame(maxWidth: .infinity)
                HStack(alignment: .firstTextBaseline, spacing: 6) {
                    if item.group != .conversations { DeckIcon(deck: scene.deck(item.deck)) }
                    SmallText(place(item), Theme.quietText, cut: true)
                }
                // At most 132; in a narrow row the deck gives way before the title does.
                .frame(minWidth: 0, maxWidth: Self.placeColumn, alignment: .leading)
                .layoutPriority(-1)
                SmallText(when(item), Theme.quietText).fixedSize()
                    .frame(minWidth: Self.dateColumn, alignment: .trailing)
            }
            .shaded(screen.pick != nil && !selected)
        }
        .simultaneousGesture(TapGesture(count: 2).onEnded {
            screen.select(item.key)
            screen.open()
        })
        .padding(.vertical, 3)
        .tip(item.title.map(\.text).joined())
    }

    /// The place of a row: «Work · kodiaks» for a conversation; a card and a release name their deck
    /// only; when stands in the last column (Cyberlution).
    private func place(_ item: SearchItem) -> String {
        switch item.group {
        case .conversations: item.key.environment + " · " + (item.folder ?? "")
        default: scene.deckName(item.deck)
        }
    }

    /// The last column of a row, as on the mockup: «выпущен» for a shipped release, the month of the
    /// others or «позже», the horizon of a card, the day of what is archived and of a conversation.
    private func when(_ item: SearchItem) -> String {
        switch item.group {
        // A release row carries the day it shipped, and only a shipped one has it.
        case .releases: item.when != nil ? Strings.searchShipped : item.month.map { OfficeLook.month($0) } ?? Strings.searchLater
        case .cards: item.horizon.map(OfficeLook.whenWord) ?? ""
        default: item.when.map(OfficeLook.rowDate) ?? ""
        }
    }
}

/// The title cut at the matches: the match in ink and the medium weight, so it stands out of a dim
/// title too; the rest in its tone, one step brighter under the mouse.
struct MatchedTitle: View {
    let parts: [TextPart]
    let tone: Color
    var wraps = false

    @Environment(\.hoverLit) private var lit

    var body: some View {
        let rest = lit ? Lit.step(tone) ?? tone : tone
        parts.reduce(Text("")) { text, part in
            text + (part.match ? Text(part.text).fontWeight(.medium).foregroundColor(Theme.ink) : Text(part.text).foregroundColor(rest))
        }
        .font(Theme.mono(Theme.textSmall))
        .lineSpacing(WrappedText.extra(Theme.textSmall))
        .lineLimit(wraps ? nil : 1)
        .truncationMode(.tail)
        .padding(.vertical, WrappedText.extra(Theme.textSmall) / 2)
    }
}

/// «Разговоры», «Релизы», «Карточки», «Архив».
enum SearchWords {
    static func group(_ group: SearchGroup) -> String {
        switch group {
        case .conversations: Strings.searchConversations
        case .releases: Strings.searchReleases
        case .cards: Strings.searchCards
        case .archive: Strings.searchArchive
        }
    }
}
