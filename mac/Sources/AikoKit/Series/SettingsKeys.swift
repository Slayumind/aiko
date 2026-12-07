import Foundation

/// The pairs «key action» of the settings (D-558). Each stands at the right of its block and works
/// while its page is open; the red ones open a question under their block, answered by Enter held
/// for two seconds or Esc in the keys line. Here is which key does what and in which words; the
/// pages only draw and wire them. The twin of SettingsKeys.cs.
public enum SettingsKeys {
    /// The keys line of the settings: Esc closes them. While a question is open: the held answer
    /// in red and Esc.
    public static func line(asking: String?) -> [KeyPair] {
        guard let asking else { return [KeyPair("Esc", Strings.settingsKeysClose)] }
        return [KeyPairs.held("Enter", asking), KeyPairs.cancel]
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
        case .check: KeyPair("U", Strings.settingsKeyCheckUpdates)
        case .install: KeyPair("U", Strings.format(Strings.settingsKeyInstall, newer), tone: .ready)
        case .restart: KeyPair("U", Strings.settingsKeyRestartAiko, tone: .ready)
        case .openDownloadPage: KeyPair("U", Strings.settingsKeyDownloadPage)
        case .none: nil
        }
    }

    /// Checking the line of the limits; once a folder is found without it, the same key puts it back.
    public static func access(offeringToAdd: Bool) -> KeyPair {
        KeyPair("L", offeringToAdd ? Strings.settingsKeySetUpAccess : Strings.settingsKeyCheckAccess)
    }

    public static var copyDiagnostics: KeyPair { KeyPair("C", Strings.settingsKeyCopy) }

    public static var startOver: KeyPair { KeyPair("R", Strings.settingsKeyStartOver, tone: .danger) }

    public static var removeAiko: KeyPair { KeyPair("Del", Strings.settingsKeyRemoveAiko, tone: .danger) }

    public static var quit: KeyPair { KeyPair("Q", Strings.settingsKeyQuit) }

    // ---- an environment ----

    public static func signIn(signedIn: Bool) -> KeyPair {
        KeyPair("L", signedIn ? Strings.settingsKeySignInAgain : Strings.settingsKeySignIn)
    }

    public static var addFolder: KeyPair { KeyPair("A", Strings.settingsKeyAddFolder) }

    /// Unbinding the chosen folder: red, it asks first.
    public static var unbind: KeyPair { KeyPair("Del", Strings.settingsKeyUnbind, tone: .danger) }

    public static var setUpCommands: KeyPair { KeyPair("S", Strings.settingsKeySetUpCommands) }

    /// The command after a rename of the environment, offered once.
    public static func rename(_ command: String) -> KeyPair {
        KeyPair("N", Strings.format(Strings.settingsKeyRename, command))
    }

    /// Closed until a copy is chosen in the list.
    public static func restore(picked: Bool) -> KeyPair {
        KeyPair("R", Strings.settingsKeyRestore, tone: picked ? .normal : .closed)
    }

    public static var removeEnvironment: KeyPair {
        KeyPair("Shift+Del", Strings.settingsKeyRemoveEnvironment, tone: .danger)
    }

    // ---- the window ----

    /// The one action of the voice model: stop a download, remove a model that is here, or download.
    public static func model(downloading: Bool, ready: Bool) -> KeyPair {
        if downloading { return KeyPair("M", Strings.settingsKeyStopModel) }
        if ready { return KeyPair("M", Strings.settingsKeyRemoveModel, tone: .danger) }
        return KeyPair("M", Strings.settingsKeyDownloadModel)
    }

    /// The OpenAI key: saved from the field, or removed once it is stored.
    public static func openAiKey(stored: Bool) -> KeyPair {
        stored ? KeyPair("K", Strings.settingsKeyRemoveKey, tone: .danger) : KeyPair("K", Strings.settingsKeySaveKey)
    }

    // ---- the personality ----

    public static var addFact: KeyPair { KeyPair("A", Strings.settingsKeyAddFact) }

    public static var openMemoryFile: KeyPair { KeyPair("O", Strings.settingsKeyOpenFile) }

    public static var eraseMemory: KeyPair { KeyPair("Del", Strings.settingsKeyErase, tone: .danger) }

    // ---- privacy ----

    /// Resetting the ID of the day means nothing while no statistics are sent.
    public static func resetId(sending: Bool) -> KeyPair {
        KeyPair("I", Strings.settingsKeyResetId, tone: sending ? .normal : .closed)
    }

    public static var openPrivacy: KeyPair { KeyPair("P", Strings.settingsKeyOpenPrivacy) }
}
