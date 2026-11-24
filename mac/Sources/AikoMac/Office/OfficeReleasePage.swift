import AikoKit
import SwiftUI

/// What the window of a release or a goal shows (D-515), the twin of OfficeReleasePage.cs: a
/// document in one column, as the window of a card. The name, a row of chips for the deck, the
/// month of the roadmap and the cards done; the goal; the criteria with their ticks; the cards of
/// the release. The actions are icons in the bar: ship (reached for a goal), the whole release in
/// focus for today, a session for the release, delete. Ship waits for every criterion, as done
/// waits for the checklist of a card (D-480).
struct OfficeReleasePage: View {
    @ObservedObject var store: OfficeStore
    @ObservedObject var state: OfficeDocumentState
    let scene: OfficeScene
    let number: Int
    let close: () -> Void

    var body: some View {
        let office = store.office
        if let release = office.findRelease(number) {
            let deck = office.findDeck(release.deck)
            let area = deck?.kind == .area
            VStack(spacing: 0) {
                bar(release, deck, area)
                ScrollView {
                    VStack(alignment: .leading, spacing: 0) {
                        if release.shipped {
                            fixed(release.name, size: Theme.textTitle, weight: .medium, tone: Theme.ink)
                        } else {
                            BareField(saved: release.name, size: Theme.textTitle, weight: .medium) { name in
                                change(area) { OfficeReleases.edit($0, number, .owner, name: name) }
                            }
                        }
                        ReleaseChips(release: release, deck: deck, area: area, office: office) { column in
                            change(area) { OfficeReleases.plan($0, number, column, OfficeStore.today, .owner) }
                        }
                        .padding(.top, 14)
                        note(release)
                        goal(release, area).padding(.top, 14)
                        criteria(release, area)
                        cards(office, release, area)
                    }
                    .padding(EdgeInsets(top: 18, leading: Theme.pageGutter, bottom: 18, trailing: Theme.pageGutter))
                }
            }
            .background(Theme.background)
            .officeQuestion(state.question) { state.question = nil }
            .officeFloatLayer(state.float)
        } else {
            Theme.background
        }
    }

    private func change(_ area: Bool, _ change: (OfficeData) -> OfficeResult) {
        state.change(store, goal: area, change)
    }

    // ---- the bar ----

    private func bar(_ release: OfficeRelease, _ deck: OfficeDeck?, _ area: Bool) -> some View {
        let kind = area ? Strings.officeGoal : Strings.officeReleaseWord
        let open = release.criteria.filter { !$0.done }.count
        let height = DocumentBar<EmptyView>.height
        return DocumentBar(deck: deck, words: deck.map { "\($0.name) · \(kind)" } ?? kind) {
            if !release.shipped {
                if open > 0 {
                    OfficeActionOff(icon: "trophy", tip: OfficeLook.refusal(.refused(store.office, .openCriteria, count: open), goal: area) ?? "")
                } else {
                    OfficeAction(icon: "trophy", tip: area ? Strings.officeGoalReachTip : Strings.officeReleaseShipTip,
                                 hoverTone: Theme.positive, width: 40, height: height) {
                        change(area) { OfficeReleases.ship($0, number, OfficeStore.now, .owner) }
                    }
                }
                OfficeAction(icon: "location-crosshairs", tip: area ? Strings.officeGoalFocusTip : Strings.officeReleaseFocusTip,
                             width: 40, height: height) {
                    change(area) { OfficeDay.focusRelease($0, number, .today, actor: .owner) }
                }
                OfficeAction(icon: "square-terminal", tip: area ? Strings.officeGoalSessionTip : Strings.officeReleaseSessionTip,
                             width: 40, height: height) {
                    scene.startReleaseSession(number)
                }
                OfficeAction(icon: "trash", tip: area ? Strings.officeGoalDeleteTip : Strings.officeReleaseDeleteTip,
                             hoverTone: Theme.destructive, width: 40, height: height) {
                    askDelete(release, area)
                }
                DocumentBar<EmptyView>.divider
            }
            OfficeAction(icon: "cross", tip: Strings.officeCardCloseTip, width: 40, height: height, action: close)
        }
    }

    /// The question before a release goes; its cards stay in the deck (D-515). The window closes
    /// when the release is gone.
    private func askDelete(_ release: OfficeRelease, _ area: Bool) {
        state.question = OfficeQuestion(
            title: area ? Strings.officeGoalDeleteTitle : Strings.officeReleaseDeleteTitle,
            body: Strings.format(area ? Strings.officeGoalDeleteBody : Strings.officeReleaseDeleteBody, release.name),
            yes: Strings.officeDelete
        ) {
            state.question = nil
            change(area) { OfficeReleases.delete($0, number, .owner) }
        }
    }

    // ---- the parts ----

    /// The refusal of the last change, or the mark of a release that was moved.
    @ViewBuilder
    private func note(_ release: OfficeRelease) -> some View {
        if let said = state.said {
            SaidLine(words: said).padding(.top, 6)
        } else if let moved = OfficeLook.movedFrom(release, OfficeStore.today) {
            MovedMark(words: moved, tip: OfficeLook.moves(release)).padding(.top, 6)
        }
    }

    @ViewBuilder
    private func goal(_ release: OfficeRelease, _ area: Bool) -> some View {
        if release.shipped {
            fixed(release.goal, size: Theme.textBody, weight: .regular, tone: Theme.muted)
        } else {
            BareField(saved: release.goal, tone: Theme.muted,
                      placeholder: area ? Strings.officeGoalGoalHint : Strings.officeReleaseGoalHint, emptyAllowed: true) { goal in
                change(area) { OfficeReleases.edit($0, number, .owner, goal: goal) }
            }
        }
    }

