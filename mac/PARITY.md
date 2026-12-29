# Parity: Aiko.Core (C#) and AikoKit (Swift)

The macOS app repeats the Windows core, so every ported file keeps its behaviour and every xUnit
case has a Swift case with the same name and the same numbers. Test counts below are cases, not
methods: one `[Theory]` with five `[InlineData]` rows counts as five, and so does the Swift
`@Test(arguments:)` that mirrors it. `dotnet test` prints cases; `swift test` prints methods, not
cases. The cases the Swift side does not have are named at the bottom; the ones it has and Windows
does not belong to the island and the settings window, which sit in `Aiko.App` on Windows where no
test can reach them.

`ParityMapTests` in `Aiko.Core.Tests` keeps this map true to the disk: every file it names must
exist, and every file of the two cores must be named here. It does the same for the table in
`spec/cases/README.md`.

Rules that are a table of inputs and answers live in `spec/cases/` and are read by both suites, so
a row cannot change in one core and stay as it was in the other. See `spec/cases/README.md`.

## Ported

| C# file | Swift file | C# cases | Swift cases | Notes |
|---|---|---|---|---|
| JsonText.cs | JsonText.swift | 15 | 15 | |
| AgentDescription.cs, AgentCatalog.cs | AgentDescription.swift, AgentCatalog.swift | 6 | 6 | an agent as data: its folder, the id of a conversation, the arguments, the leftovers and the tools. One file for each agent in `AgentDescriptions`, the same on both platforms; a table in `spec/cases/agent-description`. Windows builds the files in, the Mac reads them from its resources |
| StoredFile.cs | StoredFile.swift | — | — | what happens to settings, environments, sessions and persona after a read (D-431): a spoiled file is set aside as `.bad`, one that could not be read is kept from saves. A table in `spec/cases/stored-file`, read by StoredFileTests on both |
| LimitSnapshot.cs | LimitSnapshot.swift | 8 | 8 | |
| StatusLineReport.cs | StatusLineReport.swift | 14 | 14 | |
| UsageReport.cs | UsageReport.swift | 11 | 11 | |
| ResetCountdown.cs | ResetCountdown.swift | 7 | 7 | |
| PollBackoff.cs | PollBackoff.swift | 9 | 9 | |
| CardState.cs | CardState.swift | 25 | 25 | CardStateTests (17) and PaceEstimateTests (8) |
| UpdateInfo.cs | UpdateInfo.swift | 12 | 12 | `System.Version` is ported as `VersionNumber` |
| UpdateBlock.cs | UpdateBlock.swift | 17 | 17 | the one action of each stage of the update line, what an answer of the site means for it, and the percent kept inside 0 to 100 |
| AllowedHosts.cs | AllowedHosts.swift | 19 | 19 | the source scan looks for `URLSession` outside `AikoHttp.swift` instead of `new HttpClient` |
| UpdateManifest.cs | UpdateManifest.swift | 38 | 38 | CryptoKit in place of `ECDsa`; both read the openssl vector in `spec/cases/update-manifest/` |
| UninstallPlan.cs | UninstallPlan.swift | 89 | 89 | the two folders Aiko may delete, the guard that refuses every other path, and the memory file that may stay: when it is worth keeping, that it stays when nobody could be asked, and the guard for emptying the folder around it |
| UpdateGate.cs, UpdateKey.cs | UpdateGate.swift, UpdateKey.swift | 15 | 15 | the key is one file, `update-public-key.pem`: Windows embeds it, `tools/update-key.py` writes the Swift copy, and a case in each suite fails if the two drift apart |
| CubicBezier.cs | CubicBezier.swift | 9 | 9 | |
| IconRows.cs | IconRows.swift | 7 | 7 | which environment the ring shows and which the dot; both shells kept this rule inline before |
| IslandReveal.cs | IslandReveal.swift | 11 | 11 | |
| IslandPlacement.cs | IslandPlacement.swift | 23 | 23 | |
| TrayFaceMotion.cs | TrayFaceMotion.swift | 4 | 3 | the tray of Windows takes the fade as eight pictures, the Mac draws every step |
| TrayMood.cs | TrayMood.swift | 7 | 6 | which face an event brings is in `spec/cases/tray-mood/`; `hasFace` takes the environments, as on Windows. The order of the faces is D-584 on both (a stop above a question, `importance`) |
| SessionActivity.cs | SessionActivity.swift | 6 | 6 | what a hook means and what a broken record reads as are in `spec/cases/hook-events/` |
| Heartbeat.cs | Heartbeat.swift | 17 | 17 | |
| SessionReminder.cs | SessionReminder.swift | 19 | 21 | its other 6 C# cases are about the hook in settings.json and sit in SettingsJsonPatchTests; 8 Swift cases of its own read the system language from a tag (MacLanguageTests) |
| PersonaSettings.cs | PersonaSettings.swift | 10 | 10 | |
| PersonaPrompt.cs | PersonaPrompt.swift, PersonaPlugin.swift | 33 | 33 | the prompt text and the plugin files hash the same in both languages |
| AgentPersona.cs | AgentPersona.swift | — | — | the persona of Aiko in an agent beside Claude Code, added to the working agreement by its start hook (AIKO-714). Table in `spec/cases/agent-persona`, read by AgentPersonaTests on both |
| PersonaPluginOutput.cs | PersonaPluginOutput.swift | 7 | 7 | |
| PersonaPlugin.cs and PersonaPluginOutput.cs with the memory | PersonaPlugin.swift, PersonaPluginOutput.swift | 13 | 13 | PersonaPluginMemoryTests: the memory hooks and the server the plugin always carries, and the `synced` note with the hash of the plugin Claude Code last took |
| WorkingAgreement.cs | WorkingAgreement.swift | 12 | 12 | the working agreement. It is the SessionStart hook of the rules plugin, which every environment gets (D-606). WorkingAgreementTests: the hook, the argument `agreement`, the hook answer, the hook limit, and the Mac copies of `WorkingAgreement.md` and of the office skill byte for byte the Windows ones. Windows builds the text into its core; SwiftPM cannot take files from outside the package, so `Sources/AikoKit/WorkingAgreement.md` is a copy, a resource of AikoKit, carried by the app in `Contents/Resources/WorkingAgreement.md`. Swift answers nil and the bridge prints nothing when the resource is missing; Windows always has it built in |
| Guard/CommandGuard.cs, GuardAsk.cs, GuardWords.cs | Guard/CommandGuard.swift, GuardAsk.swift, GuardWords.swift | 11 | 13 | the guard before a command that cannot be undone (D-594): which commands, the question and the answer between the hook and the window, what the hook prints. A PreToolUse hook of the rules plugin. Rows in `spec/cases/command-guard/`; Swift has its own rows for the folders of a Mac and for the branch. A command is read by scalars in Swift, where `\r\n` is one Character |
| RulesPlugin.cs | RulesPlugin.swift | — | — | the aiko-rules plugin: the working agreement and the guard in every environment, with the persona or without it (D-606). Its tests are in WorkingAgreementTests, CommandGuardCaseTests (CommandGuardTests) and PluginPlanTests |
| SkillCatalog.cs | SkillCatalog.swift | 3 | 3 | |
| SkillPlugin.cs | SkillPlugin.swift | 18 | 18 | |
| ClaudeAccount.cs | ClaudeAccount.swift | 16 | 16 | 2 of them are about ClaudeConfigFolder, as in the xUnit file |
| FaceArt.cs, FaceSet.cs | FaceArt.swift, FaceSet.swift | 12 | 12 | the face of Aiko (D-669). `tools/faces.py` writes both FaceSet files from `tools/faces.json`, which the design system makes; FaceArtTests of each core compares every mood and every state with that list |
| SettingsJsonPatch.cs | SettingsJsonPatch.swift | 20 | 26 | the 6 extra come from SessionReminderTests; a method answers "nothing to change" with nil instead of a bool and an out parameter |
| SettingsJsonPatch.cs, ClaudeSettingsEditor.cs: the rule for the memory tools | the same two Swift files | 14 | 14 | MemoryPermissionTests; `TrySetMemoryPermission` is `setMemoryPermission`, which answers nil when nothing changes. The rule for the Office tools goes the same way, `setOfficePermission`, and goes out with the rest when Aiko is removed; its cases are in OfficePluginTests on both |
| ClaudeMdExclude.cs | ClaudeMdExclude.swift | 3 | 3 | the line in `claudeMdExcludes` that keeps the CLAUDE.md of environment 1 out of a second environment (D-543); `TrySetClaudeMdExclude` is `setClaudeMdExclude`. Table in `spec/cases/claude-md-exclude`, read by ClaudeMdExcludeTests on both; the app checks whether the folder has a CLAUDE.md of its own, not a link |
| ClaudeSettingsEditor.cs, IFileAccess.cs | ClaudeSettingsEditor.swift | 38 | 38 | ClaudeSettingsEditorTests (19) and PluginRemovalTests (19); `FileAccess` is IFileAccess with Swift errors in place of exceptions |
| PluginPlan.cs, PluginReconciler.cs | PluginPlan.swift, PluginReconciler.swift | 33 | 33 | the reconciler's clock comes in as a function instead of TimeProvider. Both want `aiko-office` where an environment has an Office folder, with the persona or without it, and never retire it (OfficePluginTests) |
| PlatformConventions.cs | PlatformConventions.swift | 2 | 2 | what each system names and where it puts things moved to `spec/cases/platform-paths/`, three systems side by side; what is left needs a settings object or this computer |
| ClaudeShell.cs | PlatformConventions.swift | 4 | 4 | the shell of each system is in `spec/cases/platform-paths/`; the 8 cases left over are about WindowsGitBash |
| AikoFolders.cs | AikoFolders.swift | 5 | 5 | both layouts, the trailing separator included, are pinned in `spec/cases/folder-layout/` |
| SnapshotName.cs | SnapshotName.swift | — | — | every case is in `spec/cases/snapshot-name/`, read by both suites |
| SnapshotLeftovers.cs | SnapshotLeftovers.swift | — | — | which temporary files of a bridge are old enough to remove at start; every case is in `spec/cases/snapshot-leftovers/`. Only the Windows bridge also retries a refused move: `rename` on macOS replaces a file that is being read |
| SnapshotFile.cs | SnapshotFile.swift | 9 | 9 | |
| EnvironmentSnapshots.cs | EnvironmentSnapshots.swift | 6 | 6 | |
| EnvironmentSettings.cs, LaunchCommand.cs, ProjectBinding.cs | EnvironmentSettings.swift, LaunchCommand.swift, ProjectBinding.swift | 26 | 26 | EnvironmentSettingsTests (13) and EnvironmentModelTests (13); the command of an environment is in `spec/cases/launch-command/` |
| EnvironmentEdits.cs | EnvironmentEdits.swift | 24 | 24 | |
| StatusLineReport.cs, CardState.cs, SnapshotFile.cs: the seam for another agent | the same Swift files | 3 | 3 | ProviderTests (D-420): `LimitWindow.Length` and `Label`, with `LimitKinds.DefaultLength` for the windows of Claude. The Swift side was written without a Mac at hand and is checked by CI |
| EnvironmentScan.cs | EnvironmentScan.swift | 12 | 12 | |
| ClaudeConfigFolder.cs | ClaudeConfigFolder.swift | 7 | 7 | |
| ClaudeInstall.cs | ClaudeInstall.swift | 7 | 7 | |
| AgentAccounts.cs | AgentAccounts.swift | 9 | 9 | the account of Codex in an environment: where the program is, the folder that keeps the sign-in, the words of every stage, its pair in the settings and its pair with the name of the agent on the first run; a table in `spec/cases/agent-account` |
| AgentShelf.cs | AgentShelf.swift | 1 | 1 | the skills of Aiko for an agent beside Claude Code: a marketplace of plain folders, the commands that bring a folder up to date and the note of what it took. In CodexSessionTests |
| CodexJournal.cs, Office/SpendAccounts.cs | CodexJournal.swift, Office/SpendAccounts.swift | — | — | the limits of Codex from the file of its session, and both windows of each agent in the panel of Spend (AIKO-716). Tables in `spec/cases/agent-limits`, read by AgentLimitsTests on both; the tokens of Codex are in `spec/cases/spend-journal` |
| ShellText.cs | — | 3 | — | Windows only: the texts of the skills with the mark of UTF-8, because Codex reads them there with Windows PowerShell. SKILL.md cannot have the mark, so its text stands in BODY.md |
| ShimLaunch.cs, RealClaude.cs, UserPathList.cs | ShimLaunch.swift, RealClaude.swift, UserPathList.swift | 22 | 16 | the other 6 C# cases are about PowerShellProfile; what the shim sets in the environment of Claude Code is `VariableChanges` on both sides, with 4 cases each |
| BridgeWork.cs | BridgeWork.swift | 32 | 36 | what one run of the bridge does: which job it was started for, the snapshot to write, the activity file of a session and the reminder at session start. `Aiko.Bridge/Program.cs` only reads stdin and the disk and does what the answers say. Both have the hook of the terminal (`terminal-event`). The same numbers within a minute are not written again (D-432). The persona plugin folder stays in `PersonaPluginOutput` on Windows |
| BridgeCommand.cs | BridgeCommand.swift | 29 | 29 | BridgeCommandTests (11) and BridgeRecognitionTests (18) |
| CommandLinks.cs | CommandLinks.swift | 3 | 3 | |
| AikoMarketplace.cs | AikoMarketplace.swift | — | — | its cases sit in PluginPlanTests and SkillPluginTests |
| Strings.cs | Strings.swift | — | 3 | both are made by `tools/strings.py` from `tools/strings.json`, so a text is written once. The app, the checks and the XAML of Windows read the core table too (D-422) |
| CardText.cs, CardModel.cs, TrayText.cs | CardText.swift, CardModel.swift, TrayText.swift | 8 | 41 | CardWordsTests on both sides: the words of the limits, the blocks of every environment and the tooltip of the icon (D-422). Rows in `spec/cases/card-words`, read in both languages, with the short name and the countdown of the open header |
| AppSettings.cs | AppSettings.swift | 17 | 19 | the zoom of the terminal window and the sound of "waits" are in both; their C# cases sit in WindowZoomTests and NoticesTests |
| WizardChecklist.cs | WizardChecklist.swift | 17 | 17 | the project folders are put off when the person went on with none bound, and done with one bound; `PlaceSeen`: the step "Place" is open until the person has seen it, and it is optional (D-421) |
| CredentialFile.cs | CredentialFile.swift | 10 | 10 | `TryParse` with an out parameter is `parse`, which answers nil |
| MemoryFact.cs, MemoryFile.cs | MemoryFact.swift, MemoryFile.swift | 65 | 65 | an entry Aiko cannot use goes back into the file as it was written, which Swift reads with `JsonRawText`; the file is the same in both cores apart from the line ends |
| MemoryRules.cs, MemoryEdits.cs | MemoryRules.swift, MemoryEdits.swift | 44 | 44 | what may be a key, when a key is found and how long a fact may be are in `spec/cases/memory-keys/` and `memory-limits/`; lengths are UTF-16 units in both |
| MemoryPrompt.cs, MemoryNudge.cs | MemoryPrompt.swift, MemoryNudge.swift | 27 | 27 | the rules text is the same word for word; which messages get the note is in `spec/cases/memory-nudge/` |
| MemoryServer.cs | MemoryServer.swift | 17 | 17 | every reply is the same line in both cores |
| McpWire.cs | McpWire.swift | — | — | the JSON-RPC lines of an MCP server, shared by the memory and the Office servers; its cases are MemoryServerTests and OfficeServerTests. A property with other words is `describing`, where C# writes `with { Description = … }` |
| MemoryBridge.cs | MemoryBridge.swift | 28 | 28 | a fact over the limit stays out of the block for the model in both, pinned or not |
| MemoryGiven.cs | MemoryGiven.swift | — | — | which long-term facts a session has got, so a key brings a fact once; the rows `prompts` of `spec/cases/memory-long/`. The record is a cache of one computer: Windows writes its time as a date, macOS in seconds |
| MemoryHand.cs | MemoryHand.swift | 22 | 22 | the changes a person makes in the settings window; `MemoryHandTests` holds these and the cases of the page. `OneLine` is `MemoryText.oneLine` here |
| MemoryPage.cs | MemoryPage.swift | 5 | 5 | the other 5 cases of `MemoryHandTests`; `Length` is in UTF-16 units in both |
| Office/: OfficeModel.cs, OfficeMigration.cs, OfficeFile.cs, OfficeResult.cs, Checklist.cs, OfficeCards.cs, OfficeDay.cs, OfficeReleases.cs, OfficeWaves.cs, OfficeDeckMove.cs, OfficeArchiving.cs, OfficeSessions.cs, OfficeBackups.cs, OfficeFolders.cs, OfficeDecks.cs, OfficeBoard.cs, ReleaseFeed.cs, OfficeConsent.cs, SpendJournal.cs, SpendReader.cs, SpendBoard.cs | the same names under Office/, with OfficeSupport.swift | 55 | 83 | the Office of an environment in its own folder (D-496). The checklist and its prose, the daily copies and the copy before a restore, what a change writes, how a file reads, the roadmap columns, the code of a new deck, and the ship rule, ticks and delete of a release (D-515) are in `spec/cases/office-*` (OfficeCaseTests, and the code in OfficeDecksTests, 5); the day, the place of a card, sessions, the day plan and a new or edited deck are cases too (`office-day`, `office-place`, `office-sessions`, `office-day-plan`, `office-deck`, OfficeRuleCaseTests on both); focus, repeats, archive, sessions and the Office folder are OfficeTests (26); the groups of the deck screen are OfficeBoardTests (9); the archive screen, the daily norm and the Office folder first in the session list are OfficeArchiveAndSettingsTests (6). The 28 Swift cases more are OfficeFileTests: a file written by Windows (`Tests/AikoKitTests/Fixtures/office-windows.json`, which OfficeFixtureTests on Windows writes again whenever it differs) is written back byte for byte, the same steps write the same file, and moments and numbers are written as System.Text.Json writes them. The file is the same on both apart from the line ends. A file of schema 1 (a status and a focus) is turned into schema 2 (one horizon, D-588) before it is read (OfficeMigration) on both. A key missing or null in a file reads as the default of the record on both, and a daily norm of 0 or less as 5 (`office-read`): Windows gives the defaults after the read (OfficeFile.WithDefaults), Mac in the decoder. The disk layer is twice on the Mac, in the app and in the bridge (`AikoMac/Office/OfficeDisk.swift`, `aiko-bridge/OfficeDisk.swift`), once on Windows (`src/Shared/OfficeDisk.cs`, OfficeDiskTests on temp folders). A time is `OfficeMoment` (a DateTimeOffset in ticks); `ChecklistItem` is `Checklist.Item`, because the wizard has a `ChecklistItem`; `OfficeFolders.Default` is `defaultFolder`. OfficeSupport.swift holds what C# has built in: `with` for a record, Trim, OrdinalIgnoreCase, the stable order of OrderBy and .NET regular expressions over UTF-16 units; the waves of a release (D-592), the move of a deck to another environment (`office_deck_move`), the feed of a shipped release with its draft of notes (`ReleaseFeed`, AIKO-626), the yes to the Office (`OfficeConsent`, D-601) and the Office with no deck yet (`OfficeDecks.noneIn`, D-602) are rows in `spec/cases/` (`office-waves`, `deck-move`, `release-feed`, `office-consent`, `office-first-deck`), read by a class each on Windows and by OfficeNewCaseTests on the Mac; the spend journal (`SpendJournal`, `SpendReader`, `SpendBoard`, D-556): the counters of the logs of Claude Code by day, deck, release, skill, subagent and model, their files of the month beside the Office and the spend view of the dashboard, rows in `spec/cases/spend-journal/` |
| Office/: OfficeServer.cs, OfficeRoute.cs, OfficeTools.cs, OfficeToolList.cs, OfficeWords.cs, OfficeText.cs, OfficeRefs.cs, OfficeDayPlan.cs, OfficeBridge.cs, OfficeStartText.cs, OfficeWorkNow.cs, OfficePlugin.cs | the same names under Office/ | 78 | 79 | the agent tools of the Office (D-469): the MCP server `aiko-office` of the bridge, its words, the form of texts (D-473) and card references (both tables in `spec/cases/office-text/`), the day plan of both environments (D-491, D-492), the hook at session start (D-468) and the plugin that carries them. The start text is one list of sections with the budget of a hook (OfficeStartText), and a linked session gets the block of its work after /compact or resume (OfficeWorkNow, D-547): the cases are the table `spec/cases/office-start/`, the cut and trim are OfficeStartTests (9) in each language. OfficeServerTests (46), OfficeToolRulesTests (7), OfficePluginTests (16). The one Swift case more is OfficeReplyTests: 54 lines through one Office give the very lines Windows gave, kept in `Tests/AikoKitTests/Fixtures/office-windows.json` and written by OfficeFixtureTests on Windows. Windows builds the office skill into its core; SwiftPM cannot take files from outside the package, so `Office/OfficeSkill` is a copy, a resource of AikoKit, and OfficePluginTests fails when it differs from `src/Aiko.Core/Office/OfficeSkill`. The app carries it in `Contents/Resources/OfficeSkill`. A tool outcome says itself whether it changed the Office, where C# compares the two books by reference; the route of a call to the environment of its deck or the one it names, and the answer of every environment to a list (D-563), in `spec/cases/office-route/` (OfficeRouteTests (5 C#, 4 Swift)); where a session of a deck starts and which deck a folder belongs to, in `spec/cases/deck-folder/` (DeckFolderCaseTests (2 C#), OfficeNewCaseTests on the Mac) |
| Terminal/AgentLaunchPlan.cs, LimitBadge.cs, FileLink.cs | the same names under Terminal/ | — | — | how Claude Code and a command line start in a real terminal (D-349, D-360), with the hook of the terminal through `--settings`; the limit on a tab; the open header with the active environment first (D-376); `file:line` and web links. Tables in `spec/cases/` (`launch-plan`, `limit-badge`, `header-strip`, `file-link`) |
| Terminal/TerminalTitle.cs, TerminalEvent.cs | the same names under Terminal/ | — | — | what a session does (D-366): the title read from the output of the terminal, the hook event of a session, what a row says from both, and which input the person typed. Tables in `spec/cases/` (`terminal-title`, `terminal-events`). `TitleReader` counts UTF-16 units in C# and Unicode scalars in Swift; `IsTyped` reads UTF-16 units in both |
| Terminal/VoiceInput.cs, DictationText.cs, VoiceHint.cs, VoiceModel.cs | the same names under Terminal/ | — | — | voice input in the field: the model and the key, the presses and what the line and the button show, the text that grows while a person speaks, the hint for the recogniser (D-313, D-315). Every rule is a table in `spec/cases/` (`voice-input`, `dictation`, `voice-hint`). The mic and the recogniser are in both apps |
| Terminal/FileMention.cs | Terminal/FileMention.swift | 1 | 1 | the files that "@" offers: where the "@" word starts, which files in which order, what the field becomes; a table in `spec/cases/file-mention`. Places are in UTF-16 units on both sides |
| Terminal/TextMatch.cs | Terminal/TextMatch.swift | — | — | how the lists of the terminal match what is typed (case and ё do not count), and the quick pick of a folder for a new session (D-350). A table in `spec/cases/text-match`. Places are UTF-16 units in both |
| Terminal/ConversationFile.cs, SessionSearch.cs | the same names under Terminal/ | — | — | the palette of sessions (D-347, D-353): a conversation of Claude Code read from the start and the end of its file, and what the palette finds in three groups. Tables in `spec/cases/` (`conversation-file`, `session-search`). The snippet counts UTF-16 units in both |
| Terminal/ConversationSaved.cs | Terminal/ConversationSaved.swift | — | — | whether an agent saved a conversation, by the path of its description; the disk comes through a look at one folder. An empty path or id is not saved. Table in `spec/cases/conversation-saved` |
| Terminal/StopQuestion.cs | Terminal/StopQuestion.swift | — | — | the question before a step that stops every session (D-351): quit, restart for an update, remove Aiko, start over. One title, words of its own for each step. StopQuestionTests on both |
| Terminal/MainKeys.cs | Terminal/MainKeys.swift | — | — | the pairs of a page in place of a terminal (D-609): Enter continue, Enter start again with O log or O how to install, none for a folder that is gone, Space held to stop every session and Esc to keep them. BranchChipsTests on the Mac |
| Terminal/StartWords.cs | Terminal/StartWords.swift | — | — | what the red strip of a session with no program says (D-665): the program or the folder is missing, why, and what became of the talk. Table in `spec/cases/terminal-window`, "startWords". The Mac has no error code of the system |
| Terminal/HooksAsk.cs, HooksReview.cs | the same names under Terminal/ | — | — | the review of the hooks of Aiko in an agent that asks for it (D-649): where it stands, the words of the strip, and the question to the server of the agent. With the start, the events, the title and the guard of Codex in `spec/cases/codex-session`, read by CodexSessionTests on both. The sandbox without an administrator (`sandboxTry`) is Windows only |
| DateWords.cs | DateWords.swift | — | — | dates as words in the language of the window: the month inside a line, three letters of a month, «6 декабря», the time of day. DateWordsTests. BranchChipsTests on the Mac |
| FolderPaths.cs | FolderPaths.swift | — | — | whether two folders are one and whether a folder holds a path: both slashes, no slash at the end, either case. FolderPathsTests. BranchChipsTests on the Mac |
| Office/ProgressWords.cs | Office/ProgressWords.swift | — | — | «3 из 5», "3 of 5" and «отмечено 3 из 5»: how much of a list is done, one form on every screen. ProgressWordsTests. BranchChipsTests on the Mac |
| Office/CardOrder.cs | Office/CardOrder.swift | — | — | the one order of cards in a row: the place in the row, the owner's order, the number. CardOrderTests. OfficeNewCaseTests on the Mac |
| Office/SessionHistory.cs | Office/SessionHistory.swift | — | — | the history of the links of sessions (D-611): every write of an Office closes the span of a link that went and opens one for a new link; the spend of an answer finds the release of its time. SessionHistoryTests, spend-journal cases. SessionHistoryTests on the Mac |
| Terminal/TerminalCopy.cs | Terminal/TerminalCopy.swift | — | — | text copied out of a terminal (D-371): the rows Claude Code wrapped by the width are joined again, the shared indent goes. A table in `spec/cases/terminal-copy`. Lengths are UTF-16 units in both |
| Terminal/EditorKeys.cs | Terminal/EditorKeys.swift | — | — | the editor under the terminal (D-354, D-369): what a key does, what a send writes, the history of a command line and Tab for a path. A table in `spec/cases/editor`. Places are UTF-16 units in both; a line break of a send is worked on in units in Swift, where `"\r\n"` is one Character |
| Terminal/TerminalSessions.cs, SessionName.cs | the same names under Terminal/ | — | — | the list of sessions that is the file `terminal.json` and the name a session gets. A name the person gave is marked `named`, and the title of Claude Code does not change it (D-352). Tables in `spec/cases/` (`terminal-sessions`, `session-name`). Names and paths are read as UTF-16 units in both cores. `moved`, a session dragged in its folder (D-400), is in both |
| Terminal/SessionRows.cs, WindowPlace.cs, TerminalWindowModel.cs, SessionKeys.cs | the same names under Terminal/ | — | — | the window of the terminal without its view: the rows of the list, where the window stands, and which session is chosen; a new window opens on the dashboard while no session runs (D-549). The sign of a row, its time at the right and the question of a close, the pairs of the keys line of the sessions and of the input, the list folded by Ctrl+B for this window only (D-557, D-558). Tables in `spec/cases/terminal-window`. `StartProblem`, why a session has no terminal (D-421), is in both |
| Terminal/TranscriptPath.cs | Terminal/TranscriptPath.swift | — | — | where Claude Code keeps the file of a conversation; a table in `spec/cases/transcript-path` |
| Terminal/WindowZoom.cs, Notices.cs, SessionCounts.cs, WindowSignal.cs, VoiceTint.cs | Terminal/WindowZoom.swift, Terminal/SessionCounts.swift, Terminal/WindowSignal.swift, Terminal/VoiceTint.swift | — | — | the zoom of the window (D-384), which change of a session plays the sound (D-375) and the counts and the one sign of the icons (D-364, D-409), the colour of the window and the environment near its limit (D-537). Tables in `spec/cases/` (`window-zoom`, `notices`), read by WindowZoomTests and NoticesTests on Windows and TerminalRulesTests on the Mac. `Notices` sits in SessionCounts.swift |
| Terminal/LimitGlitch.cs | Terminal/LimitGlitch.swift | — | — | the glitches of the names of the environment shown as its limit runs out (D-614): how often by step, the kind and place of a glitch, the letters that stay broken at 100 %. `spec/cases/limit-glitch`, LimitGlitchTests and SharedCaseTests. LimitGlitches.swift draws them |
| Terminal/LimitVoice.cs | Terminal/LimitVoice.swift | 7 | 6 | the persona says once a step that the limit of the environment is near its end (D-614): at 75 % and 90 % the prompt hook of the persona gives the model one line of context per session and window of the limit, nothing at 100 %. The record of what was heard is local to each system: Swift keeps whole seconds |
| ReleaseNotes.cs | ReleaseNotes.swift | 3 | 1 | the titles of the notes of a newer release (D-397). A table in `spec/cases/release-notes` |
| Terminal/ShellAsk.cs, ShellLink.cs | Terminal/ShellAsk.swift | 7 | 3 | what a command line asks Claude Code: only a line that starts with `#`, with the folder by its name and not its path (D-420), and how the answer is read; the address or the file under a Ctrl+click on Windows and Cmd+click on the Mac (D-358). The shell names its system: Git Bash and PowerShell on Windows, zsh on macOS. A table in `spec/cases/shell-ask`. Wrap counts Characters in Swift and UTF-16 units in C#; ShellLink counts UTF-16 units in both. `ShellLink` sits in ShellAsk.swift |
| Terminal/TerminalKeys.cs | Terminal/TerminalKeys.swift | 1 | 1 | what Ctrl on Windows and Cmd on the Mac do with a key in the terminal window (D-353, D-370, D-374, D-425, D-666): the app names the key and does the action. A table in `spec/cases/terminal-keys` |
| Terminal/ShellScreen.cs, ShellBlocks.cs, VtParser.cs | Terminal/ShellScreen.swift, ShellBlocks.swift, VtParser.swift | 6 | 6 | how the output of a command line is laid out and cut into one block per command by the marks of shell integration (D-363, D-412). A table in `spec/cases/shell-screen`, from real recordings of three shells. The parser reads UTF-16 units on both sides; `CellWidth` sits in ShellScreen.swift. The Swift test of 10 000 lines allows a second, the C# one half of it: a debug build of Swift is slower |
| CountForm.cs | CountForm.swift | 12 | 12 | which form of a word goes with a number: Russian has three, English two ; `InLanguage` picks the form by the language of the strings |
| EnvironmentInitial.cs | EnvironmentInitial.swift | 6 | 6 | the letter of an environment beside its ring on the open island (D-421) |
| Series/KeyPairs.cs, StateSigns.cs, HoldToConfirm.cs, SpentHold.cs, StepBars.cs | the same names under Series/ | 18 | 18 | the shared parts of the screens of the series (DESIGN, «Направление экранов»): the pairs of the keys line and their tones, the state signs of D-552 with their colours and tips, the hold of two seconds that confirms a delete or a close (D-557), progress in steps of brightness and one division per deck past 24 (D-551). Tables in `spec/cases/series` (SeriesTests on both). The Swift clock of the hold is a function that gives a `Date` |
| Office/OfficePlan.cs, PlanSelection.cs | the same names under Office/ | 11 | 11 | the Plan (D-549, D-551): the boards of the day and the month scale of all environments, rows grouped by deck in one order, the norm of the day over today and tomorrow, the bars in steps; the selection, what stays lit, the release a card selects when the scale changes, where a dropped row lands and the move of a drag. Rows in `spec/cases/office-plan` (OfficePlanCaseTests on both) |
| Series/ChecklistKeys.cs | Series/ChecklistKeys.swift | 5 | — | the checklist of the first run in the language of the series (AIKO-664): the sign of an item in the list of steps, the keys line with the answers of the open step and «Enter дальше» when it has none, the note of a step, the note and the answer of the step of the accounts (AIKO-721), and the one action of the last page (D-616). Rows in `spec/cases/checklist-keys` (ChecklistKeysCaseTests). The Mac reads them in BranchChipsTests |
| Series/FaceShuffle.cs, SettingsKeys.cs | the same names under Series/ | 13 | 12 | the settings in the language of the series (D-558): the next mood of the chibi when the person does something about her (D-656, D-669), and the pairs «key action» of the settings pages with their keys line. Moods in `spec/cases/face-shuffle` (SettingsSeriesTests on both) |
| Series/InputMap.cs | the same name under Series/ | 5 | 4 | one key per action on every screen (D-567): the key of each action, Ctrl (Cmd) for the window's own keys; the keys lines of the Office, the sessions and the settings take their keys from here. Rows in `spec/cases/input-map` (InputMapTests on both) |
| Series/PaneWidths.cs | the same name under Series/ | 6 | 6 | the width of a side panel (D-560): the list of sessions and the panel on the right of each screen of the Office, kept between 200 and 45 % of the window, folded when a drag ends under 120, the pair Ctrl+B (Cmd+B), which stands after the search at the right end of the keys line; the widths in terminal.json under `panes` (TerminalSessions). Rows in `spec/cases/pane-widths` (PaneWidthsTests on both) |
| Office/DocumentKeys.cs | Office/DocumentKeys.swift | 11 | 11 | the keys line of a card or a release in the panel (mock-go, D-553, D-579, D-585): which pairs it has — Ctrl+Enter, ↑↓ to the neighbour row, done or ship, C, E, A, Del, Esc — which are ready and which wait with a count ("D done · 4 more", "S ship · 1 more"), the key that does each pair, the words of the red strip before a release or a goal goes with the plural forms, and the line of a linked session. An item or a criterion is ticked by a click, no key ticks it. Tables in `spec/cases/document-keys` (DocumentKeysTests on both). The Swift twin still has Space and the current item and fails the new rows — a debt of AIKO-638. The panels themselves are Aiko.App and AikoMac |
| Office/FillMoment.cs, Office/WaveMix.cs | the same names under Office/ | 3 | 3 | the moment a release ships (D-591, D-630): the step of the bar, full in 3 seconds at most, which divisions sound and with which note, when the reward comes, and the one sound mixed from them. Rows in `spec/cases/fill-moment` (FillMomentTests on both) |
| Office/BoardStep.cs | Office/BoardStep.swift | 3 | — | ↑ and ↓ on the Plan, a deck and the dashboard (D-585): the neighbour row in the order a person reads the board, a column from the top down and then the next; with nothing selected ↓ takes the first row. Table in `spec/cases/board-step` (BoardStepTests). The Mac reads it in OfficeNewCaseTests |
| Office/CardLinks.cs, DecisionLog.cs | Office/CardLinks.swift, DecisionLog.swift | 5 | 5 | the links in the words of a card (D-644): the cards, the decisions and the files its description, checklist and comments name, the cards that name it, and the decisions of a log. Table in `spec/cases/card-links` (CardLinksCaseTests on both sides) |
| Terminal/BranchChips.cs | Terminal/BranchChips.swift | 6 | — | the chips of the left column of the two-branch window (D-595): the face of the Agents chip by the order of D-584 and the limit of the freest environment (D-623), square-terminal without a persona; one sign and the number of all who wait; the full row of the tip; the limit in three steps from 50 %, 75 % and 90 % (D-608); what stays on a narrow chip; the words of the title bar. Table in `spec/cases/branch-chips` (BranchChipsTests on both) |
| Office/DeckWeights.cs, Office/DeckMonths.cs | Office/DeckWeights.swift, Office/DeckMonths.swift | 2 | — | the column of decks as the legend of the Office (D-595): the weight of a deck on the Plan, the dashboard and in Spend; a deck by months, its releases along the row of a release with the bar of criteria. Rows in `spec/cases/office-decks` ("months", "weights"). OfficeDecksCaseTests on both |
| Office/OfficeDashboard.cs, DashSelection.cs, DashWaiting.cs, DashSummary.cs, DashHeights.cs | the same names under Office/ | 11 | 8 | the dashboard (D-549, D-550, D-551): the boards of the week from Monday to Sunday (D-615) and of the 90 days window of all environments, done cards from the Office and the archive counted on the clock of now, items grouped by deck in one order, the roll that never passes this week, the line of the summary over this week (DashSummary); the selection and the number over a column; how long a thing waits and the limit of an environment with its reset; the heights of the columns on whole pixels of the screen (DashHeights). Rows in `spec/cases/office-dashboard` (OfficeDashboardCaseTests on both); a division of a full column and the limit words only in OfficeDashboardTests on Windows |
| Office/DeckSelection.cs | the same name under Office/ | 10 | 10 | the register of decks and the deck screen of D-554: `OfficeDecks.Register` of all environments with «сейчас» and its bar, `OfficeDecks.Lead`, `OfficeBoard.Board` with the shipped releases folded in Done, where a dragged card lands (`OfficeBoard.Before`, `DeckColumn.NextInGroup`), the selection, Esc and the keys lines. Rows in `spec/cases/office-decks` (OfficeDecksCaseTests on both). The Mac keeps `register(office, today)` and `DeckRow` of D-475 for its register until its screen of D-554 is built; Windows has only the new one. `Toggle` is generic in both |
| Office/OfficeSearch.cs, SearchMoves.cs | OfficeSearch.swift, SearchMoves.swift under Office/ | 10 | 6 | the search of the title bar (D-555): conversations as the session search found them, releases by name and goal, cards by title and checklist, the archive by title, checklist and release, the title matches first and the latest next, at most 100 rows a group; the filter and Tab, the arrows, Esc and the keys line. Rows in `spec/cases/office-search` (OfficeSearchCaseTests on both; Swift runs the finds in one test). A moment in Swift is `OfficeMoment`, the date of a conversation an `OfficeMoment` at UTC |
| Terminal/TaskbarLook.cs | none | — | — | the taskbar button of the terminal window (D-418): what it shows pinned and not pinned, and the app id of the window. A table in `spec/cases/taskbar-button`. Windows only: the Dock has no such difference between an app that is kept in it and one that is not |
| Terminal/ReplacedIcons.cs | none | 4 | — | which icons of the taskbar button may be destroyed: a replaced one lives 3 s after its replacement, so Explorer never draws a destroyed one as a black square. Windows only: macOS keeps the picture it was given |
| AppStart.cs | none | 6 | — | which start of Aiko keeps one copy and which opens the window of the running one (D-419). Windows only: macOS itself keeps one copy of an app and sends the running one a reopen event, which the Mac answers with its window (`applicationShouldHandleReopen`) |
| CountQuery.cs | CountQuery.swift | 2 | 2 | the query of the daily version check (D-420), the same on both: AikoHttp.swift builds the address with it, and the dot of a version is no longer escaped as `%2E`. A table in `spec/cases/count-query` |
| LogText.cs | LogText.swift | — | — | a log line keeps only the last part of a path (D-420). A table in `spec/cases/log-paths`, read by LogTextTests on both. The Mac log writes every line through it |
| RedirectHeaders.cs | none | 2 | — | a token stays with its host after a redirect. A table in `spec/cases/redirect-headers`. Windows only: the Mac sends no token |
| TerminalPrivacyTests.cs | TerminalPrivacyTests.swift | 2 | 2 | the source scan: in the terminal only `TerminalLog` writes to the log, and its methods take no text but the name of an environment. The Mac leaves out the files of its self test doors, whose names end in Check: they run only with `--try-*` |
| — | SharedCaseTests.swift | 28 | 28 | the case files under `spec/cases/`, read by both suites |
| — | UpdateInstaller.swift | — | 6 | the macOS half of an update: the zip, `ditto` and the bundle swap. Windows has Velopack instead, and UpdateInstall.cs holds the same steps around it where no xUnit case can reach them |

