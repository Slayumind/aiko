import Foundation

/// The checklist of the first run in the language of the series (AIKO-664): a sign for each item
/// and the pairs «key action» in place of buttons. On the first run the answers of the open step
/// stand in the keys line, the main one first and always Enter (D-616); in the settings an answer
/// stands at the right of its block (D-558). Rows: spec/cases/checklist-keys. The twin of
/// ChecklistKeys.cs.
public enum ChecklistKeys {
    /// The sign of an item in the list of steps: done «[x]», open «[ ]», answered «not now» «[-]».
    /// A locked item has no sign: its name stands quiet until the item before it is done.
    public static func signOf(_ state: ItemState) -> StateSign? {
        switch state {
        case .done: return .done
        case .skipped: return .asleep
        case .open: return .open
        case .locked: return nil
        }
    }

    /// The keys line of a step: its answers, the main one first and bright, then ↑↓ and the language.
    /// A step with nothing to answer, or with an answer already in place, goes on with «Enter дальше»:
    /// there is always one key that leads on.
    public static func line(_ answers: [KeyPair]) -> [KeyPair] {
        let enter = InputMap.key(.open)
        let main = answers.first { $0.key == enter } ?? next
        let bright = main.tone == .closed ? main : KeyPair(main.key, main.verb, tone: .ready)
        return [bright] + answers.filter { $0.key != enter }
            + [KeyPair(InputMap.key(.pick), Strings.keysChecklistStep), KeyPair(InputMap.key(.language), Strings.keysLanguage)]
    }

    /// The keys line while a field of the step is typed in: only the keys that still act there. The
    /// letters go into the name, so G, N and O leave the line; → moves the caret, so «later» stays only
    /// while the field is empty. Esc cancels there too. ↑↓ and Enter always lead on: a field is never a
    /// dead end.
    public static func inField(_ line: [KeyPair], empty: Bool) -> [KeyPair] {
        line.filter { pair in
            pair.key == InputMap.key(.open) || pair.key == InputMap.key(.pick) || pair.key == InputMap.key(.back)
                || (empty && pair.key == InputMap.key(.later))
        }
    }

    /// «Enter дальше».
    public static var next: KeyPair { KeyPair(InputMap.key(.open), Strings.keysNext) }

    /// The one action of the last page: the Office when it is on, the work when it is not.
    public static func start(office: Bool) -> KeyPair {
        KeyPair(InputMap.key(.open), office ? Strings.checklistOpenOffice : Strings.checklistStart, tone: .ready)
    }

    /// What stands quiet beside the name of a step: «шаг 8 из 10 · можно пропустить». The first two
    /// have no way around them.
    public static func stepNote(_ item: ChecklistItem) -> String {
        let order = WizardChecklist.order
        return Strings.format(
            item == .install || item == .firstAccount ? Strings.checklistStepNeeded : Strings.checklistStepOptional,
            (order.firstIndex(of: item) ?? 0) + 1, order.count)
    }

    /// The note of the step of the accounts: the one of Claude Code is needed, the others can wait, and
    /// the note names the ones not connected yet.
    public static func accountsNote(claudeSignedIn: Bool, later: [AgentDescription]) -> String {
        guard claudeSignedIn else { return stepNote(.firstAccount) }
        let order = WizardChecklist.order
        let step = (order.firstIndex(of: .firstAccount) ?? 0) + 1
        return later.isEmpty
            ? Strings.format(Strings.checklistStepPlain, step, order.count)
            : Strings.format(Strings.checklistStepAgentLater, step, order.count, later.map(\.name).joined(separator: ", "))
    }

    /// The answer of that step in the list: who is connected, «Claude и Codex».
    public static func accountsStatus(claudeSignedIn: Bool, connected: [AgentDescription]) -> String {
        claudeSignedIn
            ? ([AgentCatalog.claude] + connected).map(\.name).joined(separator: Strings.officeStepAnd)
            : Strings.stateSignInNeeded
    }

    /// The main answer of an item: Enter.
    public static func answer(_ words: String) -> KeyPair { KeyPair(InputMap.key(.open), verb(words)) }

    /// «Not now», «later», «don't send»: the answer that leaves the item for later.
    public static func notNow(_ words: String) -> KeyPair { KeyPair(InputMap.key(.later), verb(words)) }

    public static var copyCommand: KeyPair { KeyPair(InputMap.key(.copy), verb(Strings.installCopy)) }

    /// The official page on installing, for when the command did not work: O.
    public static var installPage: KeyPair { KeyPair(InputMap.key(.openFile), Strings.installPage) }

    /// A project folder, as on the page of an environment: N.
    public static var addFolder: KeyPair { KeyPair(InputMap.key(.new), verb(Strings.addProject)) }

    /// The words of a button as the verb of a pair: a small first letter, the rest as it is
    /// («Добавить в PATH» is «добавить в PATH»).
    public static func verb(_ words: String) -> String {
        words.prefix(1).lowercased() + words.dropFirst()
    }
}
