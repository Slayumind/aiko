import Foundation

/// The pairs «key action» of the settings (D-558). Each stands at the right of its block and works
/// while its page is open; the red ones open a question under their block, answered by Space held
/// half a second or Esc in the keys line (D-589). Here is which key does what and in which words; the
/// pages only draw and wire them. The twin of SettingsKeys.cs.
public enum SettingsKeys {
    /// The keys line of the settings: Esc closes them. While a question is open: the held answer
    /// in red and Esc. While something of the page can be cancelled, Esc does that first.
    public static func line(asking: String?, canCancel: Bool = false) -> [KeyPair] {
        if asking == nil && canCancel { return [KeyPairs.cancel] }
        guard let asking else { return [KeyPair(InputMap.key(.back), Strings.settingsKeysClose)] }
        return [KeyPairs.held(asking), KeyPairs.cancel]
    }

    /// The caption of a question: the held verb with a capital letter, «Начать заново».
    public static func caption(_ verb: String) -> String {
        guard let first = verb.first else { return verb }
        return first.uppercased() + verb.dropFirst()
    }

    // ---- General ----

    /// The one action of the update line, the next step from where it stands. Nil while Aiko is
    /// busy asking or downloading.
    public static func update(_ action: UpdateAction, newer: String) -> KeyPair? {
        switch action {
        case .check: KeyPair(InputMap.key(.update), Strings.settingsKeyCheckUpdates)
        case .install: KeyPair(InputMap.key(.update), Strings.format(Strings.settingsKeyInstall, newer), tone: .ready)
        case .restart: KeyPair(InputMap.key(.update), Strings.settingsKeyRestartAiko, tone: .ready)
        case .openDownloadPage: KeyPair(InputMap.key(.update), Strings.settingsKeyDownloadPage)
        case .none: nil
        }
    }

    /// Checking the line of the limits; once a folder is found without it, the same key puts it back.
    public static func access(offeringToAdd: Bool) -> KeyPair {
        KeyPair(InputMap.key(.access), offeringToAdd ? Strings.settingsKeySetUpAccess : Strings.settingsKeyCheckAccess)
    }

    public static var copyDiagnostics: KeyPair { KeyPair(InputMap.key(.copyDiagnostics), Strings.settingsKeyCopy) }

    public static var startOver: KeyPair { KeyPair(InputMap.key(.startOver), Strings.settingsKeyStartOver, tone: .danger) }

    public static var removeAiko: KeyPair { KeyPair(InputMap.key(.delete), Strings.settingsKeyRemoveAiko, tone: .danger) }

    public static var quit: KeyPair { KeyPair(InputMap.key(.quit), Strings.settingsKeyQuit) }

    // ---- an environment ----

    public static func signIn(signedIn: Bool) -> KeyPair {
        KeyPair(InputMap.key(.signIn), signedIn ? Strings.settingsKeySignInAgain : Strings.settingsKeySignIn)
    }

    /// The account of an agent beside Claude Code: connect, sign in, or sign in again.
    public static func agentAccount(_ verb: String) -> KeyPair { KeyPair(InputMap.key(.agentAccount), verb) }

    /// The page of an agent that is not on this computer.
    public static var howToInstall: KeyPair { KeyPair(InputMap.key(.howToInstall), Strings.terminalHowToInstall) }

    public static var addFolder: KeyPair { KeyPair(InputMap.key(.new), Strings.settingsKeyAddFolder) }

    /// Unbinding the chosen folder: red, it asks first.
    public static var unbind: KeyPair { KeyPair(InputMap.key(.delete), Strings.settingsKeyUnbind, tone: .danger) }

    public static var setUpCommands: KeyPair { KeyPair(InputMap.key(.setUpCommands), Strings.settingsKeySetUpCommands) }

    /// The command after a rename of the environment, offered once.
    public static func rename(_ command: String) -> KeyPair {
        KeyPair(InputMap.key(.rename), Strings.format(Strings.settingsKeyRename, command))
    }

    /// Closed until a copy is chosen in the list.
    public static func restore(picked: Bool) -> KeyPair {
        KeyPair(InputMap.key(.restore), Strings.settingsKeyRestore, tone: picked ? .normal : .closed)
    }

    public static var removeEnvironment: KeyPair {
        KeyPair(InputMap.key(.delete), Strings.settingsKeyRemoveEnvironment, tone: .danger)
    }

    // ---- the window ----

    /// The one action of the voice model: stop a download, remove a model that is here with Del, as
    /// every delete (D-660), or download.
    public static func model(downloading: Bool, ready: Bool) -> KeyPair {
        if downloading { return KeyPair(InputMap.key(.voiceModel), Strings.settingsKeyStopModel) }
        if ready { return KeyPair(InputMap.key(.delete), Strings.settingsKeyRemoveModel, tone: .danger) }
        return KeyPair(InputMap.key(.voiceModel), Strings.settingsKeyDownloadModel)
    }

    /// The OpenAI key: saved from the field, or removed with Del once it is stored.
    public static func openAiKey(stored: Bool) -> KeyPair {
        stored ? KeyPair(InputMap.key(.delete), Strings.settingsKeyRemoveKey, tone: .danger) : KeyPair(InputMap.key(.openAiKey), Strings.settingsKeySaveKey)
    }

    // ---- the personality ----

    public static var addFact: KeyPair { KeyPair(InputMap.key(.new), Strings.settingsKeyAddFact) }

    /// Saving a fact that is typed: closed while there is no text or it is too long (D-609).
    public static func saveFact(can: Bool) -> KeyPair { KeyPair(InputMap.key(.open), Strings.keysSave, tone: can ? .normal : .closed) }

    public static var openMemoryFile: KeyPair { KeyPair(InputMap.key(.openFile), Strings.settingsKeyOpenFile) }

    public static var eraseMemory: KeyPair { KeyPair(InputMap.key(.delete), Strings.settingsKeyErase, tone: .danger) }

    // ---- privacy ----

    /// Resetting the ID of the day means nothing while no statistics are sent.
    public static func resetId(sending: Bool) -> KeyPair {
        KeyPair(InputMap.key(.resetId), Strings.settingsKeyResetId, tone: sending ? .normal : .closed)
    }

    public static var openPrivacy: KeyPair { KeyPair(InputMap.key(.openPrivacy), Strings.settingsKeyOpenPrivacy) }
}