The drawing rules below sit in `src/Aiko.App` on Windows, where no xUnit case can reach them. In
Swift they are part of AikoKit and have cases of their own:

| C# file | Swift file | C# cases | Swift cases | Notes |
|---|---|---|---|---|
| RingIcon.cs, RingDrawing.cs | RingArt.swift | — | 27 | the 16 unit grid, the tones, the colour of a limit by its step (`limitColour`, RingDrawing.ColourFor, D-613) and the thin ring of no data as numbers; the drawing itself is `AikoMac/StatusIcon.swift` |
| Theme/Spice.cs | SpiceFrames.swift | — | 8 | the frames of Snap, Glitch, Cut and Type: the landing moves the window (IslandWindow.swift), the percentage breaks in IslandView.swift. Cut opens the mass of the last page of the first run and Type sets the head of its step (ChecklistPageView.swift) |
| Theme/Motion.cs | Motion.swift | — | — | the durations and the curves of every motion; the three times come from the tokens `MotionPress`, `MotionScreen` and `MotionHover` |
| Island/IslandPanel.xaml.cs, Island/UnfoldPanel.cs, Island/FitPanel.cs | IslandLayout.swift | — | 39 | the size of the island, its line per edge, its cut corners, the open contour of the slot where it lands, the padding that keeps the rings still when the docked side loses its line, one row at every edge, where every letter, ring and percentage sits, the square it closes into around the face, and the marks of the sessions after the rings (12 after them, 10 apart), which go with the percentages while the island closes in on the face |
| Island/IslandWindow.xaml.cs | IslandDrag.swift | — | 7 | the 3 point threshold and the grip kept as a share of the size |
| Island/RingGauge.cs | RingArt.swift | — | 2 | the island ring: the pen is 18 % of the ring, as RingGauge draws it |
| Settings/SettingsPanel.xaml(.cs) | SettingsNav.swift | — | 10 | the page keys, the order of the menu, the small line under each title, and the body height a screen allows |
| Settings/ChecklistPage.xaml(.cs) | ChecklistLayout.swift | — | 8 | the one order of the ten items (D-421), the three group labels and the word beside each header |
| GeneralPage.xaml.cs (OnCopyDiagnostics) | DiagnosticsText.swift | — | 2 | the lines of the bug report, English in every language as on Windows |

