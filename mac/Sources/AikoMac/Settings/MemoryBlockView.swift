import AikoKit
import SwiftUI

/// The memory on the Personality page (D-278): four categories with their quotas, each opening
/// into its facts, and everything a person may do to a fact by hand.
///
/// What to show is decided in AikoKit.MemoryPage and what a click does in AikoKit.MemoryHand.
/// This view only draws; MemoryBlockModel remembers what is open. The twin of MemoryBlock.cs.
struct MemoryBlockView: View {
    @EnvironmentObject private var keys: PageKeys
    @StateObject private var model = MemoryBlockModel()
    @StateObject private var erase = SettingsQuestion(Strings.settingsKeyEraseMemory)

    /// Facts and forms stand a step to the right of the category they belong to.
    private static let indent: CGFloat = 14

    var body: some View {
        let page = model.page

        VStack(alignment: .leading, spacing: 0) {
            Control.sectionLabel(Strings.format(Strings.sectionRemembers, page.count, page.capacity)).padding(.bottom, 8)
            sections(page)

            if page.tooLong > 0 {
                warning(Strings.format(Strings.memoryTooLongNote, MemoryRules.maxLength))
            }
            if page.setAside > 0 {
                warning(Strings.format(Strings.memoryAsideNote, page.setAside))
            }
            if let problem = model.problem {
                warning(problem)
            }

            foot(page)
            Control.rowHint(Strings.aikoOnWhat).padding(.top, 6)
            QuestionStrip(question: erase, words: Strings.memoryEraseAsk, names: ["\(page.count)"]) { model.eraseAll() }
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

    private func sections(_ page: MemoryPage) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            if let category = model.adding {
                addForm(page, category)
            }

            ForEach(Array(page.sections.enumerated()), id: \.offset) { at, section in
                quotaRow(section)
                    .overlay(alignment: .top) {
                        if at > 0 || model.adding != nil { Control.hairline() }
                    }

                if model.open.contains(section.category) {
                    ForEach(section.facts, id: \.fact.id) { shown in
                        indented {
                            if shown.fact.id == model.editing {
                                editForm(shown.fact)
                            } else {
                                factRow(shown)
                            }
                        }
                    }

                    if section.category == .you {
                        indented {
                            Control.rowHint(Strings.memoryYouNote)
                                .padding(.vertical, 10)
                                .padding(.trailing, 12)
                        }
                    }
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Theme.background)
        .overlay(
            Rectangle()
                .strokeBorder(Theme.hairline, lineWidth: Theme.iconLine))
    }

    /// A row under a category: the row and the line above it both start a step to the right.
    private func indented<Row: View>(@ViewBuilder _ row: () -> Row) -> some View {
        row()
            .frame(maxWidth: .infinity, alignment: .leading)
            .overlay(alignment: .top) { Control.hairline() }
            .padding(.leading, Self.indent)
    }

    /// The name, a thin bar and the count. The whole row opens and closes its facts.
    @ViewBuilder
    private func quotaRow(_ section: MemoryPageSection) -> some View {
        let title = Self.title(section.category)
        let count = "\(section.count)/\(section.quota)"
        let row = HStack(spacing: 0) {
            Text(title)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.ink)
                .frame(maxWidth: .infinity, alignment: .leading)

            // The quota as the bars of the window: a division a place, the filled ones bright.
            TickBar(ticks: (0..<section.quota).map { $0 < section.count }, tone: Theme.muted, thickness: Theme.barThin)
            .frame(width: 112, height: Theme.barThin)

            Text(count)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Lit(Theme.muted))
                .frame(width: 48, alignment: .trailing)
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 10)
        .contentShape(Rectangle())

        // An empty category has nothing to open. "You" opens anyway: its note lives inside.
        if section.count > 0 || section.category == .you {
            Button(action: { model.toggle(section.category) }) { row }
                .buttonStyle(.plain)
                .accessibilityLabel("\(title), \(count)")
        } else {
            row
        }
    }

