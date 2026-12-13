import AikoKit
import Foundation

/// What Aiko does on its way out.
///
/// The promise on the first run was that removing Aiko puts everything back, and this is where that
/// promise is kept. macOS has no uninstaller to keep it for us: dragging an app to the Bin leaves
/// the folders, the login item and the line in the shell profile behind, so Aiko does that work
/// itself while it is still running. Nothing here asks anything: the person already answered.
///
/// Two answers are carried in: whether the memory and the Office stay. Only the settings page removes Aiko here,
/// so there is always somebody to ask; Windows also has a hook with no window, and keeps it there.
///
/// The twin of Uninstall.cs, which the Windows installer calls instead.
enum Uninstall {
    /// How long Claude Code is given to forget the plugins. The person is watching a window, and
    /// the record of a plugin that no longer loads is a small thing to leave behind. The same
    /// twenty seconds the Windows uninstaller allows (D-205).
    private static let pluginBudget: TimeInterval = 20

    /// What is left for the person to do, if anything.
    enum Outcome: Sendable, Equatable {
        /// Everything is gone, the app is in the Bin.
        case done

        /// Everything is gone but the app itself: it lives somewhere Aiko cannot move it from.
        case appStays
    }

    /// Whether Aiko can put its own bundle in the Bin. Checked before the person says yes, so the
    /// window can say up front that the app will have to be dragged by hand.
    ///
    /// Two cases say no: a bundle in a folder this user cannot write to, and a copy opened straight
    /// from a disk image or the Downloads folder, which macOS runs from a read-only place of its
    /// own (App Translocation).
    static var canBinTheApp: Bool {
        if ApartHome.on { return false }
        let bundle = Bundle.main.bundleURL.path
        if bundle.contains("/AppTranslocation/") { return false }

        let manager = FileManager.default
        let parent = (bundle as NSString).deletingLastPathComponent
        return manager.isWritableFile(atPath: bundle) && manager.isWritableFile(atPath: parent)
    }

    /// Takes everything back, in the one order that leaves nothing half done: first what belongs to
    /// Claude Code, then what Aiko put outside itself, then Aiko's own files, and the app last.
    ///
    /// Runs off the window's thread: Claude Code may take seconds to answer.
    static func everything(keepMemory: Bool, keepOffice: Bool) -> Outcome {
        let deadline = Date().addingTimeInterval(pluginBudget)

        // Read before Aiko's folders go: the file that names the Office folders is in one of them.
        let offices = UninstallPlan.keepsOffice(keepOffice) ? [] : officeFolders()
        let folders = claudeFoldersAikoMayHaveTouched()

        // Somebody else's file first, while everything Aiko needs is still in place: the status
        // line and the session hook point at a bridge that is about to disappear.
        for folder in folders {
            _ = ClaudeSettingsFile.removeAiko(folder)
        }

        // Before the marketplace folder goes with the rest: Claude Code reads it while it forgets
        // the plugins.
        PluginSync.removeNow(folders, "uninstall", deadline: deadline)

        // The block in the profile and the folder it points at, together. The copy of the profile
        // stays: it is the person's own file (ZshProfile.backupSuffix).
        CommandFolder.remove()

        // Before the bundle moves: macOS knows the login item by where the app is now.
        LoginItem.set(false)

        // The OpenAI key of voice input is not in a folder of Aiko: the Keychain keeps it (D-313).
        // The model is in the local folder and goes with it; its download was stopped before this.
        VoiceKey.remove()

        let outcome = binTheApp() ? Outcome.done : .appStays

        // The last line: after this nothing is written, as writing would make the folders again.
        Log.write("uninstall: \(folders.count) Claude Code folders put back, "
            + "app \(outcome == .done ? "in the Bin" : "left in place")")
        Store.markRemoved()
        removeOwnFolders(
            keepMemory: UninstallPlan.keepsMemory(keepMemory, worthKeeping: memoryIsWorthKeeping))

        // The Offices the person chose to let go (D-601). The list comes from the plan only, so
        // nothing outside ~/Aiko/office-* is on it.
        for folder in offices {
            try? FileManager.default.removeItem(atPath: folder)
        }

        return outcome
    }

    /// The Office folders Aiko made that are on this disk now: what «Сохранить Офис» is about.
    static func officeFolders() -> [String] {
        UninstallPlan.officeFoldersToDelete(Store.environments(), .macOS, Store.home)
            .filter { FileManager.default.fileExists(atPath: $0) }
    }

    /// Whether there is a memory to keep, for the window to offer the choice and for the removal.
    ///
    /// A file that is there and cannot be opened counts as worth keeping: not knowing what is in
    /// it is no reason to delete it.
    static var memoryIsWorthKeeping: Bool {
        let path = Store.folders.memoryFile
        guard FileManager.default.fileExists(atPath: path) else { return false }
        guard let data = try? Data(contentsOf: URL(fileURLWithPath: path)) else { return true }
        return UninstallPlan.memoryWorthKeeping(String(decoding: data, as: UTF8.self))
    }

    /// Every folder Aiko knows about, and then every Claude Code folder in the home directory.
    ///
    /// The settings may be gone or may never have listed a folder the person added by hand, and a
    /// status line pointing at a program that no longer exists would break their prompt.
    private static func claudeFoldersAikoMayHaveTouched() -> [String] {
        var folders: [String] = []

        func add(_ folder: String) {
            if !folders.contains(where: { RealClaude.sameFolder($0, folder) }) {
                folders.append(folder)
            }
        }

        for folder in Store.environments().environments.flatMap(\.configDirectories) {
            add(folder)
        }

        for folder in ClaudeFolders.find() {
            add(folder.fullPath)
        }

        return folders
    }

    /// Only Aiko's own two folders, and only through the guards that say which they are. A folder
    /// that keeps a file is emptied around it, one thing at a time, and the plan is asked about
    /// each: the file that stays is refused there. The other folder goes whole.
    private static func removeOwnFolders(keepMemory: Bool) {
        let manager = FileManager.default
        let own = Store.folders

        for folder in UninstallPlan.foldersToDelete(own) {
            if UninstallPlan.keepsSomethingIn(own, folder, keepMemory: keepMemory) {
                for name in (try? manager.contentsOfDirectory(atPath: folder)) ?? [] {
                    let path = (folder as NSString).appendingPathComponent(name)
                    if UninstallPlan.mayDeleteInside(own, path, keepMemory: keepMemory) {
                        try? manager.removeItem(atPath: path)
                    }
                }
            } else if UninstallPlan.mayDelete(own, folder, keepMemory: keepMemory) {
                try? manager.removeItem(atPath: folder)
            }
        }
    }

    /// The app moves itself to the Bin. A running program survives that: its files are already
    /// open. If the Bin refuses, the app stays where it is and the page says so — deleting a
    /// program outright, with no way back, is not something Aiko does on somebody's behalf.
    private static func binTheApp() -> Bool {
        guard canBinTheApp else { return false }

        do {
            try FileManager.default.trashItem(at: Bundle.main.bundleURL, resultingItemURL: nil)
            return true
        } catch {
            return false
        }
    }
}