Helpers with no file of their own in the C# core:

| Swift file | Why it exists |
|---|---|
| JsonNode.swift | System.Text.Json keeps the order of keys and the text of numbers when it writes a file back; `JSONSerialization` keeps neither, and Aiko rewrites files that belong to Claude Code |
| CivilTime.swift | `DateOnly`, ISO weeks and the round-trip ("O") time format |
| MemoryText.swift | the memory's questions about a text, answered the way .NET answers them: what `Trim` and `Split` call white space, what `\w` is for one UTF-16 unit, and which two units `RegexOptions.IgnoreCase` takes for the same letter. Foundation has other lists for all three, and the limits and word edges of the memory must agree to the unit (74 cases in MemoryTextTests, shared with JsonRawText) |
| JsonRawText.swift | `JsonElement.GetRawText`: a value of a JSON text as it was written. `JsonNode` keeps the order of keys and the text of numbers, but not the spaces of a whole entry |
| SvgPath.swift | reads the SVG path data FaceArt writes. WPF parses it itself with `Geometry.Parse`; AppKit has nothing of the kind, so the core reads it and hands the drawing layer moves, lines and cubic curves. Arcs and quadratic curves become cubics here (15 cases in SvgPathTests, one of which reads every shape of every face) |
| SignedIn.swift | whether a folder has an account. Windows reads `.credentials.json`; macOS keeps the same token in the Keychain, so that file is never written and the answer comes from the account block of `.claude.json` (3 cases in SignedInTests) |
| MacShell.swift | two things Windows has a system service for. `ZshProfile` writes Aiko's marked block into `~/.zshrc`, because a folder under the home directory reaches a shell's PATH only through the shell profile; `MacTerminal` writes the script that opens Claude Code in a Terminal window (11 cases in ZshProfileTests and MacTerminalTests) |
| Terminal/LoginShellPath.swift | reads the PATH of a console from what a login shell printed. Claude Code is started with it: an app started from Finder has only the short PATH of the system. On Windows a program gets the PATH of the user from the system (5 cases in LoginShellPathTests) |
| `PathText` in PlatformConventions.swift | reading a path without asking the machine it runs on: `Path.GetFileName` and `Path.TrimEndingDirectorySeparator` answer differently on Windows and on macOS, and Aiko reads paths written for the other system all the time |

