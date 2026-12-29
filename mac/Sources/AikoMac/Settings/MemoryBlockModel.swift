import AikoKit
import AppKit
import Foundation

/// What the memory block is showing right now, and every click on it. The twin of the fields and
/// the "changes" part of MemoryBlock.cs.
///
/// What a click does to the memory is decided in AikoKit.MemoryHand and written by MemoryStore.
/// This class only remembers which rows are open and which form is on screen.
@MainActor
final class MemoryBlockModel: ObservableObject {
    @Published private(set) var memory = MemoryStore.load()
    @Published private(set) var open: Set<OpenRow> = []

    /// A category of one of the two shelves.
    struct OpenRow: Hashable {
        let longTerm: Bool
        let category: MemoryCategory
    }

    /// The fact shown as two fields instead of two lines.
    @Published private(set) var editing: String?

    /// The fact whose question stands in the place of its row.
    @Published private(set) var removing: String?

    /// Where the keyboard goes after the question: a fact, on its word «remove», or a category.
    @Published var focusFact: String?
    @Published var focusRow: OpenRow?

    /// The category of the fact being typed in, or nil when the form is closed.
    @Published private(set) var adding: MemoryCategory?

    /// What is typed in the form of a new fact: it stays when another category is picked.
    @Published var draft = (text: "", meaning: "")

    /// A snapshot asks for the question before erasing.
    private(set) var erasingForCheck = false

    /// What went wrong with the last click, in the person's words. Shown once, above the buttons.
    @Published private(set) var problem: String?

    init() {
        tryState()
    }

    var page: MemoryPage { MemoryPage.from(memory) }

    /// A door for snapshots: AIKO_TRY_MEMORY=open, edit, add or erase draws the block in that
    /// state, so every state of the mockup can be looked at without clicking.
    private func tryState() {
        guard let state = ProcessInfo.processInfo.environment["AIKO_TRY_MEMORY"], !state.isEmpty else {
            return
        }

        open = Set([true, false].flatMap { shelf in
            MemoryRules.categories.map { OpenRow(longTerm: shelf, category: $0) }
        })
        editing = state == "edit" ? memory.inCategory(.work).first?.id : nil
        adding = state == "add" ? .work : nil
        erasingForCheck = state == "erase"
        if state == "add" || state == "erase" {
            open = []
        }
    }

    /// The model may have saved a fact since the page was built.
    func reload() {
        memory = MemoryStore.load()
    }

    // ---- what the block shows, with nothing written ----

    func isOpen(_ shelf: MemoryShelf, _ section: MemoryPageSection) -> Bool {
        open.contains(OpenRow(longTerm: shelf.longTerm, category: section.category))
    }

    func toggle(_ shelf: MemoryShelf, _ section: MemoryPageSection) {
        let row = OpenRow(longTerm: shelf.longTerm, category: section.category)
        show {
            if open.remove(row) == nil {
                open.insert(row)
            }
        }
    }

    /// The form opens on "How to work with me": that is what people most often tell by hand. What
    /// they tell goes to the long-term shelf.
    func startAdding() {
        let withRoom = page.longTerm.sections.filter { !$0.full }.map(\.category)
        show { adding = withRoom.contains(.work) ? .work : (withRoom.first ?? .work) }
    }

    func pick(_ category: MemoryCategory) {
        show { adding = category }
    }

    func stopAdding() {
        show {
            adding = nil
            draft = ("", "")
        }
    }

    func startEditing(_ fact: MemoryFact) {
        show { editing = fact.id }
    }

    func stopEditing() {
        show { editing = nil }
    }

    private func show(_ change: () -> Void) {
        problem = nil
        change()
    }

    // ---- changes of the memory itself ----

    func add(_ text: String, _ meaning: String) {
        guard let category = adding else { return }

        apply({ MemoryHand.add($0, category, text, meaning, Self.today()) }, then: {
            adding = nil
            draft = ("", "")
            open.insert(OpenRow(longTerm: true, category: category))
        })
    }

    func edit(_ fact: MemoryFact, _ text: String, _ meaning: String) {
        apply({ MemoryHand.edit($0, fact.id, text, meaning) })
    }

    func save(_ fact: MemoryFact) {
        apply({ MemoryHand.save($0, fact.id) })
    }

    func pin(_ fact: MemoryFact) {
        apply({ MemoryHand.pin($0, fact.id, !fact.pinned) })
    }

    func askRemove(_ fact: MemoryFact) {
        show { removing = fact.id }
    }

    /// Esc, or another page: the fact is a row again, and the keyboard is back on its word.
    func keepAsked() {
        guard let id = removing else { return }
        removing = nil
        focusFact = id
    }

    /// The hold ended. The keyboard goes to the fact beside the one that went, or to the category; a
    /// fact that could not be removed keeps it.
    func removeAsked() {
        guard let id = removing else { return }
        let place = page.shelves.lazy.flatMap { shelf in shelf.sections.map { (shelf, $0) } }
            .first { $0.1.facts.contains { $0.fact.id == id } }
        let facts = place?.1.facts.map(\.fact.id) ?? []
        let at = facts.firstIndex(of: id) ?? 0
        let beside = at + 1 < facts.count ? facts[at + 1] : at > 0 ? facts[at - 1] : nil

        removing = nil
        apply({ MemoryHand.remove($0, id) })
        if memory.facts.contains(where: { $0.id == id }) {
            focusFact = id
        } else if let beside {
            focusFact = beside
        } else {
            focusRow = firstStop(place.map { OpenRow(longTerm: $0.0.longTerm, category: $0.1.category) })
        }
    }

    /// A category with nothing left in it is no stop: the keyboard goes to the first one of the list.
    private func firstStop(_ wanted: OpenRow?) -> OpenRow? {
        let stops = page.shelves.flatMap { shelf in
            shelf.sections.filter { $0.count > 0 || (shelf.longTerm && $0.category == .you) }
                .map { OpenRow(longTerm: shelf.longTerm, category: $0.category) }
        }
        return stops.first { $0 == wanted } ?? stops.first
    }

    func eraseAll() {
        apply(MemoryHand.eraseAll, then: { open = [] })
    }

    /// The file is read again under the lock, so a fact the model saved a moment ago is not lost,
    /// and then the block is drawn from what was written.
    private func apply(_ change: (MemoryFile) -> MemoryHandEdit, then: () -> Void = {}) {
        guard let edit = MemoryStore.change(change) else {
            problem = Strings.memoryWriteFailed
            return
        }

        problem = edit.outcome == .full ? Strings.memoryFull : nil
        memory = edit.memory

        switch edit.outcome {
        case .done, .nothingToDo, .noFact:
            editing = nil
            then()
        case .empty, .tooLong, .full:
            break
        }
    }

    /// A memory that was never written gets an empty file first, so there is something to open.
    func openFile() {
        guard MemoryStore.ensureFile() else {
            show { problem = Strings.memoryWriteFailed }
            return
        }

        if !NSWorkspace.shared.open(URL(fileURLWithPath: MemoryStore.path)) {
            Log.write("memory: the file could not be opened")
        }
    }

    /// The day on the clock of this Mac, as the bridge writes it.
    private static func today() -> DateOnly {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = .current
        let day = calendar.dateComponents([.year, .month, .day], from: Date())
        return DateOnly(day.year ?? 1, day.month ?? 1, day.day ?? 1)
    }
}
