using System.Globalization;

namespace Aiko.Core.Series;

/// The pairs «key action» of the settings (D-558). Each stands at the right of its block and works
/// while its page is open; the red ones open a question under their block, answered by Enter held
/// for two seconds or Esc in the keys line. Here is which key does what and in which words; the
/// pages only draw and wire them.
public static class SettingsKeys
{
    /// The keys line of the settings: Esc closes them. While a question is open: the held answer
    /// in red and Esc.
    public static IReadOnlyList<KeyPair> Line(string? asking) =>
        asking is null
            ? [new KeyPair("Esc", Strings.SettingsKeysClose)]
            : [KeyPairs.Held("Enter", asking), KeyPairs.Cancel];

    /// The caption of a question: the held verb with a capital letter, «Начать заново».
    public static string Caption(string verb) =>
        verb.Length == 0 ? verb : char.ToUpper(verb[0], CultureInfo.CurrentCulture) + verb[1..];

    // ---- General ----

    /// The one action of the update line, the next step from where it stands. None while Aiko is
    /// busy asking or downloading.
    public static KeyPair? Update(UpdateAction action, string newer) => action switch
    {
        UpdateAction.Check => new("U", Strings.SettingsKeyCheckUpdates),
        UpdateAction.Install => new("U", Format(Strings.SettingsKeyInstall, newer), KeyTone.Ready),
        UpdateAction.Restart => new("U", Strings.SettingsKeyRestartAiko, KeyTone.Ready),
        UpdateAction.OpenDownloadPage => new("U", Strings.SettingsKeyDownloadPage),
        _ => null,
    };

    /// Checking the line of the limits; once a folder is found without it, the same key puts it back.
    public static KeyPair Access(bool offeringToAdd) =>
        new("L", offeringToAdd ? Strings.SettingsKeySetUpAccess : Strings.SettingsKeyCheckAccess);

    public static KeyPair CopyDiagnostics => new("C", Strings.SettingsKeyCopy);

    public static KeyPair StartOver => new("R", Strings.SettingsKeyStartOver, KeyTone.Danger);

    public static KeyPair RemoveAiko => new("Del", Strings.SettingsKeyRemoveAiko, KeyTone.Danger);

    public static KeyPair Quit => new("Q", Strings.SettingsKeyQuit);

    // ---- an environment ----

    public static KeyPair SignIn(bool signedIn) => new("L", signedIn ? Strings.SettingsKeySignInAgain : Strings.SettingsKeySignIn);

    public static KeyPair AddFolder => new("A", Strings.SettingsKeyAddFolder);

    /// Unbinding the chosen folder: red, it asks first.
    public static KeyPair Unbind => new("Del", Strings.SettingsKeyUnbind, KeyTone.Danger);

    public static KeyPair SetUpCommands => new("S", Strings.SettingsKeySetUpCommands);

    /// The command after a rename of the environment, offered once.
    public static KeyPair Rename(string command) => new("N", Format(Strings.SettingsKeyRename, command));

    /// Closed until a copy is chosen in the list.
    public static KeyPair Restore(bool picked) =>
        new("R", Strings.SettingsKeyRestore, picked ? KeyTone.Normal : KeyTone.Closed);

    public static KeyPair RemoveEnvironment => new("Shift+Del", Strings.SettingsKeyRemoveEnvironment, KeyTone.Danger);

    // ---- the window ----

    /// The one action of the voice model: stop a download, remove a model that is here, or download.
    public static KeyPair Model(bool downloading, bool ready) =>
        downloading ? new("M", Strings.SettingsKeyStopModel)
        : ready ? new("M", Strings.SettingsKeyRemoveModel, KeyTone.Danger)
        : new("M", Strings.SettingsKeyDownloadModel);

    /// The OpenAI key: saved from the field, or removed once it is stored.
    public static KeyPair OpenAiKey(bool stored) =>
        stored ? new("K", Strings.SettingsKeyRemoveKey, KeyTone.Danger) : new("K", Strings.SettingsKeySaveKey);

    // ---- the personality ----

    public static KeyPair AddFact => new("A", Strings.SettingsKeyAddFact);

    public static KeyPair OpenMemoryFile => new("O", Strings.SettingsKeyOpenFile);

    public static KeyPair EraseMemory => new("Del", Strings.SettingsKeyErase, KeyTone.Danger);

    // ---- privacy ----

    /// Resetting the ID of the day means nothing while no statistics are sent.
    public static KeyPair ResetId(bool sending) =>
        new("I", Strings.SettingsKeyResetId, sending ? KeyTone.Normal : KeyTone.Closed);

    public static KeyPair OpenPrivacy => new("P", Strings.SettingsKeyOpenPrivacy);

    private static string Format(string format, string value) => string.Format(CultureInfo.InvariantCulture, format, value);
}