    /// The words of a shipped release: they stay as they were shipped.
    private func fixed(_ text: String, size: CGFloat, weight: Font.Weight, tone: Color) -> some View {
        Text(text)
            .font(Theme.mono(size, weight: weight))
            .foregroundStyle(tone)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
            .textSelection(.enabled)
    }

    /// "criteria 1 of 6" and the criteria: a click ticks one, the cross takes it out. A release
    /// that is not shipped has the field of a new one under them.
    @ViewBuilder
    private func criteria(_ release: OfficeRelease, _ area: Bool) -> some View {
        if !release.criteria.isEmpty {
            CriteriaHead(done: release.criteria.filter(\.done).count, all: release.criteria.count)
            ForEach(release.criteria, id: \.id) { criterion in
                TickRow(
                    done: criterion.done, text: criterion.text, removeTip: Strings.officeCriterionDelete,
                    tick: { change(area) { OfficeReleases.tick($0, number, criterion.id, !criterion.done, .owner) } },
                    remove: { change(area) { OfficeReleases.removeCriterion($0, number, criterion.id, .owner) } })
            }
        }
        if !release.shipped {
            NewTickRow(hint: Strings.officeCriterionNew) { text in
                change(area) { OfficeReleases.addCriterion($0, number, text, .owner) }
            }
            .padding(.top, release.criteria.isEmpty ? 14 : 0)
        }
    }

    /// "cards · 6" and the cards of the release: the status in quiet words, the title and the
    /// reference. A click opens the window of the card. Under them, a new card of this release.
    @ViewBuilder
    private func cards(_ office: OfficeData, _ release: OfficeRelease, _ area: Bool) -> some View {
        let cards = OfficeDocuments.releaseCards(office, number)
        VStack(alignment: .leading, spacing: 0) {
            OfficeLook.tiny(Strings.format(Strings.officeReleaseCardsCount, cards.count), Theme.quietText)
                .padding(.bottom, 10)
            ForEach(cards, id: \.number) { card in
                ReleaseCardRow(card: card, reference: "\(release.deck)-\(card.number)") {
                    scene.openCard(card.number)
                }
            }
        }
        .padding(.top, 14)
        if !release.shipped {
            NewCardRow(hint: area ? Strings.officeGoalNewCard : Strings.officeReleaseNewCard) { title in
                change(area) { OfficeCards.add($0, release.deck, title, OfficeStore.now, .owner, release: number) }
            }
            .padding(.top, 2)
        }
    }
}

/// The deck, the month of the roadmap and the cards done. The month is changed by its list, as a
/// drag in the roadmap does (D-474).
private struct ReleaseChips: View {
    let release: OfficeRelease
    let deck: OfficeDeck?
    let area: Bool
    let office: OfficeData
    let plan: (RoadmapColumn) -> Void

    var body: some View {
        let today = OfficeStore.today
        let progress = OfficeReleases.progress(office, release.number)
        ChipFlow {
            PropertyChip(key: Strings.officeChipDeck, value: deck?.name ?? release.deck)
            if release.shipped {
                PropertyChip(key: Strings.officeChipMonth, value: area ? Strings.officeReached : Strings.officeShipped)
            } else {
                let now = OfficeReleases.columnOf(release, today)
                PropertyChip(key: Strings.officeChipMonth, value: OfficeLook.column(now, today)) {
                    RoadmapColumn.allCases.map { column in
                        OfficeChoice(text: OfficeLook.column(column, today), chosen: column == now) { plan(column) }
                    }
                }
            }
            PropertyChip(key: Strings.officeChipCards, value: Strings.format(Strings.officeOf, progress.done, progress.all))
        }
    }
}

/// "criteria 1 of 6", 14 over the criteria.
struct CriteriaHead: View {
    let done: Int
    let all: Int

    var body: some View {
        OfficeLook.tiny(Strings.format(Strings.officeCriteriaCount, done, all), Theme.quietText)
            .padding(.top, 14)
            .padding(.bottom, 14)
    }
}

/// One card of a release: its status in quiet words, 72 wide, the title and the reference. The
/// quiet words are smaller than the title: 2 down puts them on its first line.
private struct ReleaseCardRow: View {
    let card: OfficeCard
    let reference: String
    let open: () -> Void

    @State private var hovering = false

    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            OfficeLook.tiny(OfficeLook.status(card.status), Theme.quietText)
                .frame(width: 72, alignment: .leading)
                .padding(.top, 2)
            Text(card.title)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(card.status == .done ? Theme.muted : Theme.ink)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
            OfficeLook.tiny(reference, Theme.quietText)
                .padding(.leading, 12)
                .padding(.top, 2)
        }
        .padding(.horizontal, 6)
        .padding(.vertical, 2)
        .background(Theme.raised.opacity(hovering ? 1 : 0))
        .contentShape(Rectangle())
        .onHover { hovering = $0 }
        .onTapGesture(perform: open)
    }
}

/// "+ New card in this release": Enter makes the card in the backlog of the deck, in this release.
struct NewCardRow: View {
    let hint: String
    let add: (String) -> Void

    @State private var text = ""

    var body: some View {
        HStack(spacing: 8) {
            Glyph("plus", .small, Theme.quietText)
            TextField("", text: $text)
                .textFieldStyle(.plain)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.ink)
                .officeEntry(hint, empty: text.isEmpty, size: Theme.textBody)
                .onSubmit {
                    guard !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
                    let title = text
                    text = ""
                    add(title)
                }
                .onExitCommand { text = "" }
        }
        .padding(.horizontal, 6)
        .padding(.vertical, 2)
    }
}
