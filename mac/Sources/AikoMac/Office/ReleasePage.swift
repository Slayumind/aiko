import AikoKit
import AppKit
import SwiftUI

/// The page of a release or a goal (mock-rw2, D-515, D-553), the same page as a card's: the name; the
/// properties as pairs — the deck opens with a click, the month is chosen in brackets, the cards done,
/// the session; the goal; the criteria with their flat bar, ticked by a click; the cards of the
/// release, a click opens one. The actions are pairs of the keys line (DocumentKeys): Space held half
/// a second ships when every criterion is ticked (D-591). Ship is a moment: the release sums itself
/// up, the divisions of its cards light up one by one and the name gets «[x]»; the page stays and says
/// when it shipped. The twin of OfficeReleasePage.cs.
///
/// Without a number the page makes a new release: the same fields, empty, and «Enter create».
@MainActor
final class ReleasePage: DocumentPage {
    let number: Int?
    let deckGiven: Bool

    /// What is typed in a new release so far.
    @Published var name = "" {
        didSet { onKeys?() }
    }
    @Published var goal = ""
    @Published private(set) var drafts: [String] = []
    @Published private(set) var draftDeck: String?
    var typedCriterion = ""

    /// A quiet word of the page after an action, «Черновик заметок скопирован», until the next change.
    @Published private(set) var notice: String?

    /// How many divisions of the bar of cards, and of the bar of waves, are lit while their moment
    /// plays (D-591, D-592).
    @Published private(set) var cardsLit = Int.max
    @Published private(set) var wavesLit = Int.max

    private var wasShipped: Bool?
    private var wasLive: Int?
    private var gone = false

    init(host: DocumentHost, store: OfficeStore, number: Int?, deck: String? = nil) {
        self.number = number
        deckGiven = deck != nil
        super.init(host: host, store: store)
        draftDeck = deck
        wasShipped = release?.shipped
        wasLive = release?.waves.filter(\.live).count
    }

    var release: OfficeRelease? { number.flatMap { store.office.findRelease($0) } }

    var deck: OfficeDeck? { store.office.findDeck(release?.deck ?? draftDeck ?? "") }

    var area: Bool { deck?.kind == .area }

    var session: SessionLink? { number.flatMap { host?.sessionOf(store, .release, $0) } }

    override var place: String {
        let kind = number == nil ? (area ? Strings.officeNewGoal : Strings.officeNewRelease).lowercased()
            : area ? Strings.officeGoal : Strings.officeReleaseWord
        return store.environment + " · " + kind
    }

    /// A new release has no row to move along yet.
    override var work: OfficeWork? { number.map { OfficeWork(store: store, kind: .release, number: $0) } }

    override func shows(_ store: OfficeStore, _ number: Int?) -> Bool { store === self.store && number == self.number }

    override func refresh() {
        if number != nil {
            guard let release else {
                // Deleted here or by an agent: the page has nothing to show.
                if !gone {
                    gone = true
                    close()
                }
                return
            }
            playMoments(release)
        }
        changed()
    }

    /// Ship is a moment when it happens while the page is open (D-591): the cards light up one by one
    /// under the counts, each with a note, and the reward closes it (D-630); a release with no cards has
    /// the reward alone. A wave that goes live lights its division: the small moment (D-592).
    private func playMoments(_ release: OfficeRelease) {
        let live = release.waves.filter(\.live).count
        if wasShipped == false, release.shipped {
            let cards = OfficeReleases.summary(store.office, release.number)?.cards ?? 0
            ShipSound.play(lightOneByOne(cards) { [weak self] in self?.cardsLit = $0 })
        } else if let before = wasLive, live > before {
            lightOneByOne(live - before) { [weak self] in self?.wavesLit = before + $0 }
        }
        wasShipped = release.shipped
        wasLive = live
    }

    override var keys: [DocumentKey] {
        guard let release else {
            return DocumentKeys.draft(named: !name.trimmingCharacters(in: .whitespaces).isEmpty)
        }
        return DocumentKeys.release(ReleaseWindowState(
            criteria: release.criteria.count, open: release.criteria.filter { !$0.done }.count, shipped: release.shipped, goal: area,
            inSession: session != nil, deleting: deleting))
    }

    override var deleteWords: (words: String, name: String)? {
        guard let release, !release.shipped else { return nil }
        let cards = store.office.cards.filter { $0.release == release.number }.count
        return (DocumentKeys.releaseDeleteWords(criteria: release.criteria.count, cards: cards, goal: area), DocumentKeys.quoted(release.name))
    }