## The two programs

`Sources/aiko-bridge` and `Sources/aiko-shim` are the Swift twins of `src/Aiko.Bridge` and
`src/Aiko.Shim`. They hold no rules: every choice comes from AikoKit, and what is left is reading
stdin, touching the disk and starting a process.

| Job | Windows | macOS | Where the rule lives |
|---|---|---|---|
| status line | `Aiko.Bridge.exe` | `aiko-bridge` | `BridgeWork.statusLine`, `StatusLineReport`, `SnapshotFile` |
| the line the user already had | `RunWrapped` | `WrappedStatusLine` | `ClaudeShellLookup.callFor`, `SettingsJsonPatch.readWrappedCommand` |
| session events behind the face | `hook` | the same | `BridgeWork.activity`, `HookEvent`, `ActivityRecord` |
| the reminder at session start | `--session-start` | the same | `BridgeWork.sessionStart`, `SessionReminder` |
| the persona plugin | `plugin aiko-persona` | the same | `BridgeWork.personaPlugin`, `PersonaPlugin`, `PersonaPluginOutput` |
| the rules of the memory at session start | `memory rules` | the same | `MemoryBridge.rulesOutput`, `MemoryPrompt` |
| the recent facts at session start | `memory facts` | the same | `MemoryBridge.factsOutput`, `MemoryBridge.factsThatFit` |
| the long-term facts at session start | `memory long` | the same | `MemoryBridge.onLongTermStart`, `MemoryPrompt.longTerm`, `MemoryGiven.onStart` |
| a message of the person: keys and the note | `memory prompt` | the same | `MemoryBridge.onPrompt`, `MemoryGiven.onPrompt`, `MemoryEdits.touchByPrompt`, `MemoryNudge`, `LimitVoice.onPrompt` |
| the memory tools as an MCP server | `memory serve` | the same | `MemoryBridge.onServerLine`, `MemoryServer`, `MemoryBridge.writeFailedReply` |
| the working agreement at session start | `agreement`, with the text from `src/Aiko.Core/WorkingAgreement.md` built in | the same, with the copy in `Contents/Resources/WorkingAgreement.md` | `BridgeWork.workingAgreement`, `WorkingAgreement.hookOutput` |
| the Office plugin | `plugin aiko-office`, with the office skill from `src/Aiko.Core/Office/OfficeSkill` built in | the same, with the copy of the skill in `Contents/Resources/OfficeSkill` | `BridgeWork.officePlugin`, `OfficePlugin` |
| the rules plugin | `plugin aiko-rules` | the same | `BridgeWork.rulesPlugin`, `RulesPlugin` |
| the guard before a command | `guard`, exit code 2 when it could not check | the same, GuardJob.swift of the bridge | `GuardHook`, `CommandGuard.check` |
| the Office tools as an MCP server | `--office-serve` | the same, OfficeJobs.swift and OfficeDisk.swift of the bridge | `OfficeServer`, `OfficeTools`, `OfficeBridge.locate`; an error of the disk or the lock answers `writeFailedReply`, any other thrown error `failedReply` (AnswerOfficeLineSafely). A trap in Swift (a force unwrap) still ends the server; it cannot be caught as an exception |
| the Office at session start | `--office-start` | the same | `OfficeBridge.startOutput` |
| which environment a start belongs to | `claude.exe` | `aiko-shim` | `ShimLaunch.decide`, `ShimPlan.variableChanges` |
| never start another shim | `AIKO_SHIM_SEEN` | the same | `RealClaude` |

Where they differ from the Windows pair:

- **The file names.** SwiftPM builds `aiko-bridge` and `aiko-shim`. The app bundle has to ship the
  bridge as `Aiko.Bridge`, because that is the program name `BridgeCommand.isAiko` reads a status
  line by, and the shim as `claude` plus a copy or a link per command name. Nothing in the two
  targets depends on the name they were built under: the shim reads the name it was called by.
- **The shell.** The wrapped status line runs through `/bin/zsh -lc`; Git Bash and PowerShell are
  Windows ideas. A command that hangs is given the same two seconds and then killed — only the
  command itself, not the tree below it, because the shell shares the bridge's process group and
  killing the group would kill the bridge. Windows kills the whole tree.
- **Claude Code missing.** The shim answers 127, which is what a shell answers for a command it
  cannot find; the Windows shim answers 9009, which is cmd's number for the same thing. Whether a
  file in PATH is Claude Code is asked with `isExecutableFile` instead of `File.Exists`.
