using System.Globalization;

namespace Aiko.Core.Series;

/// The pairs «key action» of the settings (D-558). Each stands at the right of its block and works
/// while its page is open; the red ones open a question under their block, answered by Space held
/// half a second or Esc in the keys line (D-589). Here is which key does what and in which words; the
/// pages only draw and wire them.
public static class SettingsKeys
{
    /// The keys line of the settings: Esc closes them. While a question is open: the held answer
    /// in red and Esc. While something of the page can be cancelled, Esc does that first.
    public static IReadOnlyList<KeyPair> Line(string? asking, bool canCancel = false) =>
        asking is null && canCancel ? [KeyPairs.Cancel]
            : asking is null
            ? [new KeyPair(InputMap.Key(InputAction.Back), Strings.SettingsKeysClose)]
            : [KeyPairs.Held(asking), KeyPairs.Cancel];

    /// The caption of a question: the held verb with a capital letter, «Начать заново».
    public static string Caption(string verb) =>
        verb.Length == 0 ? verb : char.ToUpper(verb[0], CultureInfo.CurrentCulture) + verb[1..];

    // ---- General ----

    /// The one action of the update line, the next step from where it stands. None while Aiko is
    /// busy asking or downloading.
    public static KeyPair? Update(UpdateAction action, string newer) => action switch
    {
        UpdateAction.Check => new(InputMap.Key(InputAction.Update), Strings.SettingsKeyCheckUpdates),
        UpdateAction.Install => new(InputMap.Key(InputAction.Update), Format(Strings.SettingsKeyInstall, newer), KeyTone.Ready),
        UpdateAction.Restart => new(InputMap.Key(InputAction.Update), Strings.SettingsKeyRestartAiko, KeyTone.Ready),
        UpdateAction.OpenDownloadPage => new(InputMap.Key(InputAction.Update), Strings.SettingsKeyDownloadPage),
        _ => null,
    };

    /// Checking the line of the limits; once a folder is found without it, the same key puts it back.
    public static KeyPair Access(bool offeringToAdd) =>
        new(InputMap.Key(InputAction.Access), offeringToAdd ? Strings.SettingsKeySetUpAccess : Strings.SettingsKeyCheckAccess);

    public static KeyPair CopyDiagnostics => new(InputMap.Key(InputAction.CopyDiagnostics), Strings.SettingsKeyCopy);

    public static KeyPair StartOver => new(InputMap.Key(InputAction.StartOver), Strings.SettingsKeyStartOver, KeyTone.Danger);

    public static KeyPair RemoveAiko => new(InputMap.Key(InputAction.Delete), Strings.SettingsKeyRemoveAiko, KeyTone.Danger);

    public static KeyPair Quit => new(InputMap.Key(InputAction.Quit), Strings.SettingsKeyQuit);

    // ---- an environment ----

    public static KeyPair SignIn(bool signedIn) => new(InputMap.Key(InputAction.SignIn), signedIn ? Strings.SettingsKeySignInAgain : Strings.SettingsKeySignIn);

    /// The account of an agent beside Claude Code: connect, sign in, or sign in again.
    public static KeyPair AgentAccount(string verb) => new(InputMap.Key(InputAction.AgentAccount), verb);

    /// The page of an agent that is not on this computer.
    public static KeyPair HowToInstall => new(InputMap.Key(InputAction.HowToInstall), Strings.TerminalHowToInstall);

    public static KeyPair AddFolder => new(InputMap.Key(InputAction.New), Strings.SettingsKeyAddFolder);

    /// Unbinding the chosen folder: red, it asks first.
    public static KeyPair Unbind => new(InputMap.Key(InputAction.Delete), Strings.SettingsKeyUnbind, KeyTone.Danger);

    public static KeyPair SetUpCommands => new(InputMap.Key(InputAction.SetUpCommands), Strings.SettingsKeySetUpCommands);

    /// The command after a rename of the environment, offered once.
    public static KeyPair Rename(string command) => new(InputMap.Key(InputAction.Rename), Format(Strings.SettingsKeyRename, command));

    /// Closed until a copy is chosen in the list.
    public static KeyPair Restore(bool picked) =>
        new(InputMap.Key(InputAction.Restore), Strings.SettingsKeyRestore, picked ? KeyTone.Normal : KeyTone.Closed);

    /// Del, as every delete (D-567). While a folder is chosen, Del unbinds it and this pair waits.
    public static KeyPair RemoveEnvironment => new(InputMap.Key(InputAction.Delete), Strings.SettingsKeyRemoveEnvironment, KeyTone.Danger);

    // ---- the window ----

    /// The one action of the voice model: stop a download, remove a model that is here with Del, as
    /// every delete (D-660), or download.
    public static KeyPair Model(bool downloading, bool ready) =>
        downloading ? new(InputMap.Key(InputAction.VoiceModel), Strings.SettingsKeyStopModel)
        : ready ? new(InputMap.Key(InputAction.Delete), Strings.SettingsKeyRemoveModel, KeyTone.Danger)
        : new(InputMap.Key(InputAction.VoiceModel), Strings.SettingsKeyDownloadModel);

    /// The OpenAI key: saved from the field, or removed with Del once it is stored.
    public static KeyPair OpenAiKey(bool stored) =>
        stored ? new(InputMap.Key(InputAction.Delete), Strings.SettingsKeyRemoveKey, KeyTone.Danger) : new(InputMap.Key(InputAction.OpenAiKey), Strings.SettingsKeySaveKey);

    // ---- the personality ----

    public static KeyPair AddFact => new(InputMap.Key(InputAction.New), Strings.SettingsKeyAddFact);

    /// Saving a fact that is typed: closed while there is no text or it is too long (D-609).
    public static KeyPair SaveFact(bool can) => new(InputMap.Key(InputAction.Open), Strings.KeysSave, can ? KeyTone.Normal : KeyTone.Closed);

    public static KeyPair OpenMemoryFile => new(InputMap.Key(InputAction.OpenFile), Strings.SettingsKeyOpenFile);

    public static KeyPair EraseMemory => new(InputMap.Key(InputAction.Delete), Strings.SettingsKeyErase, KeyTone.Danger);

    // ---- privacy ----

    /// Resetting the ID of the day means nothing while no statistics are sent.
    public static KeyPair ResetId(bool sending) =>
        new(InputMap.Key(InputAction.ResetId), Strings.SettingsKeyResetId, sending ? KeyTone.Normal : KeyTone.Closed);

    public static KeyPair OpenPrivacy => new(InputMap.Key(InputAction.OpenPrivacy), Strings.SettingsKeyOpenPrivacy);

    private static string Format(string format, string value) => string.Format(CultureInfo.InvariantCulture, format, value);
}