    override var heldWords: (caption: String, words: String, name: String)? {
        guard let release, !release.shipped else { return nil }
        return area
            ? (Strings.officeReachStripCaption, Strings.officeReachStrip, DocumentKeys.quoted(release.name))
            : (Strings.officeShipStripCaption, Strings.officeShipStrip, DocumentKeys.quoted(release.name))
    }

    /// F puts the cards of the release into today.
    override func ownKey(_ name: String) -> Bool {
        guard !deleting, release != nil, name == InputMap.key(.today) else { return false }
        allToday()
        return true
    }

    override func run(_ action: DocumentAction) {
        guard let release else {
            // A new release: «Enter create · Esc cancel» in the keys line (D-609).
            if action == .create { create() } else if action == .cancel { close() }
            return
        }
        switch action {
        case .session: host?.enterSession(store, .release, release.number)
        case .ship: edit { OfficeReleases.ship($0, release.number, OfficeStore.now, .owner) }
        case .deck: openDeck()
        case .copyNotes: copyNotes(release)
        default: break
        }
    }

    override func deleteForever() {
        if let release { edit { OfficeReleases.delete($0, release.number, .owner) } }
    }

    // ---- what the page changes ----

    func edit(_ change: (OfficeData) -> OfficeResult) {
        notice = nil
        self.change(goal: area, change)
    }

    func openDeck() {
        if let deck { host?.go(OfficePlace(.deck, deck: deck.code, environment: store.environment)) }
    }

    func allToday() {
        if let release, !release.shipped {
            edit { OfficeDay.moveRelease($0, release.number, .today, OfficeStore.now) }
        }
    }

    /// C: the draft of the notes from the feed goes to the clipboard, and the page says so. With
    /// nothing to copy it says why (D-609).
    private func copyNotes(_ release: OfficeRelease) {
        let draft = ReleaseFeed.draft(release.name, feed)
        guard !draft.isEmpty else {
            notice = Strings.officeNotesEmpty
            return
        }
        NSPasteboard.general.clearContents()
        notice = NSPasteboard.general.setString(draft, forType: .string) ? Strings.officeNotesCopied : Strings.copyFailed
    }

    /// The feed of a shipped release: what each card gave, the first done first (D-553).
    var feed: [FeedLine] {
        guard let release, release.shipped else { return [] }
        return ReleaseFeed.lines(store.office, release.number, offsetMinutes: OfficeStore.now.offsetMinutes)
    }

    func addCriterion(_ text: String) {
        typedCriterion = ""
        if let release {
            edit { OfficeReleases.addCriterion($0, release.number, text, .owner) }
        } else {
            drafts.append(text.trimmingCharacters(in: .whitespaces))
        }
    }

    func removeDraft(_ at: Int) { drafts.remove(at: at) }

    func pickDeck(_ store: OfficeStore, _ code: String) {
        self.store = store
        draftDeck = code
        said = nil
        changed()
    }

    /// Makes the new release in «later», last, and opens its own page in place of this one.
    func create() {
        guard let deck = draftDeck else {
            said = Strings.officeReleaseNoDeck
            return
        }
        let name = name.trimmingCharacters(in: .whitespaces)
        guard !name.isEmpty else { return }
        let typed = typedCriterion.trimmingCharacters(in: .whitespaces)
        let criteria = drafts + (typed.isEmpty ? [] : [typed])
        let result = store.change { OfficeReleases.add($0, deck, name, goal, criteria, .owner) }
        guard result.done, let number = result.number else {
            said = OfficeLook.refusal(result, goal: area)
            return
        }
        let (host, store) = (host, store)
        close()
        DispatchQueue.main.async { host?.openRelease(store, number) }
    }
}

struct ReleasePageView: View {
    @ObservedObject var page: ReleasePage

    var body: some View {
        let release = page.release
        let shipped = release?.shipped == true
        VStack(alignment: .leading, spacing: 0) {
            title(release)
            if let at = release?.shippedAt {
                SmallText(Strings.format(page.area ? Strings.officeReachedOn : Strings.officeShippedOn, OfficeLook.day(at)), Theme.muted)
                    .padding(.top, 10)
                    .padding(.bottom, 8)
            }
            if let release, shipped { summary(release) }
            properties(release).padding(.top, shipped ? 0 : 14)
            feed
            if let said = page.said {
                SmallText(said, Theme.caution).padding(.top, 8)
            } else if let notice = page.notice {
                SmallText(notice, Theme.muted).padding(.top, 8)
            }
            goal(release).padding(.top, 16).padding(.bottom, 6)
            criteria(release)
            if let release { cards(release) }
        }
    }