- **Claude Code replaces the shim** with `execve`, where the Windows shim starts a child and waits.
  A child of a Foundation `Process` gets a process group of its own, and a process outside the
  terminal's foreground group is stopped by SIGTTIN as soon as it reads the keyboard, so the
  session never started. After exec there is one process: the terminal, the exit code and Ctrl+C
  are Claude Code's own, and nothing has to be handed back — which is why there is no
  `Console.CancelKeyPress` twin and no "128 plus the signal" here.
- **The language of the reminder.** macOS says its language as a tag (`ru-RU`), Windows as a
  number, so `SessionReminder.isRussian` has an overload for each.
- **One writer of the memory at a time.** Windows opens `memory.json.lock` with no sharing; macOS
  takes `flock` on the same file. Both try for two seconds, and both let go when the process ends.
  A file that is not a memory is kept as `memory.json.bad` on both, and the new one is written
  beside the old one and moved over it. The Office goes the same way with `office.json.lock`,
  `office.json.bad` and `archive.json.bad`; the daily copies of the Office are the app's job and
  not the bridge's, on both.
- **The memory file that cannot be read.** Bytes that are not UTF-8 are read as broken text, so
  the file counts as "not a memory" and is kept aside before a save. `Disk.readIfThere` would
  answer "no file" for them, and then a save would write an empty memory over the file. The
  Office files are read the same way.
- **The version the memory and the Office servers name** comes from the Info.plist of the app the
  bridge ships in, where Windows reads the assembly. A bridge run straight out of `.build` says
  `0.0.0`.
- **Proof that they start.** The shim keeps `AIKO_SHIM_SELF_TEST=1`. The bridge has no such
  variable on either system: fed `{}` it writes nothing, prints nothing and exits 0, and CI runs
  exactly that.

## The app

`Sources/AikoMac` is the Swift twin of `src/Aiko.App`. It holds no rules either: it draws what
AikoKit decided, and it answers the mouse.

