import AikoKit
import AppKit

/// A home folder of its own for a check: CFFIXED_USER_HOME points Aiko at a clean folder, as a Mac
/// nobody has used. The login item and the Keychain belong to the whole user and not to the folder, so
/// with such a home Aiko leaves both alone, and its app stays where it is.
enum ApartHome {
    static let on = ProcessInfo.processInfo.environment["CFFIXED_USER_HOME"]?.isEmpty == false

    /// What a check gives the bridge when it runs it as a hook of a session. Without the home of the check the
    /// bridge wrote the events into the real one.
    static func hook(_ session: String) -> [String: String] {
        var environment = [TerminalEvent.sessionVariable: session, "HOME": NSHomeDirectory()]
        environment["CFFIXED_USER_HOME"] = ProcessInfo.processInfo.environment["CFFIXED_USER_HOME"]
        return environment
    }
}

/// The self test doors `--try-first-run` and `--try-remove keep|all|over`: the first run answered to
/// its end with the keys a person presses, Aiko removed, and everything started over. They write for real, so they refuse to start
/// outside a home folder of their own. tools/check-first-run-mac.sh makes the folder and compares the
/// files before and after.
@MainActor
enum FirstRunCheck {
    static func run(_ what: String, _ value: String?, _ shell: AikoShell) {
        guard ApartHome.on else {
            Log.write("self test: \(what) FAIL: it needs a home folder of its own, CFFIXED_USER_HOME")
            NSApp.terminate(nil)
            return
        }
        Task {
            if what == "first-run" { await answer(shell) } else { await remove(value, shell) }
            NSApp.terminate(nil)
        }
    }

    private static func check(_ what: String, _ ok: Bool, _ seen: String = "") {
        Log.write("self test: first run \(ok ? "ok" : "FAIL") \(what)\(ok || seen.isEmpty ? "" : ": \(seen)")")
    }

    private static func press(_ key: String, _ host: TerminalHost, hold: Double = 0.05) async {
        OfficeCheck.press(key, host)
        try? await Task.sleep(for: .seconds(hold))
        OfficeCheck.release(key, host)
        try? await Task.sleep(for: .seconds(0.5))
    }

    // ---- the first run ----

    private static func answer(_ shell: AikoShell) async {
        let host = shell.terminal
        let state = shell.openSettings(at: .checklist)
        try? await Task.sleep(for: .seconds(1.5))
        guard let model = state.checklist else { return check("the checklist is open", false) }
        check("a clean home opens the first run", state.firstRun && model.steps)
        // Claude Code is there and signed in, and Codex is not connected: everybody sees the accounts (D-664).
        check("it starts at the accounts", model.opened == .firstAccount, "\(String(describing: model.opened))")

        let before = Strings.language
        await press(InputMap.key(.language), host)
        check("G changes the language and keeps the step", Strings.language != before && model.opened == .firstAccount)
        await press(InputMap.key(.language), host)
        check("G brings the language back", Strings.language == before)

        await press(InputMap.key(.open), host)
        check("Enter goes on to the second environment with Codex left for later", model.opened == .secondEnvironment, "\(String(describing: model.opened))")
        await press(InputMap.key(.later), host)
        check("→ leaves the second environment for later", model.secondSkipped && model.opened == .access)
        for item in [ChecklistItem.access, .commands, .meetAiko, .office] {
            check("\(item) is the next step", model.opened == item, "\(String(describing: model.opened))")
            await press(InputMap.key(.open), host)
        }
        check("nothing is written before the last page", !Store.environments().hasEnvironments)
        check("privacy is the next step", model.opened == .privacy)
        await press(InputMap.key(.later), host)
        if model.opened != nil { await press(InputMap.key(.open), host) }
        check("the last page has the one action left", model.opened == nil && model.canFinish)

        await press(InputMap.key(.open), host)
        try? await Task.sleep(for: .seconds(2))
        check("the settings are closed", !host.settingsOpenForCheck)
        check("the window opens on the Plan with the note", host.office?.place.page == .plan && host.office?.notice?.isEmpty == false,
              "\(host.office?.notice ?? "no note")")

        let written = Store.environments()
        check("one environment with its Office and Aiko on",
              written.environments.count == 1 && written.environments[0].officeFolder != nil && written.environments[0].persona)
        let app = Store.settings()
        check("statistics stay off and the question is answered", !app.sendStats && app.privacyAsked)
        await rename(shell, written)
        // The plugins are installed on a second thread; the next start of the check finds them there.
        try? await Task.sleep(for: .seconds(4))
    }

    /// A renamed environment takes its sessions and the window with it.
    private static func rename(_ shell: AikoShell, _ written: EnvironmentSettings) async {
        guard let first = written.environments.first else { return }
        let host = shell.terminal
        let sessions = host.sessions
        host.sessions = sessions.add(
            id: "check", environment: first.name, folder: Store.home, name: "check", now: 0, kind: .shell)
        host.model = host.model.toEnvironment(first.name, host.sessions)
        let state = shell.openSettings(at: .environment(first.configDirectories[0]))
        try? await Task.sleep(for: .seconds(1))
        state.typedName = "Renamed"
        state.commitName()
        check("a renamed environment keeps its sessions", host.sessions.find("check")?.environment == "Renamed")
        check("the window stays on it", host.model.environment == "Renamed", host.model.environment)
        check("the new name is in the file of the sessions", Store.terminal().find("check")?.environment == "Renamed")
        host.sessions = sessions
        host.save()
    }

    // ---- removing Aiko ----

    /// keep: through the page, as a person does it, with the boxes as they stand. all: the same work
    /// with both boxes off. over: «start over» instead, which keeps Aiko.
    private static func remove(_ value: String?, _ shell: AikoShell) async {
        guard value != "all" else {
            let outcome = Uninstall.everything(keepMemory: false, keepOffice: false)
            print("self test: removed everything, the app stays: \(outcome == .appStays)")
            return
        }
        let host = shell.terminal
        let state = shell.openSettings(at: .general)
        try? await Task.sleep(for: .seconds(1.5))
        await press(InputMap.key(.startOver), host)
        check("Z asks before starting over", state.keys.asking?.verb == Strings.settingsKeyStartOver)
        if value == "over" {
            await press(InputMap.key(.hold), host, hold: 0.8)
            try? await Task.sleep(for: .seconds(2))
            check("no environment is left, and the checklist is open again",
                  !Store.environments().hasEnvironments && state.page == .checklist && host.settingsOpenForCheck)
            return
        }
        await press(InputMap.key(.back), host)
        check("Esc keeps everything", state.keys.asking == nil && Store.environments().hasEnvironments)
        await press(InputMap.key(.delete), host)
        check("Del asks before removing Aiko", state.keys.asking?.verb == Strings.settingsKeyRemoveAiko)
        await press(InputMap.key(.hold), host, hold: 0.2)
        check("a short press removes nothing", !state.deleting && state.keys.asking != nil)
        await press(InputMap.key(.hold), host, hold: 0.8)
        // Aiko quits by itself when it is done; this only keeps the check from waiting for ever.
        try? await Task.sleep(for: .seconds(30))
        check("Aiko quits after removing itself", false)
    }
}