    // ---- the name and the goal ----

    private func title(_ release: OfficeRelease?) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 10) {
            if let release {
                if release.shipped {
                    SignMark(sign: .done, size: Theme.textTitle, inColumn: false)
                    Head(text: release.name, small: true, plain: true)
                } else {
                    BareField(saved: release.name, size: Theme.textTitle, weight: .medium, asked: page.titleAsked, headed: true) { name in
                        page.edit { OfficeReleases.edit($0, release.number, .owner, name: name) }
                    }
                }
            } else {
                DraftField(
                    text: $page.name, size: Theme.textTitle, weight: .medium,
                    placeholder: page.area ? Strings.officeGoalName : Strings.officeReleaseName, focusedAtStart: true, submit: { page.create() }, cancel: { page.close() })
            }
        }
    }

    /// The goal is one paragraph: Enter saves it, as the name.
    @ViewBuilder private func goal(_ release: OfficeRelease?) -> some View {
        let hint = page.area ? Strings.officeGoalGoalHint : Strings.officeReleaseGoalHint
        if let release {
            if release.shipped {
                SmallText(release.goal, Theme.muted)
            } else {
                BareField(saved: release.goal, tone: Theme.muted, placeholder: hint) { goal in
                    page.edit { OfficeReleases.edit($0, release.number, .owner, goal: goal) }
                }
            }
        } else {
            DraftField(text: $page.goal, tone: Theme.muted, placeholder: hint, cancel: { page.close() })
        }
    }

    // ---- the properties ----

    /// The pairs: deck, month, cards, waves, session. A new release chooses its deck when none was
    /// given.
    private func properties(_ release: OfficeRelease?) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Property(Strings.officePropDeck) {
                if release == nil, !page.deckGiven {
                    deckChoice
                } else {
                    DeckValue(deck: page.deck, name: page.deck?.name ?? "", open: release == nil ? nil : { page.openDeck() })
                }
            }
            Property(Strings.officePropMonth) { month(release) }
            if let release {
                let progress = OfficeReleases.progress(page.store.office, release.number)
                Property(Strings.officePropCards) { SmallText(ProgressWords.of(progress.done, progress.all), Theme.muted) }
                if !release.waves.isEmpty {
                    Property(Strings.officePropWaves) { waves(release) }
                }
                Property(Strings.officePropSession) {
                    let session = page.sessionWords(page.session)
                    SmallText(session.text, session.runs ? Theme.ink : Theme.muted)
                }
            }
        }
    }

    /// The deck of a new release, chosen from the decks of every environment.
    private var deckChoice: some View {
        PropertyChip(key: "", value: page.deck?.name ?? Strings.officeChipChoose, quiet: page.deck == nil) {
            (page.host?.stores ?? []).flatMap { store in
                store.office.decks.map { deck in
                    OfficeChoice(text: deck.name, chosen: deck.code == page.draftDeck) { page.pickDeck(store, deck.code) }
                }
            }
        }
    }

    /// «[декабрь] январь позже»: a click moves the release, as a drag in the roadmap does (D-474). A
    /// shipped release says its month; a new one goes to «позже», last.
    @ViewBuilder private func month(_ release: OfficeRelease?) -> some View {
        let today = OfficeStore.today
        if let release, !release.shipped {
            let columns: [RoadmapColumn] = [.thisMonth, .nextMonth, .later]
            BracketChoice(
                words: [OfficeLook.month(ahead: 0), OfficeLook.month(ahead: 1), Strings.officeWhenLater],
                chosen: columns.firstIndex(of: OfficeReleases.columnOf(release, today))
            ) { at in
                if let at { page.edit { OfficeReleases.plan($0, release.number, columns[at], today, .owner) } }
            }
        } else {
            SmallText(release?.month.map(OfficeLook.monthName) ?? Strings.officeWhenLater, Theme.muted)
        }
    }

    /// «2 из 6 на проде» and the bar of the waves (D-592).
    private func waves(_ release: OfficeRelease) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            SmallText(Strings.format(Strings.officeWavesLive, release.waves.filter(\.live).count, release.waves.count), Theme.muted)
            TickBar(ticks: release.waves.map(\.live), deck: page.deck, lit: page.wavesLit, thickness: Theme.barThin)
        }
    }

    // ---- a shipped release ----

    /// A shipped release sums itself up under its title: cards, days since its first card, criteria;
    /// the bar of its cards; and «Мы молодцы» (mock-ship, direction A). A reached goal of an area says
    /// the same without the cheer of a product.
    @ViewBuilder private func summary(_ release: OfficeRelease) -> some View {
        if let summary = OfficeReleases.summary(page.store.office, release.number) {
            VStack(alignment: .leading, spacing: 0) {
                Flow(gap: 18, lineGap: 6) {
                    count("\(summary.cards)", DocumentKeys.shipCards(summary.cards))
                    count("\(summary.days)", DocumentKeys.shipDays(summary.days, from: OfficeLook.day(summary.from)))
                    count(ProgressWords.of(release.criteria, \.done), Strings.officeShipCriteria)
                }
                if summary.cards > 0 {
                    TickBar(ticks: Array(repeating: true, count: summary.cards), deck: page.deck, lit: page.cardsLit).padding(.top, 20)
                }
                if !page.area { Quote(words: Strings.officeShipCheer).padding(.top, 12) }
            }
            .padding(.top, 4)
            .padding(.bottom, 6)
        }
    }

    private func count(_ number: String, _ words: String) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(number).font(Theme.mono(Theme.textBody, weight: .medium)).foregroundStyle(Theme.ink)
            Text(words).font(Theme.mono(Theme.textSmall)).foregroundStyle(Theme.quietText)
        }
        .fixedSize()
    }

    /// «Лента релиза 3» and a line per done card: its day, its title in ink and what it changed.
    @ViewBuilder private var feed: some View {
        let lines = page.feed
        if !lines.isEmpty {
            VStack(alignment: .leading, spacing: 4) {
                SectionHead(name: Strings.officeFeedHead, count: "\(lines.count)")
                ForEach(lines, id: \.card) { line in
                    HStack(alignment: .firstTextBaseline, spacing: 0) {
                        // The column of days: «30 нояб.» fits with the gap after it.
                        SmallText(OfficeLook.feedDay(line.day), Theme.quietText).frame(width: 68, alignment: .leading)
                        WrappedText(
                            Text(line.title).foregroundColor(Theme.ink)
                                + Text(line.changed.map { " — " + $0 } ?? "").foregroundColor(Theme.muted),
                            size: Theme.textSmall)
                    }
                }
            }
            .padding(.top, 16)
        }
    }

    // ---- the criteria ----

    /// «Критерии отмечено 3 из 4», the bar and the criteria: a click ticks one, the cross takes it out;
    /// a shipped release keeps them in ink and says what the product can do now (D-591). A new release
    /// shows the criteria typed so far.
    @ViewBuilder private func criteria(_ release: OfficeRelease?) -> some View {
        let shipped = release?.shipped == true
        let ticks = release?.criteria.map(\.done) ?? page.drafts.map { _ in false }
        if !ticks.isEmpty {
            Group {
                if shipped, !page.area, let deck = page.deck {
                    SmallText(Strings.format(Strings.officeShipCanNow, deck.name), Theme.quietText)
                } else {
                    SectionHead(name: Strings.officeCriteriaHead, count: ProgressWords.ticked(ticks) { $0 })
                }
            }
            .padding(.top, 16)
            TickBar(ticks: ticks, deck: page.deck).padding(.vertical, 8)
        }
        VStack(alignment: .leading, spacing: 4) {
            if let release {
                ForEach(release.criteria, id: \.id) { criterion in
                    TickedLine(
                        done: criterion.done, text: criterion.text, tone: shipped ? Theme.ink : Theme.muted,
                        under: criterion.done ? criterion.now.map { Strings.format(Strings.officeCriterionNow, $0) } : nil,
                        removeTip: Strings.officeCriterionDelete,
                        remove: shipped ? nil : { page.edit { OfficeReleases.removeCriterion($0, release.number, criterion.id, .owner) } },
                        click: shipped ? nil : { page.edit { OfficeReleases.tick($0, release.number, criterion.id, !criterion.done, .owner) } })
                }
            } else {
                ForEach(Array(page.drafts.enumerated()), id: \.offset) { at, draft in
                    TickedLine(done: false, text: draft, tone: Theme.ink, removeTip: Strings.officeCriterionDelete, remove: { page.removeDraft(at) })
                }
            }
        }
        .padding(.top, 4)
        if !shipped {
            NewLineField(hint: Strings.officeCriterionNew, typed: { page.typedCriterion = $0 }, add: page.addCriterion)
        }
    }

    // ---- the cards ----

    /// «Карточки 2 из 3» and the cards of the release; a click opens a card. A shipped release tells
    /// its done cards in the feed; the list keeps only what was left open, so a card is said once. A
    /// release with waves shows its cards under the head of each wave, in their order, then the cards
    /// without a wave (D-592).
    @ViewBuilder private func cards(_ release: OfficeRelease) -> some View {
        let cards = page.store.office.cards.filter { $0.release == release.number && !(release.shipped && $0.done) }.inRow()
        if !cards.isEmpty {
            HStack(alignment: .firstTextBaseline, spacing: 16) {
                SectionHead(name: Strings.officePropCards, count: ProgressWords.of(cards, \.done))
                if !release.shipped { WordLink(Strings.officeAllToday, Theme.quietText, click: page.allToday) }
            }
            .padding(.top, 16)
        }
        VStack(alignment: .leading, spacing: 0) {
            if release.waves.isEmpty || release.shipped {
                list(cards)
            } else {
                ForEach(Array(OfficeWaves.groups(page.store.office, release.number).enumerated()), id: \.offset) { at, group in
                    HStack(alignment: .firstTextBaseline, spacing: 8) {
                        SectionHead(name: group.wave?.name ?? Strings.officeNoWave, count: ProgressWords.of(group.cards, \.done))
                        if group.wave?.live == true { SmallText(Strings.officeWaveLive, Theme.positive).fixedSize() }
                    }
                    .padding(.top, at > 0 ? 12 : 4)
                    .padding(.bottom, 4)
                    list(cards.filter { card in group.cards.contains { $0.number == card.number } })
                }
            }
        }
        .padding(.top, 4)
        if !release.shipped {
            NewLineField(hint: page.area ? Strings.officeGoalNewCard : Strings.officeReleaseNewCard) { title in
                page.edit { OfficeCards.add($0, release.deck, title, OfficeStore.now, .owner, release: release.number) }
            }
        }
    }

    private func list(_ cards: [OfficeCard]) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            ForEach(cards, id: \.number) { card in
                TickedLine(done: card.done, text: card.title, click: { page.host?.openCard(page.store, card.number) })
            }
        }
    }
}

