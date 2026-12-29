import AikoKit
import SwiftUI

/// The page of a card (mock-cw2, D-479, D-553): the title; the properties as pairs — the deck and the
/// release open with a click, «when» is chosen in brackets, the session says where it runs; the
/// description; the checklist with its flat bar, an item ticked by a click; the comments, C writes
/// one. The actions are pairs of the keys line (DocumentKeys). Done is a moment: the divisions light
/// up one by one and the title gets «[x]». It draws itself again when the Office changes, also when
/// an agent edits the card. The twin of OfficeCardPage.cs.
@MainActor
final class CardPage: DocumentPage {
    let number: Int

    /// The field of a new comment is open.
    @Published private(set) var writing = false

    /// How many divisions of the checklist are lit while the moment of done plays.
    @Published private(set) var lit = Int.max

    private var wasDone: Bool?
    private var gone = false

    init(host: DocumentHost, store: OfficeStore, number: Int) {
        self.number = number
        super.init(host: host, store: store)
        wasDone = card?.done
    }

    var card: OfficeCard? { store.office.findCard(number) }

    var deck: OfficeDeck? { store.office.findDeck(card?.deck ?? "") }

    var release: OfficeRelease? { card?.release.flatMap { store.office.findRelease($0) } }

    var session: SessionLink? { host?.sessionOf(store, .card, number) }

    override var place: String { store.environment + " · " + Strings.officeWindowCard }

    override var work: OfficeWork? { OfficeWork(store: store, kind: .card, number: number) }

    /// The decisions and the files of the deck, none until they are read (D-644).
    var sources: DeckSources { DeckProjects.get(deck) { [weak self] in self?.changed() } }

    func open(_ link: CardLink) { openLink(deck, link) }

    override func shows(_ store: OfficeStore, _ number: Int?) -> Bool { store === self.store && number == self.number }

    override func refresh() {
        guard let card else {
            // Archived or deleted, here or by an agent: the page has nothing to show.
            if !gone {
                gone = true
                close()
            }
            return
        }
        // Done is a moment when it happens while the page is open.
        if wasDone == false, card.done {
            lightOneByOne(Checklist.items(card.description).filter(\.done).count) { [weak self] in self?.lit = $0 }
        }
        wasDone = card.done
        changed()
    }

    override var keys: [DocumentKey] {
        guard let card else { return [] }
        return DocumentKeys.card(CardWindowState(
            open: Checklist.open(card.description), done: card.done, inSession: session != nil, deleting: deleting))
    }

    override var deleteWords: (words: String, name: String)? {
        card.map { (DocumentKeys.cardDeleteWords, DocumentKeys.quoted($0.title)) }
    }

    override func run(_ action: DocumentAction) {
        let number = number
        switch action {
        case .session: host?.enterSession(store, .card, number)
        case .comment: writing = true
        case .done: change { OfficeCards.done($0, number, OfficeStore.now) }
        case .undone: change { OfficeCards.move($0, number, .today, OfficeStore.now) }
        case .archive: archive()
        default: break
        }
    }

    override func deleteForever() {
        let number = number
        if change({ OfficeCards.delete($0, number, .owner) }).done { close() }
    }

    /// The card goes to the archive and its page closes; the search brings it back (D-555).
    private func archive() {
        let number = number
        let result = store.changeBook { OfficeArchiving.archive($0, [number], OfficeStore.now, .owner) }
        said = OfficeLook.refusal(result)
        if result.done { close() }
    }

    // ---- what the page changes ----

    func move(_ when: Horizon) {
        guard when != card?.when else { return }
        let number = number
        change { OfficeCards.move($0, number, when, OfficeStore.now) }
    }

    /// The same release keeps the criterion the card serves; another one starts without it.
    func setRelease(_ release: Int?) {
        let criterion = release != nil && release == card?.release ? card?.criterion : nil
        let number = number
        change { OfficeCards.setRelease($0, number, release, .owner, criterion: criterion) }
    }

    /// A done card keeps its checklist as it was.
    func tick(_ item: Checklist.Item) {
        guard card?.done == false else { return }
        let number = number
        change { OfficeCards.setChecklistItem($0, number, item.index, !item.done) }
    }

