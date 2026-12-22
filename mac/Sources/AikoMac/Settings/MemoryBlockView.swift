import AikoKit
import SwiftUI

/// The memory on the Personality page (D-278, D-634): what Aiko remembers for long and the recent
/// facts, each shelf with four categories and their quotas, opening into their facts, and everything
/// a person may do to a fact by hand.
///
/// What to show is decided in AikoKit.MemoryPage and what a click does in AikoKit.MemoryHand.
/// This view only draws; MemoryBlockModel remembers what is open. The twin of MemoryBlock.cs.
struct MemoryBlockView: View {
    @EnvironmentObject private var keys: PageKeys
    @StateObject private var model = MemoryBlockModel()
    @StateObject private var erase = SettingsQuestion(Strings.settingsKeyEraseMemory)
    @StateObject private var remove = SettingsQuestion(Strings.settingsKeyRemoveFact)

    /// How far the facts stand from the names of the categories.
    private static let indent: CGFloat = 24

    var body: some View {
        let page = model.page

        VStack(alignment: .leading, spacing: 0) {
            if page.empty {
                Control.blockLabel(page.longTerm.title)
                QuietHint(Strings.memoryEmpty)
            } else {
                ForEach(page.shelves, id: \.longTerm) { shelf in
                    Control.blockLabel(shelf.title)
                    QuietHint(shelf.note).padding(.bottom, Theme.space4)
                    sections(shelf)
                }
            }

            if page.tooLong > 0 {
                caution(Strings.format(Strings.memoryTooLongNote, MemoryRules.maxLength))
            }
            if page.setAside > 0 {
                caution(Strings.format(Strings.memoryAsideNote, page.setAside))
            }
            if let adding = model.adding {
                addForm(page.longTerm, adding)
            }
            if let problem = model.problem {
                caution(problem)
            }

            foot(page)
            QuestionStrip(question: erase, words: Strings.memoryEraseAsk, names: ["\(page.count)"]) { model.eraseAll() }
            QuietHint(Strings.aikoOnWhat).padding(.top, Theme.space14)
        }
        .onChange(of: remove.isOpen) { _, open in
            if !open { model.keepAsked() }
        }
        .onAppear {
            // The model may have saved a fact since the page was built.
            model.reload()
            if model.erasingForCheck {
                DispatchQueue.main.async { keys.ask(erase) }
            }
        }
    }

    // ---- the list ----

    private func sections(_ shelf: MemoryShelf) -> some View {
        ForEach(shelf.sections, id: \.category) { section in
            let canOpen = section.count > 0 || Self.hasNote(shelf, section)
            let isOpen = canOpen && model.isOpen(shelf, section)
            QuotaRow(
                title: Self.title(section.category), count: section.count, quota: section.quota, isOpen: isOpen,
                press: canOpen ? { model.toggle(shelf, section) } : nil,
                takesKeys: model.focusRow == MemoryBlockModel.OpenRow(longTerm: shelf.longTerm, category: section.category),
                tookKeys: { model.focusRow = nil })

            if isOpen {
                if Self.hasNote(shelf, section) {
                    QuietHint(Strings.memoryYouNote).padding(.leading, Self.indent)
                }
                ForEach(section.facts, id: \.fact.id) { shown in
                    if shown.fact.id == model.editing {
                        editForm(shown.fact).padding(.leading, Self.indent)
                    } else if shown.fact.id == model.removing {
                        // The question stands in the place of the fact.
                        QuestionStrip(question: remove, words: Strings.memoryRemoveAsk, names: [shown.fact.text]) { model.removeAsked() }
                            .padding(.leading, Self.indent)
                    } else {
                        FactRow(shown: shown, model: model, takesKeys: model.focusFact == shown.fact.id) {
                            model.askRemove(shown.fact)
                            keys.ask(remove)
                        }
                        .padding(.leading, Self.indent)
                    }
                }
            }
        }
    }

    /// The note about the name and how to address the person: their facts are pinned, so it stands
    /// with the long-term ones.
    private static func hasNote(_ shelf: MemoryShelf, _ section: MemoryPageSection) -> Bool {
        shelf.longTerm && section.category == .you
    }

    // ---- the two forms ----

    private func editForm(_ fact: MemoryFact) -> some View {
        MemoryForm(
            editing: fact, text: fact.text, meaning: fact.meaning,
            save: { text, meaning in model.edit(fact, text, meaning) },
            cancel: { model.stopEditing() })
            .padding(.vertical, Theme.space8)
    }