/// A release whole in the main zone (D-595): the same page as in the panel, as wide as the window of a
/// release (760 at most), with its keys along the bottom of the window. Esc goes back to the screen it
/// was opened from. The twin of OfficeReleaseView.cs.
@MainActor
final class ReleaseScreen: OfficeScreen {
    let whole: ReleasePage?
    private let number: Int

    init(scene: OfficeScene, place: OfficePlace) {
        number = place.release ?? 0
        whole = ReleasePage(host: scene, store: scene.storeOf(place.environment), number: number)
        super.init(scene: scene)
        whole?.onClose = { [weak scene] in DispatchQueue.main.async { scene?.goBack() } }
        whole?.onKeys = { [weak scene] in scene?.showKeys() }
        whole?.onMove = { [weak self] in self?.move($0, self?.whole?.work) }
        whole?.whole = true
    }

    /// The legend keeps the weights of the Plan, the lens a release is opened through.
    override var weights: [DeckId: String]? {
        scene.map { DeckWeights.ofPlan(OfficePlan.board($0.planOffices, .day, OfficeStore.today)) }
    }

    override func refresh() {
        objectWillChange.send()
        whole?.refresh()
    }

    override func clearSelection() { scene?.goBack() }

    override var keyActions: [KeyAction] { whole.flatMap { scene?.keysOf($0) } ?? [] }

    /// The page hears its keys; Esc closes its question first, then goes back.
    override func key(_ event: NSEvent) -> Bool {
        if KeyNames.of(event) == InputMap.key(.back) {
            if whole?.closeQuestion() != true { scene?.goBack() }
            return true
        }
        return whole?.key(event) == true || KeyActions.press(event, in: keyActions)
    }

    override func keyUp(_ event: NSEvent) -> Bool { whole?.keyUp(event) ?? false }
}

struct ReleaseScreenView: View {
    /// The widest the page grows, as the window of a release on the mockups.
    private static let widest: CGFloat = 760

    @ObservedObject var screen: ReleaseScreen

    var body: some View {
        ScrollView {
            if let page = screen.whole {
                DocumentPageView(page: page)
                    .frame(maxWidth: Self.widest, alignment: .leading)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
        }
    }
}
