import AikoKit
import SwiftUI

/// What the window of a card shows: a document in one column (D-479), the twin of
/// OfficeCardPage.cs. The title, a row of chips for the status, the type, the release, the focus and
/// the repeat, each changed by a click (D-507); the description with its checklist (D-480, D-493);
/// the comments and the field of a new one. The actions are icons in the bar: done, focus for
/// today, a session for the card, archive, delete (D-481). It draws itself again when the Office
/// changes, also when an agent edits the card; the window closes when the card is gone.
struct OfficeCardPage: View {
    @ObservedObject var store: OfficeStore
    @ObservedObject var state: OfficeDocumentState
    let scene: OfficeScene
    let number: Int
    let close: () -> Void

    var body: some View {
        let office = store.office
        if let card = office.findCard(number) {
            let deck = office.findDeck(card.deck)
            VStack(spacing: 0) {
                bar(card, deck)
                ScrollView {
                    VStack(alignment: .leading, spacing: 0) {
                        BareField(saved: card.title, size: Theme.textTitle, weight: .medium) { title in
                            state.change(store) { OfficeCards.edit($0, number, title: title) }
                        }
                        chips(office, card, deck).padding(.top, 14)
                        if let said = state.said {
                            SaidLine(words: said).padding(.top, 10)
                        }
                        BareField(
                            saved: Checklist.prose(card.description), tone: Theme.muted,
                            placeholder: Strings.officeCardDescription, emptyAllowed: true
                        ) { prose in
                            let description = Checklist.withProse(card.description, prose)
                            state.change(store) { OfficeCards.edit($0, number, description: description) }
                        }
                        .padding(.top, 14)
                        if let again = OfficeLook.repeatAgain(card) {
                            RepeatHint(words: again).padding(.top, 14)
                        }
                        checklist(card)
                        comments(card)
                        CommentField { body in
                            state.change(store) { OfficeCards.comment($0, number, body, "owner", OfficeStore.now) }
                        }
                        .padding(.top, 14)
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

    // ---- the bar ----

    /// The deck and the card on the left, the actions on the right.
    private func bar(_ card: OfficeCard, _ deck: OfficeDeck?) -> some View {
        let words = deck.map { "\($0.name) · \($0.code)-\(card.number)" } ?? "\(Strings.officeInbox) · \(card.number)"
        let open = Checklist.open(card.description)
        return DocumentBar(deck: deck, words: words) {
            if card.status == .done {
                action("check", Strings.officeCardUndoneTip, hover: Theme.ink, tone: Theme.positive) {
                    OfficeCards.place($0, number, .todo, OfficeStore.now, actor: .owner)
                }
            } else if open > 0 {
                OfficeActionOff(icon: "check", tip: Strings.format(Strings.officeDoneRefused, open))
            } else {
                action("check", Strings.officeCardDoneTip, hover: Theme.positive) { OfficeCards.done($0, number, OfficeStore.now) }
            }

            if card.focus?.list == .today {
                action("location-crosshairs", Strings.officeMenuUnfocus, tone: Theme.ink) { OfficeDay.clearFocus($0, number, actor: .owner) }
            } else if card.status == .done {
                OfficeActionOff(icon: "location-crosshairs", tip: Strings.officeCardFocusTip)
            } else {
                action("location-crosshairs", Strings.officeCardFocusTip) { OfficeDay.setFocus($0, number, .today, actor: .owner) }
            }

            OfficeAction(icon: "square-terminal", tip: Strings.officeCardSessionTip, width: 40, height: DocumentBar<EmptyView>.height) {
                scene.startSession(number)
            }
            OfficeAction(icon: "box", tip: Strings.officeCardArchiveTip, width: 40, height: DocumentBar<EmptyView>.height) {
                store.changeBook { OfficeArchiving.archive($0, [number], OfficeStore.now, .owner) }
            }
            OfficeAction(icon: "trash", tip: Strings.officeDelete, hoverTone: Theme.destructive, width: 40, height: DocumentBar<EmptyView>.height) {
                askDelete(card, deck)
            }
            DocumentBar<EmptyView>.divider
            OfficeAction(icon: "cross", tip: Strings.officeCardCloseTip, width: 40, height: DocumentBar<EmptyView>.height, action: close)
        }
    }

    private func action(
        _ icon: String, _ tip: String, hover: Color = Theme.ink, tone: Color = Theme.muted,
        _ change: @escaping (OfficeData) -> OfficeResult
    ) -> OfficeAction {
        OfficeAction(icon: icon, tip: tip, hoverTone: hover, tone: tone, width: 40, height: DocumentBar<EmptyView>.height) {
            state.change(store, change)
        }
    }

    /// The question before a card goes for good (D-485). The window closes when the card is gone.
    private func askDelete(_ card: OfficeCard, _ deck: OfficeDeck?) {
        let body = deck.map { Strings.format(Strings.officeCardDeleteBody, card.title, $0.name) }
            ?? Strings.format(Strings.officeCardDeleteBodyInbox, card.title)
        state.question = OfficeQuestion(title: Strings.officeCardDeleteTitle, body: body, yes: Strings.officeDelete) {
            state.question = nil
            state.change(store) { OfficeCards.delete($0, number, .owner) }
        }
    }

    // ---- the chips ----

    private func chips(_ office: OfficeData, _ card: OfficeCard, _ deck: OfficeDeck?) -> some View {
        ChipFlow {
            PropertyChip(key: Strings.officeChipStatus, value: OfficeLook.status(card.status)) {
                CardStatus.allCases.map { status in
                    choice(OfficeLook.status(status), card.status == status) { OfficeCards.place($0, number, status, OfficeStore.now, actor: .owner) }
                }
            }
            PropertyChip(key: Strings.officeChipType, value: OfficeLook.typeWord(card.type)) {
                CardType.allCases.map { type in
                    choice(OfficeLook.typeWord(type), card.type == type) { OfficeCards.edit($0, number, type: type) }
                }
            }
            if let deck {
                releaseChip(office, card, deck)
            }
            PropertyChip(key: Strings.officeChipFocus, value: OfficeLook.focus(card.focus?.list), quiet: card.focus == nil) {
                [choice(OfficeLook.focus(nil), card.focus == nil) { OfficeDay.clearFocus($0, number, actor: .owner) }]
                    + FocusList.allCases.map { list in
                        choice(OfficeLook.focus(list), card.focus?.list == list) { OfficeDay.setFocus($0, number, list, actor: .owner) }
                    }
            }
            repeatChip(card)
        }
    }

    /// The release of the card, or the goal in an area. Its list holds the releases of the deck on
    /// the roadmap and none; for a card in a release, the last row opens the release (D-515).
    private func releaseChip(_ office: OfficeData, _ card: OfficeCard, _ deck: OfficeDeck) -> some View {
        let area = deck.kind == .area
        let release = card.release.flatMap { office.findRelease($0) }
        let none = area ? Strings.officeChipNoGoal : Strings.officeChipNoRelease
        return PropertyChip(key: area ? Strings.officeGoal : Strings.officeChipRelease, value: release?.name ?? none, quiet: release == nil) {
            var rows = OfficeReleases.roadmap(office, deck.code, OfficeStore.today).map { planned in
                choice(planned.name, card.release == planned.number) { OfficeCards.setRelease($0, number, planned.number, .owner) }
            }
            rows.append(choice(none, card.release == nil) { OfficeCards.setRelease($0, number, nil, .owner) })
            if let release {
                rows.append(OfficeChoice(text: Strings.format(Strings.officeOpenRelease, release.name), chosen: nil, lineAbove: true) {
                    scene.openRelease(release.number)
                })
            }
            return rows
        }
    }

    /// Daily, weekly or none (D-507). Skipping is only for a card that repeats: it goes away until
    /// its next time.
    private func repeatChip(_ card: OfficeCard) -> some View {
        let off = card.repeats == .none
        return PropertyChip(
            key: Strings.officeChipRepeat, value: off ? Strings.officeRepeatNone : OfficeLook.repeats(card.repeats),
            quiet: off, icon: off ? nil : "rotate-right"
        ) {
            var rows = CardRepeat.allCases.map { repeats in
                choice(OfficeLook.repeats(repeats), card.repeats == repeats) { OfficeDay.setRepeat($0, number, repeats, OfficeStore.today) }
            }
            if !off {
                rows.append(OfficeChoice(text: Strings.officeRepeatSkip, chosen: nil, lineAbove: true) {
                    state.change(store) { OfficeDay.skip($0, number, OfficeStore.today) }
                })
            }
            return rows
        }
    }

    private func choice(_ text: String, _ chosen: Bool, _ change: @escaping (OfficeData) -> OfficeResult) -> OfficeChoice {
        OfficeChoice(text: text, chosen: chosen) { state.change(store, change) }
    }

    // ---- the checklist and the comments ----

    /// "checklist 3 of 12" and the items: a click ticks one, the cross takes it out (D-480). The
    /// field of a new item stands right under them, as one more line of the list.
    @ViewBuilder
    private func checklist(_ card: OfficeCard) -> some View {
        let items = Checklist.items(card.description)
        if !items.isEmpty {
            VStack(alignment: .leading, spacing: 0) {
                OfficeLook.tiny(Strings.format(Strings.officeChecklistCount, items.filter(\.done).count, items.count), Theme.quietText)
                    .padding(.bottom, 14)
                ForEach(items, id: \.index) { item in
                    TickRow(
                        done: item.done, text: item.text, removeTip: Strings.officeChecklistDelete,
                        tick: { state.change(store) { OfficeCards.setChecklistItem($0, number, item.index, !item.done) } },
                        remove: { state.change(store) { OfficeCards.removeChecklistItem($0, number, item.index) } })
                }
            }
            .padding(.top, 14)
        }
        NewTickRow(hint: Strings.officeChecklistNew) { text in
            state.change(store) { OfficeCards.addChecklistItem($0, number, text) }
        }
        .padding(.top, items.isEmpty ? 14 : 0)
    }

    @ViewBuilder
    private func comments(_ card: OfficeCard) -> some View {
        if !card.comments.isEmpty {
            VStack(alignment: .leading, spacing: 0) {
                OfficeLook.tiny(Strings.format(Strings.officeComments, card.comments.count), Theme.quietText)
                ForEach(Array(card.comments.enumerated()), id: \.offset) { _, comment in
                    OfficeLook.tiny(author(comment.author) + " · " + OfficeLook.when(comment.at, OfficeStore.now), Theme.quietText)
                        .padding(.top, 14)
                        .padding(.bottom, 2)
                    Text(comment.body)
                        .font(Theme.mono(Theme.textBody))
                        .foregroundStyle(Theme.muted)
                        .fixedSize(horizontal: false, vertical: true)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .textSelection(.enabled)
                }
            }
            .padding(.top, 14)
        }
    }

    private func author(_ author: String) -> String {
        switch author {
        case "agent": return Strings.officeCommentAgent
        case "owner": return Strings.officeCommentOwner
        default: return author
        }
    }
}

/// When a repeating card comes again, after the icon of the repeat.
private struct RepeatHint: View {
    let words: String

    var body: some View {
        HStack(spacing: 6) {
            Glyph("rotate-right", .small, Theme.quietText)
            Text(words)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.quietText)
        }
    }
}