    private func addForm(_ shelf: MemoryShelf, _ category: MemoryCategory) -> some View {
        let full = shelf.sections.first { $0.category == category }?.full ?? false

        return VStack(alignment: .leading, spacing: 0) {
            // The section is a choice among words, «Ты [Работа] Проекты Вкус», as every choice (D-493).
            BracketChoice(words: MemoryRules.categories.map(Self.tab), chosen: MemoryRules.categories.firstIndex(of: category)) { at in
                if let at { model.pick(MemoryRules.categories[at]) }
            }
            .padding(.bottom, Theme.space8)

            MemoryForm(
                editing: nil, text: model.draft.text, meaning: model.draft.meaning,
                canSave: !full, problem: full ? Strings.memoryFull : nil,
                typed: { model.draft = ($0, $1) },
                save: { text, meaning in model.add(text, meaning) },
                cancel: { model.stopAdding() })
        }
        .padding(.top, Theme.space14)
    }

    // ---- the foot ----

    private func foot(_ page: MemoryPage) -> some View {
        let note = model.adding != nil ? Strings.memoryAnyLanguageNote
            : page.empty ? ""
            : Strings.memoryEnglishNote

        return PageLine {
            QuietHint(note)
        } pairs: {
            // While a new fact is being typed the pair would open what is already open.
            if model.adding == nil {
                PagePair(SettingsKeys.addFact) { model.startAdding() }
            }
            PagePair(SettingsKeys.openMemoryFile) { model.openFile() }

            // Nothing to erase in an empty memory, so no pair that would do nothing.
            if !page.empty {
                PagePair(SettingsKeys.eraseMemory) { keys.ask(erase) }
            }
        }
        .padding(.top, Theme.space14)
    }

    // ---- small parts ----

    /// A line that asks for attention.
    private func caution(_ text: String) -> some View {
        QuietHint(text, tone: Theme.caution).padding(.top, Theme.space4)
    }

    private static func title(_ category: MemoryCategory) -> String {
        switch category {
        case .you: return Strings.memoryCategoryYou
        case .work: return Strings.memoryCategoryWork
        case .projects: return Strings.memoryCategoryProjects
        case .interests: return Strings.memoryCategoryInterests
        }
    }

    private static func tab(_ category: MemoryCategory) -> String {
        switch category {
        case .you: return Strings.memoryTabYou
        case .work: return Strings.memoryTabWork
        case .projects: return Strings.memoryTabProjects
        case .interests: return Strings.memoryTabInterests
        }
    }
}

/// The sign of the fold, the name, a thin bar and the count. The whole row opens and closes its facts.
/// A category with nothing in it has no sign and is no stop of the keyboard.
private struct QuotaRow: View {
    let title: String
    let count: Int
    let quota: Int
    let isOpen: Bool
    let press: (() -> Void)?
    /// The keyboard comes here after a fact was removed.
    var takesKeys = false
    var tookKeys: () -> Void = {}

    @State private var hovering = false
    @FocusState private var focused: Bool

    var body: some View {
        HStack(spacing: 0) {
            Text((isOpen ? "− " : press != nil ? "+ " : "  ") + title)
                .foregroundStyle(isOpen || hovering ? Theme.ink : Theme.muted)
                .frame(maxWidth: .infinity, alignment: .leading)

            // The quota as the bars of the window: a division a place, the filled ones bright.
            TickBar(ticks: (0..<quota).map { $0 < count }, tone: Theme.ink, thickness: Theme.barThin)
                .frame(width: 120, height: Theme.barThin)
            Text("\(count)/\(quota)")
                .foregroundStyle(Theme.quietText)
                .frame(width: 56, alignment: .trailing)
        }
        .font(Theme.mono(Theme.textSmall))
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 && press != nil }
        .onTapGesture { press?() }
        .focusable(press != nil)
        .focused($focused)
        .focusEffectDisabled()
        .onChange(of: takesKeys, initial: true) { _, takes in
            guard takes else { return }
            focused = true
            DispatchQueue.main.async(execute: tookKeys)
        }
        .onKeyPress(keys: [.space, .return], phases: .down) { _ in
            guard let press else { return .ignored }
            press()
            return .handled
        }
        .focusRing(focused)
        .padding(.vertical, Theme.space6)
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("\(title), \(count)/\(quota)")
        .accessibilityAddTraits(press == nil ? [] : .isButton)
        .accessibilityAction(.default) { press?() }
    }
}

/// A fact, and at its right what a person may do to it: words, seen while the mouse or the keyboard is
/// on the fact.
private struct FactRow: View {
    let shown: MemoryPageFact
    let model: MemoryBlockModel
    /// The keyboard comes to the word «remove» after a question.
    let takesKeys: Bool
    let askRemove: () -> Void