    private func factRow(_ shown: MemoryPageFact) -> some View {
        let fact = shown.fact

        return HStack(alignment: .top, spacing: 0) {
            VStack(alignment: .leading, spacing: 0) {
                Text(fact.text)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.ink)
                    .fixedSize(horizontal: false, vertical: true)

                if !fact.meaning.isEmpty {
                    Control.rowHint(fact.meaning).padding(.top, 2)
                }

                if !fact.keys.isEmpty {
                    Flow(gap: 8) {
                        ForEach(Array(fact.keys.enumerated()), id: \.offset) { _, key in
                            Chip(text: key)
                        }
                    }
                    .padding(.top, 5)
                }

                // A word and a colour: never the colour alone (DESIGN.md).
                if shown.tooLong {
                    Text(Strings.format(Strings.memoryTooLong, shown.length, MemoryRules.maxLength))
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(Theme.caution)
                        .padding(.top, 4)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.vertical, 10)
            .padding(.trailing, 8)

            HStack(spacing: 0) {
                // A closed lock is a pinned fact, an open one is the rest (D-278).
                OfficeAction(
                    icon: fact.pinned ? "lock" : "unlock", tip: fact.pinned ? Strings.memoryUnpin : Strings.memoryPin,
                    tone: fact.pinned ? Theme.ink : Theme.muted, size: .row) { model.pin(fact) }
                OfficeAction(icon: "pencil", tip: Strings.memoryEdit, size: .row) { model.startEditing(fact) }
                OfficeAction(icon: "trash", tip: Strings.remove, size: .row) { model.remove(fact) }
            }
            .padding(.top, 7)
            .padding(.trailing, 8)
        }
    }

    // ---- the two forms ----

    private func editForm(_ fact: MemoryFact) -> some View {
        MemoryForm(
            editing: fact,
            save: { text, meaning in model.edit(fact, text, meaning) },
            cancel: { model.stopEditing() })
            .padding(.vertical, 10)
            .padding(.trailing, 12)
    }

    private func addForm(_ page: MemoryPage, _ category: MemoryCategory) -> some View {
        let full = page.sections.first { $0.category == category }?.full ?? false

        return VStack(alignment: .leading, spacing: 0) {
            // The section is a choice among words, «Ты [Работа] Проекты Вкус», as every choice (D-493).
            BracketChoice(words: MemoryRules.categories.map(Self.tab), chosen: MemoryRules.categories.firstIndex(of: category)) { at in
                if let at { model.pick(MemoryRules.categories[at]) }
            }
                .padding(.bottom, 8)

            MemoryForm(
                editing: nil,
                canSave: !full,
                save: { text, meaning in model.add(text, meaning) },
                cancel: { model.stopAdding() })

            if full {
                Control.rowHint(Strings.memoryFull).padding(.top, 6)
            }
        }
        .padding(.leading, 14)
        .padding(.trailing, 12)
        .padding(.vertical, 10)
    }

    // ---- the foot ----

    private func foot(_ page: MemoryPage) -> some View {
        let note = page.empty ? Strings.memoryEmpty
            : model.adding != nil ? Strings.memoryAnyLanguageNote
            : Strings.memoryEnglishNote

        return PageLine {
            Control.rowHint(note)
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
        .padding(.top, 8)
    }

    // ---- small parts ----

    /// A line that asks for attention: a bar on the left, and the words in full colour.
    private func warning(_ text: String) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.ink)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.leading, 12)
            .overlay(alignment: .leading) { Rectangle().fill(Theme.caution).frame(width: 2) }
            .padding(.top, 10)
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
    let save: (String, String) -> Void
    let cancel: () -> Void

    @State private var text: String
    @State private var meaning: String
    @FocusState private var focus: Field?

    init(
        editing: MemoryFact?,
        canSave: Bool = true,
        save: @escaping (String, String) -> Void,
        cancel: @escaping () -> Void
    ) {
        self.editing = editing
        self.canSave = canSave
        self.save = save
        self.cancel = cancel
        _text = State(initialValue: editing?.text ?? "")
        _meaning = State(initialValue: editing?.meaning ?? "")
    }

    private var length: Int { MemoryPage.lengthOf(text, meaning, editing) }

    private var fits: Bool { MemoryRules.fits(length) }

    private var hasText: Bool { !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            field($text, Strings.memoryFactPlaceholder, .text)
            field($meaning, Strings.memoryMeaningPlaceholder, .meaning).padding(.top, 6)

            HStack(spacing: 12) {
                Text(Strings.format(Strings.memoryCount, length, MemoryRules.maxLength))
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(fits ? Theme.muted : Theme.caution)
                Spacer(minLength: 0)
                PagePairs {
                    PagePair(SettingsKeys.saveFact(can: canSave && fits && hasText), inField: true) { save(text, meaning) }
                    PagePair(KeyPairs.cancel, inField: true) { cancel() }
                }
            }
            .padding(.top, 8)
        }
        .onAppear { focus = .text }
    }

    /// A field that grows with its text, with a grey line that says what goes into it while it
    /// is empty.
    private func field(_ value: Binding<String>, _ placeholder: String, _ which: Field) -> some View {
        TextField("", text: value, prompt: Text(placeholder).foregroundStyle(Lit(Theme.muted)), axis: .vertical)
            .textFieldStyle(.plain)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(Theme.ink)
            .focused($focus, equals: which)
            .accessibilityLabel(placeholder)
            .padding(.horizontal, 8)
            .padding(.vertical, 5)
            .hairlineFrame(focus == which ? Theme.muted : Theme.hairline)
    }
}
