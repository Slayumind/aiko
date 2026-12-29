using System.Globalization;

namespace Aiko.Core.Series;

/// The checklist of the first run in the language of the series (AIKO-664): a sign for each item
/// and the pairs «key action» in place of buttons. On the first run the answers of the open step
/// stand in the keys line, the main one first and always Enter (D-616); in the settings an answer
/// stands at the right of its block (D-558).
public static class ChecklistKeys
{
    /// The sign of an item in the list of steps: done «[x]», open «[ ]», answered «not now» «[-]».
    /// A locked item has no sign: its name stands quiet until the item before it is done.
    public static StateSign? SignOf(ItemState state) => state switch
    {
        ItemState.Done => StateSign.Done,
        ItemState.Skipped => StateSign.Asleep,
        ItemState.Open => StateSign.Open,
        _ => null,
    };

    /// The keys line of a step: its answers, the main one first and bright, then ↑↓ and the language.
    /// A step with nothing to answer, or with an answer already in place, goes on with «Enter дальше»:
    /// there is always one key that leads on.
    public static IReadOnlyList<KeyPair> Line(IReadOnlyList<KeyPair> answers)
    {
        var enter = InputMap.Key(InputAction.Open);
        var main = answers.FirstOrDefault(answer => answer.Key == enter) ?? Next;
        return
        [
            main.Tone == KeyTone.Closed ? main : main with { Tone = KeyTone.Ready },
            .. answers.Where(answer => answer.Key != enter),
            InputMap.Pair(InputAction.Pick, Strings.KeysChecklistStep),
            InputMap.Pair(InputAction.Language, Strings.KeysLanguage),
        ];
    }

    /// The keys line while a field of the step is typed in: only the keys that still act there. The
    /// letters go into the name, so G, N and O leave the line; → moves the caret, so «later» stays only
    /// while the field is empty. Esc cancels there too. ↑↓ and Enter always lead on: a field is never a
    /// dead end.
    public static IReadOnlyList<KeyPair> InField(IReadOnlyList<KeyPair> line, bool empty) =>
    [
        .. line.Where(pair => pair.Key == InputMap.Key(InputAction.Open)
            || pair.Key == InputMap.Key(InputAction.Pick)
            || pair.Key == InputMap.Key(InputAction.Back)
            || empty && pair.Key == InputMap.Key(InputAction.Later)),
    ];

    /// «Enter дальше».
    public static KeyPair Next => InputMap.Pair(InputAction.Open, Strings.KeysNext);

    /// The one action of the last page: the Office when it is on, the work when it is not.
    public static KeyPair Start(bool office) =>
        InputMap.Pair(InputAction.Open, office ? Strings.ChecklistOpenOffice : Strings.ChecklistStart, KeyTone.Ready);

    /// What stands quiet beside the name of a step: «шаг 8 из 10 · можно пропустить». The first two
    /// have no way around them.
    public static string StepNote(ChecklistItem item) => string.Format(
        CultureInfo.InvariantCulture,
        item is ChecklistItem.Install or ChecklistItem.FirstAccount ? Strings.ChecklistStepNeeded : Strings.ChecklistStepOptional,
        (int)item + 1,
        WizardChecklist.Order.Count);

    /// The note of the step of the accounts: the one of Claude Code is needed, the others can wait, and
    /// the note names the ones not connected yet.
    public static string AccountsNote(bool claudeSignedIn, IReadOnlyList<AgentDescription> later) =>
        !claudeSignedIn ? StepNote(ChecklistItem.FirstAccount)
        : string.Format(
            CultureInfo.InvariantCulture,
            later.Count > 0 ? Strings.ChecklistStepAgentLater : Strings.ChecklistStepPlain,
            (int)ChecklistItem.FirstAccount + 1,
            WizardChecklist.Order.Count,
            string.Join(", ", later.Select(agent => agent.Name)));

    /// The answer of that step in the list: who is connected, «Claude и Codex».
    public static string AccountsStatus(bool claudeSignedIn, IReadOnlyList<AgentDescription> connected) =>
        claudeSignedIn
            ? string.Join(Strings.OfficeStepAnd, connected.Prepend(AgentCatalog.Claude).Select(agent => agent.Name))
            : Strings.StateSignInNeeded;

    /// The main answer of an item: Enter.
    public static KeyPair Answer(string words) => InputMap.Pair(InputAction.Open, Verb(words));

    /// «Not now», «later», «don't send»: the answer that leaves the item for later.
    public static KeyPair NotNow(string words) => InputMap.Pair(InputAction.Later, Verb(words));

    public static KeyPair CopyCommand => InputMap.Pair(InputAction.Copy, Verb(Strings.InstallCopy));

    /// The official page on installing, for when the command did not work: O.
    public static KeyPair InstallPage => InputMap.Pair(InputAction.OpenFile, Strings.InstallPage);

    /// A project folder, as on the page of an environment: N.
    public static KeyPair AddFolder => InputMap.Pair(InputAction.New, Verb(Strings.AddProject));

    /// The words of a button as the verb of a pair: a small first letter, the rest as it is
    /// («Добавить в PATH» is «добавить в PATH»).
    public static string Verb(string words) =>
        words.Length == 0 ? words : char.ToLower(words[0], CultureInfo.CurrentCulture) + words[1..];
}