    @State private var hovering = false
    /// The word the keyboard is on.
    @State private var focused: String?

    var body: some View {
        let fact = shown.fact
        PageLine {
            VStack(alignment: .leading, spacing: 0) {
                Control.rowHint(fact.text)
                if !fact.meaning.isEmpty { QuietHint(fact.meaning) }
                if !fact.keys.isEmpty { QuietHint(Strings.format(Strings.memoryKeys, fact.keys.joined(separator: ", "))) }
                if !shown.marks.isEmpty { QuietHint(shown.marks) }

                // A word and a colour: never the colour alone (DESIGN.md).
                if shown.tooLong {
                    QuietHint(Strings.format(Strings.memoryTooLong, shown.length, MemoryRules.maxLength), tone: Theme.caution)
                        .padding(.top, Theme.space4)
                }
            }
        } pairs: {
            HStack(spacing: Theme.space14) {
                if fact.longTerm {
                    action(fact.pinned ? Strings.memoryUnpin : Strings.memoryPin) { model.pin(fact) }
                } else {
                    action(Strings.memorySave) { model.save(fact) }
                }
                action(Strings.memoryEdit) { model.startEditing(fact) }
                action(Strings.memoryRemove, takesKeys: takesKeys, askRemove)
            }
            .opacity(hovering || focused != nil ? 1 : 0)
        }
        .padding(.vertical, Theme.space6)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
    }

    private func action(_ name: String, takesKeys: Bool = false, _ press: @escaping () -> Void) -> some View {
        TextStop(words: name.lowercased(), tone: Theme.muted, lit: Theme.ink, takesKeys: takesKeys, tookKeys: { model.focusFact = nil }, onFocus: { on in
            if on { focused = name } else if focused == name { focused = nil }
        }, press: press)
    }
}

/// Two fields, the count and the pairs «Enter save · Esc cancel», as every page of the settings
/// (D-558), which answer in the fields too. Save is closed while there is no text or the count is over
/// the limit, so the person never types into a refusal.
private struct MemoryForm: View {
    private enum Field {
        case text
        case meaning
    }

    /// The fact being edited, or nil for a new one. Its keys count against the limit too.
    let editing: MemoryFact?
    var canSave = true
    /// Why nothing can be saved, over the count.
    let problem: String?
    let typed: (String, String) -> Void
    let save: (String, String) -> Void
    let cancel: () -> Void

    @State private var text: String
    @State private var meaning: String
    @FocusState private var focus: Field?

    init(
        editing: MemoryFact?,
        text: String,
        meaning: String,
        canSave: Bool = true,
        problem: String? = nil,
        typed: @escaping (String, String) -> Void = { _, _ in },
        save: @escaping (String, String) -> Void,
        cancel: @escaping () -> Void
    ) {
        self.editing = editing
        self.canSave = canSave
        self.problem = problem
        self.typed = typed
        self.save = save
        self.cancel = cancel
        _text = State(initialValue: text)
        _meaning = State(initialValue: meaning)
    }

    private var length: Int { MemoryPage.lengthOf(text, meaning, editing) }

    private var fits: Bool { MemoryRules.fits(length) }

    private var hasText: Bool { !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            field($text, Strings.memoryFactPlaceholder, .text)
            field($meaning, Strings.memoryMeaningPlaceholder, .meaning).padding(.top, 6)

            if let problem { QuietHint(problem, tone: Theme.caution).padding(.top, Theme.space4) }

            PageLine {
                QuietHint(Strings.format(Strings.memoryCount, length, MemoryRules.maxLength), tone: fits ? Theme.quietText : Theme.caution)
            } pairs: {
                PagePair(SettingsKeys.saveFact(can: canSave && fits && hasText), inField: true) { save(text, meaning) }
                PagePair(KeyPairs.cancel, inField: true) { cancel() }
            }
            .padding(.top, Theme.space8)
        }
        .onChange(of: text) { typed(text, meaning) }
        .onChange(of: meaning) { typed(text, meaning) }
        .onAppear { focus = .text }
    }

    /// A field that grows with its text, with a grey line that says what goes into it while it
    /// is empty.
    private func field(_ value: Binding<String>, _ placeholder: String, _ which: Field) -> some View {
        TextField("", text: value, prompt: Text(placeholder).foregroundStyle(Theme.quietText), axis: .vertical)
            .textFieldStyle(.plain)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.ink)
            .focused($focus, equals: which)
            .accessibilityLabel(placeholder)
            .padding(.horizontal, 8)
            .padding(.vertical, 5)
            .hairlineFrame(focus == which ? Theme.ink : Theme.hairline)
    }
}