| Windows file | macOS file | What it does |
|---|---|---|
| Program.cs | main.swift, AikoDelegate.swift | starts without a Dock icon, picks the language, registers the fonts |
| AikoShell.cs | AikoShell.swift | the one owner that connects the parts below and decides who is told what |
| Tray/TrayIcon.cs | MenuBarIcon.swift | the icon itself: the picture, the tooltip, the clicks and the mouse over it |
| Tray/TrayMenu.cs | MenuBarMenu.swift | the menu of the icon; both answer with a `TrayCommand` |
| Island/IslandHost.cs | IslandHost.swift | the island window, hiding behind a full screen window, saving where it was dragged |
| ShellNumbers.cs | ShellNumbers.swift | the cards, the card model and the rows of the icon; Windows also brings in direct mode |
| StartupChores.cs | StartupChores.swift | what is put right at every start; Windows also repairs status lines and clears old activity files |
| Aiko.Checks/ShellCheck.cs (`--try-shell`) | the self tests in AikoShell.swift, IslandCheck.swift, SettingsCheck.swift | checks that drive the real shell without writing anything. One difference is left: on a machine that is not set up, the Mac self test still opens the checklist by itself, and the Windows check opens no page |
| RingIcon.cs | StatusIcon.swift | draws the ring and the dot into an `NSImage`; on a light taskbar or menu bar the icon has a dark square under it (`IconPlate`). Windows asks the registry for the theme, the Mac asks the button in the menu bar |
| Theme/Tokens.xaml | Theme.swift | the tokens of the new look (D-435) and the one font, Geist Mono, as SwiftUI and AppKit values from one set of numbers |
| Theme/Rule.cs, FloatingPanel.cs, TitledFrame.cs, LimitBar.cs, PixelMark.cs | ThemeParts.swift | the shared parts of the new look: the rule, the floating panel, the frame with a caption in its line and the hand-made marks. The bar of a limit is drawn on Windows alone; the Mac has the flat bars of the series |
| Theme/Mass.cs | Mass.swift | the crimson mass with a head in a hole: the last page of the first run and the empty screen of the terminal |
| Theme/Glyph.cs, IconSet.cs | Glyph.swift, IconSet.swift | an icon of the set by key, size (12, 16, 20) and tone, with an outline that brings its line to the line of the window (D-506, D-512): one pixel on Windows, one point (Theme.iconLine) on the Mac, the line of every rule there. Filled even-odd, as Geometry.Parse fills. tools/icons.py writes both tables; DesignSystemTests keeps the icons of the title bar at 12 and the table read only by Glyph |
| Aiko.Core.Tests/DesignSystemTests.cs | Tests/AikoKitTests/DesignSystemTests.swift | the rules of the design system read from the source: colours and text sizes only from the tokens, no rounded corners, marks from the icon set, every token in use |
| Terminal/TerminalPanel.Signal.cs | Terminal/TerminalFrameView.swift | the frame of the terminal with the session name and its state in the line (D-452); the host keeps the terminal inside it with a layout guide |
| Terminal/GuardAsks.cs, TerminalPanel.Guard.cs | Terminal/GuardAsks.swift, GuardStripView.swift, TerminalHost+Guard.swift | the question of the guard in the window (D-594): the yellow strip over the input, the keys that answer it, the file of the answer. `--try-guard` runs it with the real bridge |
| Terminal/TerminalPanel.Hooks.cs, TerminalHost.Hooks.cs, Commands/AgentHooks.cs | Terminal/HooksStripView.swift, TerminalHost+Hooks.swift, Commands/AgentHooks.swift | the strip that asks to review the hooks of an agent: Enter puts the command into its line, Esc puts it off. The Mac has one place for a strip over the input, and the question of the guard comes first there |
| Terminal/AgentPlus.cs | Terminal/AgentPlus.swift | the plus of a folder, which opens into the signs of the agents (D-648, AIKO-721) |
| Terminal/AgentLimitsWatch.cs, Theme/AgentSign.cs | Terminal/AgentLimitsWatch.swift, AgentSign.swift | the end of the newest files of Codex, read when a session of it did something, and the sign of the agent beside its limit on the chip, over the decks, on the dashboard, at its account and in the choice of the default provider |
| Office/SpendScan.cs | Office/SpendScan.swift | the spend journal on disk (D-556): reads the journals of Claude Code from the saved place, adds the counters to the files of the month. `--try-spend` runs it on made-up journals |
| Terminal/LimitTint.cs, LimitSteps.cs | Terminal/LimitTint.swift | the colours of the steps of a limit, yellow, orange and red (D-537, D-613): the name on its tab, the frame and its title, the texts of the session list in three shades, sleeping sessions quiet (D-538); `WindowSignals.NearLimit` and `SessionRows.Quiet` decide, cases in `window-signal` and `terminal-window`. Windows fades shared brushes, the Mac animates the colours with `limitTint` over Motion.unfold |
| SnapshotWatcher.cs | SnapshotWatch.swift | watches the snapshots folder; a `DispatchSource` in place of `FileSystemWatcher` |
| Theme/Hover.cs | HoverLight.swift | the one hover (D-540): words, icons and lines one step brighter over Motion.Hover (240 ms), no ground; `Hover.Brighten` binds the colours under a lit element, `Lit` resolves them from the environment `hoverLit` |
| Island/IslandWindow.xaml.cs | IslandWindow.swift | the island's window: where it goes, the hover, the drag and the landing |
| BadgeDrawing.cs | BadgePaint.swift | the sign of the sessions (D-409): while somebody waits their number takes the whole tray or menu bar icon, a flat square in the colour of the most important state; on the taskbar button and on the Dock icon it is a flat square in the corner. The tooltip says it in words; on the Mac the menu of the Dock icon says it too (`AikoShell.dockMenu`) |
| Island/IslandPanel.xaml(.cs), RingGauge.cs, UnfoldPanel.cs, FitPanel.cs | IslandView.swift | draws the island: the chrome, the rings, the percentages, the marks of the sessions and the face; a click on the mark of "waits" opens that session |
| Island/IslandSlot.cs | IslandSlot.swift | the slot where the island lands: an open contour of Ink on Scrim |
| Island/IslandShape.cs | IslandPaint.swift | the paths of the island and its slot with the cut corners; the points come from IslandLayout |
| Aiko.Checks/Island/IslandCheck.cs | IslandCheck.swift | the self test doors: `--try-island`, `--try-drag`, `--try-face` |
| Island/IslandFaceAnimator.cs, Tray/TrayFaceAnimator.cs | FacePlay.swift | the fade between the rings and a face, once for both surfaces |
| Faces/FaceDrawing.cs | FacePaint.swift | turns the shapes of FaceArt into AppKit drawing |
| RingDrawing.cs | RingPaint.swift | one arc, drawn the same by the menu bar icon and by the island |
| Tray/TrayMoodPlayer.cs | MoodPlay.swift | which face an event brings, and the one short timer |
| Tray/ActivityWatcher.cs | ActivityWatch.swift | watches the session files the bridge writes |
| UpdateWatch.cs | UpdateWatch.swift | the daily version check and count: first two minutes after the start, then once a day. Windows uses a `DispatcherTimer`; the Mac uses `NSBackgroundActivityScheduler`, because a plain timer does not count the hours a MacBook sleeps. The answer goes into the tooltip of the icon and the island |
| FullScreenWatch.cs | FullScreenWatch.swift | says when a window owns the screen; macOS has no foreground event, so it looks at what is in front when the space or the front app changes |
| — | Screens.swift | AppKit counts screen points from the bottom left, the core from the top left: the turn happens here and nowhere else |
| — | Tween.swift | one short animation on a timer that exists only while something moves. WPF has `CompositionTarget.Rendering`; AppKit cannot animate a window that changes its whole shape every frame |
| TaskbarOrder.cs | — | window levels do the same work: the island and its slot sit at `.statusBar`, and the island is ordered over the slot (WindowOrder.swift) |
| SettingsStore.cs, ClaudeAccounts.cs | Store.swift | reads the settings, the environments and the plan of an account |
| Log.cs | Log.swift | the same file, the same line format |
| Uninstall.cs | Uninstall.swift | putting everything back on the way out. Windows is called by the installer's hook and then removes the program with `Update.exe uninstall`; macOS has no uninstaller, so the app does the work itself, moves its own bundle to the Bin and quits. Both carry the answer about the memory from the settings page to `UninstallPlan`; the Windows hook has no window and passes "nobody was asked", and macOS has no such path |
| Settings/SettingsPanel.xaml(.cs), Terminal/TerminalHost.Settings.cs | Settings/SettingsPanel.swift, Terminal/TerminalHost+Settings.swift | the settings inside the terminal window (D-374): the menu on the place of the list, as wide as it, and the page in a column of 668 on the left, with the keys line of the window under both. On the first run the steps of the checklist take the place of the menu (D-616). The gear or Esc goes back to the same session. `AIKO_TRY_KEYS` presses keys for a check |
| none | Settings/FirstRunCheck.swift | the self test of the first run, the removal and starting over in a home folder of their own (`CFFIXED_USER_HOME`): it presses the keys and writes for real. Windows Sandbox does this on Windows |
| Series/OpenQuestion.cs | Series/OpenQuestion.swift | the question before a delete or a close holds the window until it is answered: a press beside it, Tab and every key but the held one and Esc change nothing. Windows listens at the class of the window and, for a terminal, in WindowKeys; macOS watches the presses with a local monitor while a question is in sight and asks first in `keyDown`. The question and the lines that answer it say where they are with `AnswerSpot`. The buttons of the window, moving it by the title bar, the scroll bars and the key that stops a dictation work on both, and a question scrolled away comes back with the first press it keeps; Cmd+Q, Cmd+H and Cmd+M stay with macOS, the keys with Alt with Windows |
| Settings/PageKeys.cs, Settings/PairLine.cs | Settings/PageKeys.swift | the pairs at the right of a block, or under its words where these would have less than 240, their keys while they are on the page, and the red question under its block answered by Space held (D-558). The window hands every key down on both |
| Settings/TerminalPage.xaml(.cs) | Settings/TerminalPageView.swift | the zoom of the window, the sound of a question and voice input. Who recognises is a choice in brackets, and only the model or the key of the chosen one is under it (VoiceSectionView.swift) |
| Settings/SavedMark.cs, Theme/Controls.xaml, Theme/RevealPanel.cs, Theme/SlotFrame.cs | Settings/SettingsControls.swift | the tick of a yes or no with what it does under its name (`Ticks.What` is `Tick.under`), its focus, its key and its words for a screen reader, the card of a place, the fields, the chip, the open contour of a slot, the head of a page, the "Saved" mark that lands at the right end of the keys line, and the box of a warning |
| Settings/EnvironmentsEditor.cs | Settings/SettingsState.swift | what the window is looking at, and every change written through one place |
| Settings/EnvironmentPage.xaml(.cs) | Settings/EnvironmentPageView.swift | one environment, in one column: the accounts, the name, the command, the bound folders with the switch for every other folder (D-398), and removal |
| Settings/PersonalityPage.xaml(.cs), ChibiFace.cs | Settings/PersonalityPageView.swift | the face of Aiko that changes only when a page asks it to (D-656); one tick per environment for all of Aiko (her character, her skills and her memory), the memory block, the face, the temperament, the sample answer and the list of skills |
| Settings/MemoryBlock.cs | Settings/MemoryBlockView.swift, MemoryBlockModel.swift | the memory under the sample: quotas, facts with their actions as words, the two forms, the warnings, the foot and the erase question. The model keeps what is open and what is typed, and has the snapshot door `AIKO_TRY_MEMORY` |
| Settings/MemoryStore.cs | Settings/MemoryStore.swift | the memory file for the window: the bridge's lock file, read again, change, write in one step |
| Settings/PrivacyPage.xaml(.cs) | Settings/PrivacyPageView.swift | the two consents and the list of fields that would be sent |
| Settings/GeneralPage.xaml(.cs) | Settings/GeneralPageView.swift | where Aiko shows, startup, the update line, the language, access, diagnostics, starting over. The update line is one state and one action from `UpdateBlock`, with the percent in place of the pair while a download runs; `AIKO_TRY_UPDATE` draws it at a stage for a snapshot. The time of the last answer is `UpdateRun.lastAnswered` in AikoHttp.swift, and a newer version it named (`UpdateRun.lastInfo`) stands on the page at once. The switch "open the terminal window too" under the start with the system is in both. The titles of the notes of a newer version stand under its line (D-397), `ReleaseNotesRun` on both |
| Settings/ChecklistPage.xaml(.cs), ChecklistPage.Accounts.cs, ChecklistRow.cs, Terminal/FirstRunHost.cs | Settings/ChecklistPageView.swift, ChecklistModel.swift, SettingsPanel.swift | the ten items, their bodies, the summary before Finish, and the first run in the window one step at a time with the answers in the keys line (D-391, D-394, D-421, D-616). A new language keeps the answers: the model outlives the views on the Mac, ChecklistAnswers carries them on Windows. Enter on the install opens Terminal with the official command, as Windows opens PowerShell |
| Aiko.Checks/Settings/SettingsCheck.cs | Settings/SettingsCheck.swift | the self test doors `--try-settings` and `--try-wizard` |
| Aiko.Checks `--snapshot-terminal` by state | LookCheck.swift (`--try-look`), mac/Scripts/check-plates.sh | the window in every state with a chosen item, as pictures; `AIKO_TRY_VIEW=rest` draws the other screens and the first run, `AIKO_TRY_WIDTH` another width; tools/check-plates.py measures on both that a plate reaches the edge of its place. The measures of Aiko.Checks/LookCheck.cs (frames, scroll bars, lines) have no twin on the Mac yet. `rest` also measures that a head ends on its baseline, as HeadBaselineTests.cs, and SmallLook.swift draws the menu bar icon on a dark and a light bar, the Dock icon and the island |
| Aiko.Checks/Terminal/CalmCheck.cs (`--try-calm`) | CalmCheck.swift (`--try-calm`), mac/Scripts/check-calm.sh | with motion off every action stands at its end at once: two pictures after each, the same to the pixel; both walk the Office, the settings, the first run and the island |
| Aiko.Checks/Terminal/IdleCheck.cs (`--try-idle`) | IdleCheck.swift (`--try-idle`), mac/Scripts/check-calm.sh | a window at rest takes almost no processor time: eight screens and the island on the Mac, one part of the window at a time on Windows; both see a view that moves on purpose |
| Aiko.Checks/PointerDoor.cs (`AIKO_TRY_HOVER`, `AIKO_TRY_FOCUS`) | LookCheck.swift (the same names, `1`) | the answer to the mouse and the focus ring in a picture. Windows asks for one part by its words, the Mac draws all of them at once, because SwiftUI takes no made-up mouse |
| Settings/AccountFrame.cs | Settings/AccountFrame.swift | the frame of an account in the settings and on the first run: the sign and the name of the agent, its rows, its quiet words and its pair |
| Settings/EdgeList.cs, Settings/FieldPair.cs, Settings/NameLine.cs | Settings/EdgeRow.swift | the rows of a list on a settings page, whose ground reaches both edges of the page, a word that is a stop of the keyboard (`Widgets.TextStop`), the fields side by side, and a name with its words beside it |
| Settings/AgentConnection.cs, AgentAccountBlock.cs, Commands/AgentSignIn.cs | Settings/AgentConnection.swift, AgentAccountBlock.swift, Commands/AgentSignIn.swift | the account of an agent beside Claude Code on the page of an environment and in the step of the accounts of the first run (AIKO-721): its program signs in by itself, and Aiko reads only the exit code (D-649) |
| Commands/ClaudeLauncher.cs, ClaudeFolders.cs | Commands/ClaudeLauncher.swift | finds Claude Code, opens it, waits for a sign-in, lists the config folders |
| Commands/CommandFolder.cs | Commands/CommandFolder.swift | the shim, the command links and the block in `~/.zshrc` |
| Commands/EnvironmentSetup.cs | Commands/EnvironmentSetup.swift | puts a saved list of environments into effect outside Aiko |
| Plugins/PluginSync.cs, ClaudeCli.cs, SkillShelf.cs | Plugins/PluginSync.swift | the marketplace, the skills copy and the claude commands that install the plugins; the rules for the memory and the Office tools in every folder, and the update of the persona and the Office plugin when its hash is not the one noted |
| Plugins/AgentPluginSync.cs, Commands/AgentSandbox.cs | Plugins/AgentPluginSync.swift | the skills for an agent beside Claude Code, installed by its own program; the trial of the sandbox is Windows only |
| Terminal/TerminalLog.cs, ProcessJob.cs | Terminal/TerminalLog.swift, ProcessTree.swift | the log of the terminal, and a program that ends with all it started (D-351). macOS has no job: the session of the terminal gets a hang-up and a request to end, and what is left a second later is killed. Quitting with programs running asks first, as on Windows |
| Terminal/TerminalHost.cs, TerminalHost.Launch.cs, TerminalEvents.cs, WindowKeys.cs | Terminal/TerminalHost.swift, TerminalHost+Sessions.swift, TerminalState.swift, ProcessEnvironment.swift, TerminalCheck.swift, TerminalEvents.swift, TerminalHost+Pulse.swift, PulseCheck.swift, StoppedCheck.swift | the terminal behind its window (D-349, D-425): sessions, real terminals on SwiftTerm, rename and close with the question, the Dock icon while the window is open, the hook of the terminal and what each session does, the counts with the number in the Dock and the sound of waiting, the bar that continues a Claude Code that ended (a command line that ends leaves the list); the self tests `--try-terminal`, `--try-pulse` and `--try-stopped`. The number of who waits is drawn on the Dock icon by DockIcon.swift and asks macOS for nothing |
| Terminal/TerminalPanel.cs, TerminalPanel.TitleBar.cs | Terminal/TerminalHost+Window.swift, TerminalHost+Column.swift, TitleBarView.swift, ColumnView.swift, BarMarks.swift, ZoomedHostingView.swift | the window of two branches (D-595): the bar with the name, the branch, the search and the gear; the left column with the chips «Агенты · Офис» on top, the sessions or the decks, and the environments or the lenses at its foot; Cmd+B folds it. The three window buttons of the Mac stand at the left of the bar, before the name. The zoom of the window (D-384, D-429): the views of SwiftUI are laid out in the room divided by the zoom and drawn larger with `scaleEffect`, as the LayoutTransform of Windows, and the terminal takes its font |
| Terminal/TerminalPanel.SessionList.cs | Terminal/SessionListView.swift | the list of sessions by folder, the state and the second line of a row, the buttons of a folder, rename in place. Below 720 points the list opens in a card under the tab of the chosen environment when that tab is clicked (`ListPopView`, D-376, D-535) |
| Terminal/TerminalPanel.Palette.cs | Terminal/StageView.swift | what stands in place of the terminal: no session, a session that cannot start (D-421), the question before closing |
| Terminal/PaletteView.cs, TerminalHost.Palette.cs, ConversationShelf.cs | Terminal/PaletteView.swift, TerminalHost+Palette.swift, ConversationShelf.swift | the quick pick of a folder (D-353). The conversations are found by the search of the Office, and Ctrl+Shift+K (Cmd+Shift+K) opens it on them (D-557) |
| Terminal/TerminalHost.Keys.cs | Terminal/TerminalHost+Keys.swift | the keys of the window from the table of the core, Cmd for Ctrl. The next session is Ctrl+Tab: Cmd+Tab belongs to macOS |
| Office/OfficeStore.cs, Shared/OfficeDisk.cs, JsonFolderWatcher.cs | Office/OfficeStore.swift, OfficeDisk.swift, JsonFolderWatch.swift, LockedFile.swift | the Office of one environment for the window: read and changed through the core under the gate of office.json, the folder watched only while the Office is on screen (FSEvents). The lock and the write are LockedFile, shared with MemoryStore; the bridge keeps its own Disk.swift. The daily copy (D-499) is made when a store first reads the Office, where Windows makes it at the start of the app; the restore copies the Office as it is first, on both. A failed read keeps the Office last read; `trouble` (Trouble) says an unread, spoiled, partly written or busy file in one line over the scene, and the window never writes over a spoiled file (TryRead, TryChange). The words of a failed change go after a clean read of a write by someone else, not of the window's own half write (`heard`, Heard). Windows reads lazily and marks a failed read fresh until the next change or watch event; the Mac reads only on those events anyway. The scene says the refusal of Focus, the roadmap and the archive in the same line (`change`, `changeBook`); `OfficeLook.refusal` never says Busy, the line does. The other environments for the count of both are read by one rule, `OfficeDisk.ReadOthers` (`readOthers` in the app and in the bridge): a missing, unreadable or spoiled office.json is skipped. A spoiled file is copied to `.bad`, not moved, in the app and the bridge |
| Office/OfficeScene.cs, Terminal/TerminalHost.Office.cs | Office/OfficeScene.swift, OfficePlace.swift, OfficeScreen.swift, Terminal/TerminalHost+Office.swift | the Office in the main zone (D-595): the screens of all environments with their way back, the panel of the selection at the right (`ScreenSplit`), the one keys line; a new window opens on the Plan while nothing runs (D-607); without an Office folder the branch opens the question of the checklist (D-601). The back button of a mouse. The keys are taken in the key monitor of the window, where Windows takes them in KeyDown |
| Office/OfficeLook.cs, OfficeParts.cs, OfficeFields.cs | Office/OfficeLook.swift, OfficeLook+Words.swift, OfficeAction.swift, OfficeFields.swift | the words, the dates and the deck colours and icons of the Office; icon actions in `ActionSize` squares from the tokens (IconAction); bare fields with the placeholder drawn as a Text over the empty field (`officeEntry`), the Ink caret (`InkCaretWindow`), the property chip and its list on the tokens ListRow and ListInset. The list is drawn in the zone (`officeFloatLayer`), where Windows opens a Popup |
| Office/OfficeNewDeckPanel.cs, DeckLegend.cs | Office/NewDeckPanel.swift, DeckLegend.swift | the panel of a new deck and the column of decks (D-595): the decks of every environment as the legend of the screen, with their weights and the light of a deck; the «+» at the name of an environment opens the panel of a new deck; the same panel edits a deck with its code kept (D-513). A click beside the panel closes it |
| Office/OfficeDeckView.cs (+Edit) | Office/DeckScreen.swift | the deck of D-554 and D-595: five columns of its cards by release, or its releases by months; N a new card, R a new release, E the deck panel, the drag and the selection as on the Plan |
| Office/StageTop.cs | Office/StageTop.swift | the top line of a deck: the quiet words leave first, whole, then a long name is cut, then a part goes to a new line. The Dashboard uses it on Windows; on the Mac its head has ViewThatFits |
| Office/OfficePlanView.cs, PlanLook.cs, PlanPanel.cs, ColumnDrag.cs | Office/PlanScreen.swift, PlanLook.swift, ColumnDrag.swift; AikoKit Office/ColumnDrag.swift | the Plan of D-549 with the scale «день · месяц»: the bars, the rows by deck, the panel, the keys line. The board of the Plan and of a deck is one stage (`BoardStage`). The arithmetic of the drag is in the core (`ColumnDrag`, OfficeScreensTests), where Windows keeps it in the view. A click on empty space is heard behind the content (`emptyClick`) |
| Office/OfficeDashboardView.cs, DashPanel.cs, DashLook.cs | Office/DashScreen.swift, DashPanel.swift | the dashboard of D-550: the columns of days or months in flat bars from the bottom up, the scale «неделя · 90 дней», the roll by ← and →, the line with the plan, the norm of today, the limits and who waits (D-615), the panel of a selection, and Spend with its cuts (D-556). The window gives it the limits and the live sessions through `OfficeLive` |
| Office/OfficeSearchView.cs, SearchLook.cs, SearchPanel.cs | Office/SearchScreen.swift, SearchPanel.swift | the search of the title bar (D-555): conversations, releases, cards and the archive of both environments in groups, the filter row, the panel of the selected, return to the column of before (R) and delete with the red strip (Del) |
| Settings/EnvironmentPage.Office.cs | Settings/EnvironmentOfficeBlock.swift, EnvironmentPageView.swift | the Office folder first among the bound folders, pinned (D-496), the daily norm, the copies with restore (D-491, D-499). One quiet label «офис», the norm and the copies under it (D-519); the trouble of the files under the tick; a refused norm is said under its field, and what came of a restore under the copies |
| Terminal/TerminalHost.OfficeLine.cs, TerminalPanel.Work.cs, SessionWork.cs, TerminalPanel.Signal.cs (OfficeLineLabel) | Terminal/TerminalHost+OfficeLine.swift, TerminalFrameView.swift | the release or card at the terminal (D-497, D-498): watched only while the window is open; links of closed sessions go when the watch starts; the name opens the page in the panel at the right of the terminal (D-590), the cross unlinks |
| Office/OfficeDocumentPage.cs, DocumentParts.cs | Office/DocumentPage.swift, DocumentParts.swift | the card or the release in the panel of the selection (D-579): its pairs in the one keys line, the red strip of a delete, the green strip of a held ship (D-591), the moment when the divisions light up one by one |
| Office/OfficeCardPage.cs | Office/CardPage.swift; AikoKit Office/OfficeDocuments.swift | the card (D-479, D-553): the properties as pairs, the description, the checklist with its bar, the comments. The words of dates are in the core (`OfficeCalendar`, OfficeDocumentsTests), where Windows keeps them in .NET cultures. A description and a comment take a new line with Option+Return, where Windows takes Enter and Shift+Enter |
| Office/OfficeDecisionPage.cs, LinkedField.cs, DeckProjects.cs, FolderCache.cs; DocumentParts.Linked | Office/DecisionPage.swift, LinkedText.swift, DeckProjects.swift, FolderCache.swift | the names in the words of a card that lead on (D-644): a card or a decision opens over the page in the panel and Esc gives the place back, a file opens in the editor. WPF has a Run with its own mouse and tip; SwiftUI has no tip for a part of a text, so LinkedText lays the words out once more to know the name under the mouse. A click into the description puts the caret at its end on the Mac, at the mouse on Windows; back from an opened page the panel stands at its top on the Mac, where it was left on Windows. Windows checks it in CardLinksTests, the Mac in `--try-office` |
| Office/OfficeReleasePage.cs, OfficeReleaseView.cs | Office/ReleasePage.swift | the release or goal (D-515, D-553), in the panel, whole in the main zone (D-595), and as a new release with its fields empty: the month, the waves (D-592), the goal, the criteria, the cards, and for a shipped one the summary and the feed |
| Terminal/TerminalHost.Office.cs (StartForCard, StartForRelease), the first message of StartIn | Terminal/TerminalHost+Office.swift, `start(in:kind:prompt:)` in TerminalHost.swift | a session for a card or a release in the first folder of its deck, linked to it at once (D-481, D-497) |
| Aiko.Checks/Office/OfficeSnapshot.cs (`--snapshot-office`) | Office/OfficeCheck.swift (`--try-office`) | the Office of two environments with made-up decks, in a temporary folder, or copies of folders named in AIKO_TRY_OFFICE. With a screen named, a picture: plan, month, card, release, whole, deck, months, adding, week, quarter, day, spend, search, archive, newdeck, light, work. With no value a run with real keys and mouse events over every screen. `--try-settings env1` shows the Office block of AIKO_TRY_OFFICE |
| Theme/ToolTip.xaml, Theme/Tips.cs | Tips.swift | the tip of every window, the island too: the dark ground, a hairline, square corners, the small text, one line or wrapped in 320. The icon of the menu bar keeps the tip of the system, as the tray icon of Windows does |
| Terminal/TerminalWindow.cs, WorkAreas.cs | Terminal/TerminalHost+Window.swift, Screens.swift | where the window stands on all screens: the place it was closed at, kept while a screen still has it, by the rule of WindowPlace in the core |
| Aiko.Checks/Terminal/SiteSnapshot.cs (`--snapshot-site`) | Terminal/SiteCheck.swift (`--try-site`) | the window on made-up projects for the pictures of the page of Aiko; both read the same scene.json and Office folders |
| Theme/Controls.xaml, ThinScrollBar | Terminal/ThinScroller.swift | the thin scroll bar of the terminal. Elsewhere the Mac takes the overlay bar of the system |
| Terminal/TerminalSurface.cs, PseudoConsole.cs, TerminalLoader.cs; their checks in Aiko.Checks: TerminalSnapshot.cs, TerminalHookCheck.cs, TerminalTabCheck.cs | Terminal/AikoTerminalView.swift, TerminalHost+Loader.swift, TerminalCheck.swift, PulseCheck.swift | the real terminal, on ConPTY and on SwiftTerm (D-360), with the loader until its first letter (D-368) and the copy of whole paragraphs (D-371) |
| Terminal/TerminalView.cs | Terminal/TerminalState.swift | what the window draws at one moment: Windows hands one record to the panel, the Mac publishes the parts to its SwiftUI views |
| Terminal/ShellBlocksView.cs, ShellFindBar.cs, ShellLinks.cs, ShellLaunch.cs, the shell part of TerminalSurface.cs; Assets/Shell/aiko.bash | Terminal/ShellBlocksView.swift, ShellLinks.swift (the find bar too), ShellLaunch.swift, TerminalHost+Shell.swift; mac/Shell/zsh; the check ShellCheck.swift (--try-shell) | a command line as blocks (D-363, D-412): the marks of the shell cut its output, Copy, Fold and Explain under the mouse, the search, Cmd+click on an address or a file, and the command Claude Code proposes for a line that starts with #. A full-screen program shows the real terminal and takes every key; the field under it waits (D-666, --try-full-screen on Windows). zsh, the shell of a Mac, gets Aiko's own startup files through ZDOTDIR, which read the person's first; bash gets aiko.bash as on Windows; another shell starts with no blocks |
| Terminal/TerminalColors.cs | Theme.swift (`terminalAnsi`), TerminalHost.swift | the sixteen colours of the terminal, each a token: the real terminal and the blocks of a command line draw from the one table |
| Terminal/TerminalEditor*.cs, ChoicePopup.cs, ProjectFiles.cs, TerminalPaste.cs; the check TerminalEditorCheck.cs | Terminal/EditorView*.swift, EditorTextView.swift, ChoiceList.swift, ProjectFiles.swift, TerminalPaste.swift, AikoTerminalView.swift; the check EditorCheck.swift (--try-editor) | the editor under the terminal, the list of "@" and Tab, and pictures and files pasted or dropped (D-354, D-362, D-369, D-370). The Mac check stops the text and the picture in the line of Claude Code and sends nothing to the model; Windows sends two short messages |
| Voice/Microphone.cs, LocalRecognizer.cs, WhisperNative.cs, CloudRecognizer.cs, ModelDownload.cs, VoiceDictation.cs, VoiceKey.cs, VoiceEchoLog.cs; TerminalEditor.Voice.cs; the voice part of Settings/TerminalPage.xaml(.cs) | Voice/*.swift (the check VoiceCheck.swift, --try-voice); Terminal/EditorView+Voice.swift; Settings/VoiceSectionView.swift | voice input (D-313…D-322, D-354, D-427): the mic through AVAudioEngine, whisper.xcframework of the same release on Metal, OpenAI Realtime with the key in the Keychain. The words show in the field itself while they come, where Windows lays a second text over it. The Mac check plays a recorded phrase in place of the mic |
| ClaudeSettingsFile.cs, BridgePath.cs | ClaudeSettingsFile.swift | Aiko's line in somebody else's settings.json, and where the bridge is |
| AikoHttp.cs, UpdateClient.cs, UpdateRun.cs, InstallId.cs, ReportedPeriods.cs | AikoHttp.swift | the one place that makes a URLSession, the version check and the daily count; both check the host of every redirect before following it |
| UpdateInstall.cs | UpdateInstall.swift | downloads an update and installs it once it passes. Windows wraps Velopack's `UpdateManager`; macOS hands the release folder, the key and this bundle to `UpdateInstaller` in the core. Velopack reports the percent on Windows; on macOS the redirect delegate in AikoHttp.swift watches the bytes of the zip |
| AppVersion.cs, Startup.cs | AppVersion.swift | the version from Info.plist, and the login item in place of the Run key |
| Faces/FaceDrawing.cs | FaceImage.swift | one face as a picture, for the settings window |
| ReleaseNotesRun.cs | ReleaseNotesRun.swift | the titles of the notes of a newer version from GitHub (D-397), through the guard of allowed hosts |
| Terminal/RowDrag.cs | Terminal/SessionListView.swift | a session dragged in its folder (D-400, D-401): the same numbers, the copy tilted with the shadow of cards, the pale place, the slide and the landing. The list keeps its order until the copy has landed |
| LanguageChoice.cs | AikoDelegate.swift, Settings/GeneralPageView.swift | which language Aiko speaks: the system one or the one the person chose |
| ShellDetect.cs | none | which shell Claude Code runs the status line with: Git Bash or PowerShell. Windows only: macOS has one, zsh (`ClaudeShellLookup`) |
| CrashGuard.cs | none | an error in a window is written down and Aiko goes on. Windows only: Swift cannot catch a trap, and macOS writes a crash report, which the gate of the Mac counts |
| GraphicsWarmUp.cs | none | Direct3D loaded on a second thread at the start. Windows only: WPF needs it, AppKit does not |
| Terminal/TaskbarButton.cs | Terminal/DockIcon.swift | the picture of the taskbar button and of the Dock icon (D-409, D-617, D-625): the rings of the tray on a dark plate, and the face in their place. The plate fills the icon on Windows and is 824 of 1024 on the Mac, the grid of Apple (`RingArt.plateShare`). The number is an overlay on Windows and a part of the picture on the Mac: the badge of macOS is always red. `--try-dock` checks it |
| Terminal/PinShortcut.cs, PinPainter.cs | none | the live picture on the pin of the taskbar (D-632). Windows only: the Dock icon is live on its own |
| Office/ShipSound.cs | Office/ShipSound.swift | the sound of a release that ships, mixed by FillMoment of the core (D-630) |
| Terminal/TaskbarPins.cs | none | the pins of the taskbar (D-418). Windows only: the Dock shows the picture of a running app kept in it too |
| Direct/*.cs | none | direct mode with the usage API. Windows only: on macOS Claude Code keeps the token in the Keychain, and Aiko does not read it (`DirectModeMac`) |
| Aiko.Checks/MouseInput.cs | `dragRowForCheck` in Terminal/TerminalHost+Window.swift | the real mouse for self tests; the Mac sends mouse events through the window |

`Scripts/make-app.sh` builds `build/Aiko.app`: one universal binary, the bridge inside as
`Aiko.Bridge`, the shim as `claude`, an ad-hoc signature.

Where it differs from Windows:

- **No card** (D-399, D-425): the menu bar icon and the island open the terminal window, as the
  tray icon and the island do on Windows. While the window is open Aiko has a Dock icon, the twin of
  the button on the taskbar, and the menu bar icon steps aside, as the tray icon does (D-410). The Dock icon shows the same rings and
  faces (`DockIcon`).
- **The cross** in the settings is a system symbol. The gear is the path of the user's own icon set,
  the same as in Tokens.xaml on Windows (BarMarks.swift).
- **The face is drawn, not handed over.** Windows gives the tray a picture, so a transition there is
  eight pictures; macOS draws the menu bar icon itself, so the island and the icon play the
  same smooth steps from one `FacePlay`.
- **Proof that it starts.** `AIKO_MAC_SELF_TEST=1` draws the icon, writes what it shows and quits
  after three seconds. `--try-terminal` opens the terminal window with a command line in a
  temporary folder and saves nothing. The island has its own doors, the twins of `--try-island` and
  friends: `--try-island` unfolds and folds it, `--try-drag` drags it to the left edge with the
  slot of the landing, `--try-face` plays a face. The Windows app has `--snapshot` as well, which saves a picture;
  over SSH a picture shows only the wallpaper, so nothing here draws one.

- **The settings have two doors of their own.** `--try-settings <page>` opens the terminal window
  at one page (`general`, `terminal`, `personality`, `privacy`, `setup`, `env1`, `env2`) and
  `--try-wizard <item>` at one checklist item. Both write down the menu and the state of every
  item, and quit after `AIKO_TRY_SECONDS`. Neither door saves anything.

## What macOS does differently in the settings

These are the places where there was nothing to copy, with the reason for the choice.

- **"Open the terminal window too" opens it at every start while Aiko starts at login.** Windows
  knows a start with Windows by its argument and opens the window only then (D-350). A login item
  of macOS starts the app the same way a person does, so on the Mac the switch shows only while
  Aiko starts at login and then works at each start.

- **The launch commands reach PATH through `~/.zshrc`.** Windows writes the user PATH in the
  registry and tells Explorer about it, and every new process sees it. macOS has no such place:
  `path_helper` reads `/etc/paths` and `/etc/paths.d`, which are the system's, so a folder under the
  home directory reaches a shell only if the shell's own profile puts it there (spike S4). Aiko
  writes one block into `~/.zshrc`, marked at both ends so it can be found and taken out whole:

      # Aiko: launch commands
      export PATH='/Users/someone/Library/Caches/Aiko/bin':$PATH
      # end Aiko

  The checklist asks before it is written and shows exactly that line and exactly that file, the
  same way the item above it shows the line it would add to `settings.json`. A copy of the profile
  stays beside it, and removal puts the file back: `ZshProfile.remove(ZshProfile.add(text))` is the
  text it started from, which has a case of its own and was also checked against a real 14 line
  `~/.zshrc`. Terminals that are already open keep the PATH they started with, as on Windows.

  The command folder itself is `~/Library/Caches/Aiko/bin`, where the shared layout puts it (D-250).
  macOS may empty Caches; "Add to PATH" in the checklist builds the folder again, and the block in
  the profile costs nothing while the folder is missing.

- **The marketplace and the persona plugins are under `~/Library/Caches/Aiko` too**, for the same
  reason: they are what Aiko makes for itself and can be made again. The skills plugin ships inside
  the bundle at `Contents/Resources/plugins/aiko` and is copied into the marketplace folder only
  when a file of it changed, as `SkillShelf` does on Windows.

- **"Open Claude Code" writes a script and lets Terminal run it.** Windows starts `claude.exe` and
  the system gives it a console. A GUI app on macOS gets no terminal at all, and telling Terminal
  what to run by AppleScript needs the Automation permission and a prompt nobody asked for. So Aiko
  writes `open-claude.command` into its own folder — `cd`, the config folder variable, `exec claude`
  — and hands it to Terminal with `open`. That needs no extra permission, and the file is written
  again every time and safe to delete. With the card gone the button
  goes with it; Claude Code now opens in the terminal window of Aiko.

- **"Signed in" is read from `.claude.json`, not from a file that is never written.** Claude Code on
  macOS keeps its token in the Keychain, so `.credentials.json` is not there even for a folder in
  daily use (checked 2026-09-18 on macOS 15.7, against two folders whose accounts were signed in).
  Aiko will not read the Keychain — that would be storing somebody else's token by another name —
  so the answer comes from the account block Aiko already reads for the plan. `SignedIn` holds the
  rule for both systems. It is a weaker signal: a folder whose token has expired still names its
  account. That is the right way round here, because a checklist that could never say "connected"
  would stop somebody setting Aiko up at all, which is what the first live run on a Mac ran into.

- **The updater is Aiko's own.** Velopack is Windows only, so `UpdateInstaller` downloads the
  zip, checks it against the signed list and swaps the bundle. The general page shows the same
  one line and one action as on Windows. The daily check, the two consent switches and the count
  are the same.

- **Starting at login** is `SMAppService.mainApp` in place of the Run key. It needs a real bundle:
  a binary run straight out of `.build` cannot register, and then the switch says off and saying
  yes only writes a line in the log.

- **A zsh function that shadows a command is left alone.** Windows offers to take a `function claude`
  out of the PowerShell profile (D-167), because that function is usually something a tutorial told
  the person to add. On macOS the shim is on PATH and a shell function that hides it is the person's
  own choice; the checklist has no such item, and `PowerShellProfile.cs` stays unported.

- **The memory block draws its icons with SF Symbols.** Windows draws the lock, the pencil and
  the trash can from the paths of the slayumind set. The Mac window already uses SF Symbols for
  its small marks, so the block uses `lock`, `lock.open`, `pencil` and `trash`. The meaning is the
  same: a closed lock is a pinned fact.

- **The add form keeps what was typed when the category changes.** Windows builds the form again
  on every click and the two fields come back empty. SwiftUI keeps the same form, so the text
  stays.

- **`MemoryStore.swift` repeats the lock and the write of `aiko-bridge/Disk.swift`.** The bridge is
  a program of its own and the app cannot see its files, and AikoKit does not touch the disk. The
  two must stay the same: `flock` on `memory.json.lock`, 80 tries 25 ms apart, a temporary file and
  `rename`, and `.bad` for a file that was not a memory.

Not there yet: signing for release. Direct mode is Windows only (`DirectModeMac`).

## Names that had to change

`for` and `default` are keywords in Swift. `SnapshotName.For` is `forConfigDirectory`,
`BridgeCommand.For` is `forPath`, `IslandReveal.For` is `showFor`, and
`EnvironmentSettings.Default(userProfile)` is `defaultEnvironmentIn(_:_:)`.

`in` is a keyword too: `MemoryFile.In(category)` is `inCategory(_:)`.

`Binding` is `FolderBinding`. SwiftUI has a `Binding` of its own, and a module used beside it must
not export that name: every `@Binding` in the app became ambiguous the day the settings window
arrived.

## Where the two cores take different arguments

The Windows core builds paths with `Path.Combine` and `Path.TrimEndingDirectorySeparator`, which
follow the machine the code runs on. That is enough for a program that ships on Windows only. The
Swift core has to spell a Windows path and a Mac path alike, so these take a `PlatformConventions`
where the C# ones do not: `ClaudeConfigFolder`, `ClaudeInstall`, `ProjectBinding`, `ShimLaunch`,
`SettingsJsonPatch`, `SessionReminder.messageFor`,
`EnvironmentSettings.first/second/extras/defaultEnvironmentIn` and
`EnvironmentEdits.forNewBinding/canRemove/remove`. Passing `.windows` reproduces every xUnit case
exactly, which is what the Swift tests do; the Mac app passes `.macOS`.

`PlatformConventions`, `AikoFolders`, `AikoMarketplace`, `CommandLinks`, `RealClaude`,
`UserPathList` and `BridgeCommand.isAiko` take the platform in both cores.

## Differences we could not avoid

- **A session that did not start.** Windows names the error code of `CreateProcess` and offers "Open the
  log". SwiftTerm on the Mac reports no such code: a program that cannot start ends at once and shows as
  stopped, with "Continue".
- **Time.** `DateTimeOffset` counts in 100 ns ticks; Swift `Date` counts in seconds as a double.
  Every value the tests use is exact in both. `ResetCountdown` and the pace estimate cut at the
  same tick as `TimeSpan.FromSeconds` does.
- **A reset time with a fraction** is read down to the second in both cores now, with the same test
  case. Before the fix `JsonElement.GetInt64` threw out of `StatusLineReport.FromJson` on Windows and
  the whole status line was lost, while Swift returned an empty report.
- **A repeated key.** `JsonDocument` reads the last one; `JsonNode` throws. Swift always reads the
  last one.
- **A lone surrogate** (`"\ud800"`) makes the Windows parser throw `InvalidOperationException`;
  Swift reads it as broken JSON, so the file counts as "no data".
- **Escaping.** The writer repeats both encoders of System.Text.Json: the relaxed one (letters of
  every language stay readable, control, separator, private use and unassigned characters, the
  byte order mark and everything above the basic plane are escaped) and the strict default one
  (everything but printable ASCII, plus the HTML characters). Checked against .NET 10 output for
  ASCII, Russian, Japanese, control characters, the byte order mark and an emoji. The strict
  encoder also escapes the plus of a time offset, so both cores write
  `"2026-09-12T12:00:00+00:00"` into a snapshot file; a case in each suite pins it.
- **The end of a file.** The Windows core writes `Environment.NewLine`, which is `\r\n` there.
  The Swift core writes `\n`, as .NET does on macOS. Apart from those line ends, the files both
  cores write are the same byte for byte: the persona manifest, hooks.json, persona.json, the
  versioned plugin manifest, the activity file and the hook answer were compared by SHA-256
  against .NET 10 on 2026-09-17, and so were all 56 face pictures and every persona prompt.
- **SHA-256** comes from CryptoKit. Foundation has no hash of its own, and a hand written one
  would be a second thing to trust.
- **Reading a time.** `DateTimeOffset.TryParse` reads many shapes, including ones that depend on
  the machine's language. Swift reads ISO 8601 only: a date, a time, an optional fraction and an
  optional offset. Everything Aiko itself writes is in that shape.
- **An enum in a file.** `Enum.TryParse` also accepts a number that no member has, and a list
  separated by commas. Swift takes the names and the numbers that exist, and nothing else.
- **Sorting text.** `StringComparer.OrdinalIgnoreCase` compares code unit by code unit; Swift's
  `caseInsensitiveCompare` folds case the Unicode way. The lists these rules sort — folders,
  commands, environment names — agree on everything the tests hold. Only a pair that differs by a
  letter outside ASCII could come out in another order.

- **A key in a message, and the first person.** Windows asks a regular expression with `\w` and
  `RegexOptions.IgnoreCase`. `NSRegularExpression` has another `\w` and reads a letter above the
  basic plane as one character, where .NET sees two halves that are not letters. So
  `MemoryRules.keyMatches` and `MemoryNudge.applies` walk the message one UTF-16 unit at a time,
  with the .NET meaning of a word character and of the same letter in another case. Both were
  compared with .NET 10 for every unit of the basic plane on 2026-10-11. On the same day the two
  cores were given the same inputs and their 668 answers were compared: the rules text, the tool
  list, the replies, the hook outputs and the files, which were the same apart from the line ends.
- **A category or an id in another case.** `OrdinalIgnoreCase` folds every letter; Swift folds A to
  Z only. The words compared this way are `you`, `work`, `projects`, `interests` and `F12`, and no
  letter outside ASCII turns into one of theirs in .NET: the long «ſ» and the Kelvin sign were
  tried in both cores and are refused by both.

## Not ported, on purpose

Together these are the 14 cases the Swift suite does not have, less the one case it has and the
Windows suite does not (the folders `FileManager` hands this Mac).

- **PowerShellProfile.cs** — 6 cases in ShimTests. It reads and rewrites a PowerShell profile so
  that a `function claude` in it stops fighting the shim. macOS has no such file, and a zsh
  function is not the same problem: the shim sits in PATH, and a shell function that shadows it is
  the person's own choice.
- **WindowsGitBash.cs** — 8 cases in ClaudeShellLookupTests. Git Bash only exists on Windows. On
  macOS `ClaudeShellLookup` is always asked with no path, so it always answers with the fallback
  shell of the platform, `/bin/zsh -lc`.
