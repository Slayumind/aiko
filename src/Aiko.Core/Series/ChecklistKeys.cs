using System.Globalization;

namespace Aiko.Core.Series;

/// The checklist of the first run in the language of the series (AIKO-664): a sign for each item
/// and the pairs «key action» in place of buttons. An answer stands at the right of its block, as in
/// the settings (D-558); the keys line under the window steps through the items and, once every item
/// has an answer, finishes.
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

    /// The keys line of the first run: «↑↓ шаг», and «Enter готово» in green on the page that has
    /// every answer.
    public static IReadOnlyList<KeyPair> Line(bool canFinish) =>
        canFinish
            ? [InputMap.Pair(InputAction.Pick, Strings.KeysChecklistStep), InputMap.Pair(InputAction.Open, Verb(Strings.Finish), KeyTone.Ready)]
            : [InputMap.Pair(InputAction.Pick, Strings.KeysChecklistStep)];

    /// The main answer of an item: Enter.
    public static KeyPair Answer(string words) => InputMap.Pair(InputAction.Open, Verb(words));

    /// «Not now», «later», «don't send»: the answer that leaves the item for later.
    public static KeyPair NotNow(string words) => InputMap.Pair(InputAction.Later, Verb(words));

    public static KeyPair CopyCommand => InputMap.Pair(InputAction.Copy, Verb(Strings.InstallCopy));

    /// Signing in, here and on the page of an environment: L.
    public static KeyPair SignIn(string words) => InputMap.Pair(InputAction.SignIn, Verb(words));

    /// The line of the limits, as on the General page: L.
    public static KeyPair AddAccess => InputMap.Pair(InputAction.Access, Verb(Strings.AccessAdd));

    /// The launch commands, as on the page of an environment: T.
    public static KeyPair AddCommands => InputMap.Pair(InputAction.SetUpCommands, Verb(Strings.PathAdd));

    /// A project folder, as on the page of an environment: N.
    public static KeyPair AddFolder => InputMap.Pair(InputAction.New, Verb(Strings.AddProject));

    /// The words of a button as the verb of a pair: a small first letter, the rest as it is
    /// («Добавить в PATH» is «добавить в PATH»).
    public static string Verb(string words) =>
        words.Length == 0 ? words : char.ToLower(words[0], CultureInfo.CurrentCulture) + words[1..];
}
