import AikoKit
import AppKit

/// The self test doors of the settings: `--try-settings <page>` and `--try-wizard <item>`. They
/// open the terminal window at one page of the settings and write down what came out, so a
/// screenshot can be taken on a Mac nobody is clicking. The twins of --snapshot-settings and --snapshot-wizard on Windows,
/// which save a picture; over SSH a picture shows only the wallpaper, so this one holds the window
/// on screen instead and the picture is taken from outside.
///
/// Nothing here writes a setting and nothing is left running: AIKO_TRY_SECONDS says how long the
/// page stays, and then the app quits.
@MainActor
enum SettingsCheck {
    /// "terminal-openai" draws the page of the window with OpenAI chosen, without saving it: the
    /// twin of SettingsScene.VoiceEngine on Windows.
    static var voiceEngine: VoiceEngine?

    /// "terminal-whisper" and "terminal-tinyasr" draw the page with that model chosen, without saving
    /// it: the twin of SettingsScene.SpeechModel.
    static var speechModel: SpeechModel?

    static func run(_ what: String, value: String?, shell: AikoShell) {
        let seconds = Double(ProcessInfo.processInfo.environment["AIKO_TRY_SECONDS"] ?? "") ?? 6
        // First of all, as OfficeCheck does: the terminal window writes neither terminal.json nor
        // the sessions of a real Office (keepOnly) while the settings are on show.
        shell.holdTerminalStillForCheck()
        // The Office block of an environment page shows a copy, never the Office of the environment.
        EnvironmentOfficeBlock.folderForCheck = ProcessInfo.processInfo.environment["AIKO_TRY_OFFICE"]

        let state = what == "wizard"
            ? shell.openSettings(at: .checklist, item: item(value))
            : shell.openSettings(at: page(value, shell: shell))
        // The wizard is the first run as the window shows it, one step at a time, as
        // --snapshot-wizard on Windows: on a Mac with environments the settings would show the
        // checklist page instead.
        if what == "wizard" {
            state.firstRun = true
        }

        Log.write("self test: settings at \(state.page.key), language \(Strings.language), "
            + "fewer animations: \(Motion.reduceMotion)")
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
            Log.write("self test: settings panel \(shell.settingsPanelForCheck)")
            // The head of a step is set letter by letter, and it has to end whole.
            if state.firstRun, let opened = state.checklist?.opened {
                let whole = StepHead.shownForCheck == ChecklistLayout.title(opened)
                Log.write("self test: first run \(whole ? "ok" : "FAIL") the head of the step is whole [\(StepHead.shownForCheck)]")
            }
        }

        if let checklist = state.checklist {
            Log.write("self test: checklist \(checklist.progress.done) of \(checklist.progress.total) done, "
                + "open item \(checklist.opened.map(String.init(describing:)) ?? "none"), "
                + "finish enabled: \(checklist.canFinish), "
                // A model made outside SettingsState.newChecklist has nobody listening, so Finish
                // writes everything and the page stays where it is.
                + "finish wired: \(checklist.onFinished != nil)")

            if state.firstRun {
                Log.write("self test: first run, one step at a time: open \(checklist.opened.map { "\($0)" } ?? "none"), "
                    + "back to \(checklist.step(-1).map { "\($0)" } ?? "nothing"), "
                    + "next to \(checklist.step(1).map { "\($0)" } ?? "nothing")")
            }

            for item in ChecklistLayout.order {
                Log.write("self test: item \(item) \(checklist.state(of: item)) "
                    + "\"\(ChecklistLayout.status(item, checklist.state(of: item), checklist.words))\"")
            }
        } else {
            for row in state.navRows {
                Log.write("self test: nav \(describe(row))")
            }
        }

        if value == "done" { state.checklist?.showDoneForCheck() }
        pressKeys(shell.terminal, state)

        DispatchQueue.main.asyncAfter(deadline: .now() + seconds) {
            state.onClose()
            NSApp.terminate(nil)
        }
    }

    /// AIKO_TRY_KEYS="Z,Esc,↓" presses these keys one after another and says what the keys line shows
    /// after each. Enter and a held Space would answer for the person, so they are refused; Space goes
    /// down and up at once, as a hold given up.
    private static func pressKeys(_ host: TerminalHost, _ state: SettingsState) {
        let keys = (ProcessInfo.processInfo.environment["AIKO_TRY_KEYS"] ?? "").split(separator: ",").map(String.init)
        Task {
            try? await Task.sleep(for: .seconds(1.5))
            for key in keys where key != "Enter" {
                OfficeCheck.press(key, host)
                OfficeCheck.release(key, host)
                try? await Task.sleep(for: .seconds(0.6))
                let line = host.state.keys.map { "\($0.pair.key) \($0.pair.verb)" }.joined(separator: " | ")
                Log.write("self test: key \(key): settings \(host.settingsOpenForCheck ? "open" : "closed") at \(state.page.key), "
                    + "asks \(state.keys.asking?.verb ?? "nothing"), "
                    + "step \(state.checklist?.opened.map { "\($0)" } ?? "none"), line: \(line)")
            }
        }
    }

    /// The page name as the argument spells it, the same keys SettingsPage uses. An unknown name
    /// opens the first environment, so a typo shows something rather than nothing.
    private static func page(_ value: String?, shell: AikoShell) -> SettingsPage? {
        guard let value, !value.isEmpty else { return nil }
        if value == "terminal-openai" {
            voiceEngine = .openAI
            return .terminal
        }
        if value == "terminal-whisper" || value == "terminal-tinyasr" {
            voiceEngine = .local
            speechModel = value == "terminal-whisper" ? VoiceModel.whisper : VoiceModel.tinyAsr
            return .terminal
        }
        if let page = SettingsPage.fromKey(value) { return page }

        // "env1" and "env2" spare the caller a whole path on the command line.
        let environments = SettingsNav.ordered(Store.environments(), .macOS, Store.home)
        if value == "env1", let folder = environments.first?.configDirectories.first {
            return .environment(folder)
        }
        if value == "env2", environments.count > 1,
           let folder = environments[1].configDirectories.first {
            return .environment(folder)
        }

        return nil
    }

    private static func item(_ value: String?) -> ChecklistItem? {
        guard let value, !value.isEmpty else { return nil }
        return ChecklistLayout.order.first { "\($0)".lowercased() == value.lowercased() }
    }

    private static func describe(_ row: SettingsNavEntry) -> String {
        switch row {
        case .item(let item): return "item \(item.page.key) \"\(item.title)\" \"\(item.note ?? "")\""
        case .addSecondEnvironment: return "add a second environment"
        case .gap: return "gap"
        }
    }
}