    func send(_ comment: String) {
        stopWriting()
        let number = number
        change { OfficeCards.comment($0, number, comment, "owner", OfficeStore.now) }
    }

    func write() { writing = true }

    func stopWriting() { writing = false }
}

struct CardPageView: View {
    @ObservedObject var page: CardPage

    /// «ещё 9» was pressed: every card that names this one stands in the properties.
    @State private var allMentions = false
    private static let mentionsShown = 3

    var body: some View {
        if let card = page.card {
            let items = Checklist.items(card.description)
            let sources = page.sources
            VStack(alignment: .leading, spacing: 0) {
                title(card)
                if card.done, let at = card.doneAt { doneLine(at, card.changed).padding(.top, 10).padding(.bottom, 8) }
                properties(card).padding(.top, card.done && card.doneAt != nil ? 0 : 14)
                if let said = page.said { SmallText(said, Theme.caution).padding(.top, 8) }
                LinkedField(
                    saved: Checklist.prose(card.description), placeholder: Strings.officeCardDescription,
                    pieces: pieces(Checklist.prose(card.description), sources), open: page.open
                ) { words in
                    page.change { OfficeCards.edit($0, page.number, description: Checklist.withProse(card.description, words)) }
                }
                .padding(.top, 16)
                .padding(.bottom, 6)
                checklist(card, items, sources)
                comments(card, sources)
            }
        }
    }

    /// The words of the card with the names in them that lead somewhere.
    private func pieces(_ words: String, _ sources: DeckSources) -> [TextPiece] {
        CardLinks.split(words, page.store.office, card: page.number, sources)
    }

    private func title(_ card: OfficeCard) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 10) {
            if card.done { SignMark(sign: .done, size: Theme.textTitle, inColumn: false) }
            BareField(saved: card.title, size: Theme.textTitle, weight: .medium, asked: page.titleAsked, headed: true) { title in
                page.change { OfficeCards.edit($0, page.number, title: title) }
            }
        }
    }

    /// «Готово в 16:20 · Что изменилось: …»: when, and what the one who closed it said (AIKO-626).
    private func doneLine(_ at: OfficeMoment, _ changed: String?) -> some View {
        let when = OfficeLook.doneWords(at)
        guard let changed else { return WrappedText(Text(when).foregroundColor(Theme.muted), size: Theme.textSmall) }
        return WrappedText(
            Text(when + " · ").foregroundColor(Theme.muted) + Text(Strings.format(Strings.officeChanged, changed)).foregroundColor(Theme.ink),
            size: Theme.textSmall)
    }

    // ---- the properties ----

    /// The pairs: deck, release, when, session, then type and repeat.
    private func properties(_ card: OfficeCard) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Property(Strings.officePropDeck) {
                DeckValue(deck: page.deck, name: page.deck?.name ?? Strings.officeInbox, open: page.deck.map { deck in
                    { page.host?.go(OfficePlace(.deck, deck: deck.code, environment: page.store.environment)) }
                })
            }
            if let deck = page.deck {
                Property(deck.kind == .area ? Strings.officePropGoal : Strings.officePropRelease) { release(card, deck) }
                // The wave shows only for a card that is in one (D-592).
                if let release = page.release, let wave = release.waves.first(where: { $0.id == card.wave }) {
                    Property(Strings.officePropWave) { self.wave(card, release, wave) }
                }
            }
            Property(Strings.officePropWhen) { when(card) }
            let mentions = CardLinks.mentions(page.store.office, page.number)
            if !mentions.isEmpty { Property(Strings.officePropMentions) { self.mentions(mentions) } }
            Property(Strings.officePropSession) {
                let session = page.sessionWords(page.session)
                SmallText(session.text, session.runs ? Theme.ink : Theme.muted)
            }
            Property(Strings.officePropType) {
                choice(CardType.allCases, card.type, OfficeLook.typeWord) { type in
                    page.change { OfficeCards.edit($0, page.number, type: type) }
                }
            }
            Property(Strings.officePropRepeat) { repeats(card) }
        }
    }

    /// The release by its name and the criterion the card serves (D-564). A click on the name opens
    /// the release (D-596, AIKO-654); «сменить» after it lists the releases of the deck and «без
    /// релиза». With no release the value is «без релиза» itself, and a click lists them. In a panel too
    /// narrow for the name and «сменить» side by side each has its own line, and the name keeps all its
    /// letters; the criterion is cut in both.
    @ViewBuilder private func release(_ card: OfficeCard, _ deck: OfficeDeck) -> some View {
        if let release = page.release {
            let name = WordLink(release.name, Theme.muted) { page.host?.openRelease(page.store, release.number) }
            let criterion = release.criteria.first { $0.id == card.criterion }?.text
            let change = ListLink(text: Strings.officeChangeRelease, tone: Theme.quietText) { releases(card, deck) }.fixedSize()
            ViewThatFits(in: .horizontal) {
                HStack(alignment: .firstTextBaseline, spacing: 0) {
                    name.layoutPriority(1)
                    // Its width counts for nothing: it takes what the name and the word leave.
                    if let criterion {
                        SmallText(" · " + criterion, Theme.quietText, cut: true).tip(criterion).frame(idealWidth: 0, alignment: .leading)
                    }
                    Spacer(minLength: 16)
                    change
                }
                VStack(alignment: .leading, spacing: 0) {
                    name
                    if let criterion { SmallText(criterion, Theme.quietText, cut: true).tip(criterion) }
                    change
                }
            }
        } else {
            ListLink(text: none(deck), tone: Theme.quietText) { releases(card, deck) }
        }
    }

    private func none(_ deck: OfficeDeck) -> String { deck.kind == .area ? Strings.officeChipNoGoal : Strings.officeChipNoRelease }

    private func releases(_ card: OfficeCard, _ deck: OfficeDeck) -> [OfficeChoice] {
        OfficeReleases.roadmap(page.store.office, deck.code, OfficeStore.today).map { release in
            OfficeChoice(text: release.name, chosen: card.release == release.number) { page.setRelease(release.number) }
        } + [OfficeChoice(text: none(deck), chosen: card.release == nil) { page.setRelease(nil) }]
    }

    /// The wave by its name and «на проде» when it is live. A click on the name lists the waves of the
    /// release and «без волны».
    private func wave(_ card: OfficeCard, _ release: OfficeRelease, _ wave: ReleaseWave) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 16) {
            ListLink(text: wave.name, tone: Theme.muted) {
                release.waves.map { wave in
                    OfficeChoice(text: wave.name, chosen: card.wave == wave.id) { put(wave.id) }
                } + [OfficeChoice(text: Strings.officeNoWave, chosen: card.wave == nil) { put(nil) }]
            }
            if wave.live { SmallText(Strings.officeWaveLive, Theme.positive).fixedSize() }
        }
    }

    private func put(_ wave: Int?) { page.change { OfficeWaves.put($0, page.number, wave) } }

    /// The cards whose words name this one, the first three and «ещё 9» that shows the rest (D-644).
    private func mentions(_ cards: [OfficeCard]) -> some View {
        let shown = allMentions || cards.count <= Self.mentionsShown + 1 ? cards.count : Self.mentionsShown
        return VStack(alignment: .leading, spacing: 2) {
            ForEach(cards.prefix(shown), id: \.number) { card in
                WordLink(card.title, Theme.muted) { page.open(CardLink(.card, String(card.number), title: card.title)) }
            }
            if shown < cards.count {
                WordLink(Strings.format(Strings.officeSettingsMore, cards.count - shown), Theme.quietText) { allMentions = true }
            }
        }
    }

    /// «[сегодня] завтра на неделе позже»: the row of the card (D-588); a click on a word moves it
    /// there. A done card shows «готово» chosen, «готово сегодня» on the day it was done; a click on
    /// another word opens it again. Done itself is D, after the checklist.
    private func when(_ card: OfficeCard) -> some View {
        let row = card.done ? OfficeDay.steps + [.done] : OfficeDay.steps
        let words = row.map { when in
            when == .done && OfficeDay.doneOn(card, page.store.office.day) ? Strings.officeWhenDoneToday : OfficeLook.whenWord(when)
        }
        return BracketChoice(words: words, chosen: row.firstIndex(of: card.when)) { at in
            if let at { page.move(row[at]) }
        }
    }

    /// A choice of all values of a property in brackets: «[задача] долг идея блокер».
    private func choice<Value: Equatable>(
        _ values: [Value], _ now: Value, _ word: (Value) -> String, pick: @escaping (Value) -> Void
    ) -> some View {
        BracketChoice(words: values.map(word), chosen: values.firstIndex(of: now)) { at in
            if let at { pick(values[at]) }
        }
    }

    /// «[нет] каждый день раз в неделю», and for a card that repeats when it comes again and a skip of
    /// this time (D-507).
    private func repeats(_ card: OfficeCard) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            choice(CardRepeat.allCases, card.repeats, OfficeLook.repeats) { repeats in
                page.change { OfficeDay.setRepeat($0, page.number, repeats, OfficeStore.today) }
            }
            if card.repeats != .none {
                Flow(gap: 16) {
                    if let again = OfficeLook.repeatAgain(card) { SmallText(again, Theme.quietText) }
                    WordLink(Strings.officeRepeatSkip, Theme.quietText) {
                        page.change { OfficeDay.skip($0, page.number, OfficeStore.today) }
                    }
                }
            }
        }
    }

    // ---- the checklist and the comments ----

    /// «Чек-лист 0 из 4», the bar, and the items; a click ticks one, the cross takes it out.
    @ViewBuilder private func checklist(_ card: OfficeCard, _ items: [Checklist.Item], _ sources: DeckSources) -> some View {
        if !items.isEmpty {
            SectionHead(name: Strings.officeChecklistHead, count: ProgressWords.of(items, \.done)).padding(.top, 16)
            TickBar(ticks: items.map(\.done), deck: page.deck, lit: page.lit).padding(.vertical, 8)
        }
        VStack(alignment: .leading, spacing: 4) {
            ForEach(items, id: \.index) { item in
                TickedLine(
                    done: item.done, text: item.text, removeTip: Strings.officeChecklistDelete,
                    remove: card.done ? nil : { page.change { OfficeCards.removeChecklistItem($0, page.number, item.index) } },
                    click: { page.tick(item) },
                    linked: LinkedText(pieces: pieces(item.text, sources), otherwise: { page.tick(item) }, open: page.open))
            }
        }
        .padding(.top, 4)
        if !card.done {
            NewLineField(hint: Strings.officeChecklistNew) { line in
                page.change { OfficeCards.addChecklistItem($0, page.number, line) }
            }
        }
    }

    /// «Комментарии 2» and the comments, or the line that says C writes the first one.
    @ViewBuilder private func comments(_ card: OfficeCard, _ sources: DeckSources) -> some View {
        SectionHead(name: Strings.officeCommentsHead, count: "\(card.comments.count)").padding(.top, 16)
        VStack(alignment: .leading, spacing: 8) {
            if card.comments.isEmpty {
                WordLink(Strings.officeNoComments, Theme.muted, click: page.write)
            }
            ForEach(Array(card.comments.enumerated()), id: \.offset) { _, comment in
                VStack(alignment: .leading, spacing: 0) {
                    SmallText(OfficeLook.author(comment.author) + " · " + OfficeLook.when(comment.at, OfficeStore.now), Theme.quietText)
                    LinkedText(pieces: pieces(comment.body, sources), open: page.open)
                }
            }
        }
        .padding(.top, 4)
        if page.writing { CommentField(page: page).padding(.top, 8) }
    }
}

/// The field of a new comment in a thin frame. It shows on C. Enter sends; Option+Return starts a new
/// line; Esc empties it, then closes it.
private struct CommentField: View {
    let page: CardPage

    @State private var text = ""
    @FocusState private var focused: Bool

    var body: some View {
        TextField("", text: $text, axis: .vertical)
            .textFieldStyle(.plain)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.ink)
            .lineSpacing(WrappedText.extra(Theme.textSmall))
            .officeEntry(Strings.officeCommentField, empty: text.isEmpty, size: Theme.textSmall)
            .focused($focused)
            .onSubmit { if !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty { page.send(text) } }
            .onExitCommand { if text.isEmpty { page.stopWriting() } else { text = "" } }
            .onAppear { DispatchQueue.main.async { focused = true } }
            .padding(.horizontal, 10)
            .padding(.vertical, 6)
            .hairlineFrame()
    }
}
