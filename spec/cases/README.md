# Shared test cases

Rules that are data, not code: a table of inputs and the answer each one has. The xUnit tests of
`Aiko.Core` and the Swift tests of `AikoKit` read the same files, so a rule cannot change in one
core and stay as it was in the other.

Only rules that earn it live here. A rule with a shape (a name, a path, a command, a decision) and
many rows earns a file. A rule that needs a fake clock, a fake disk or a hand written object does
not: it stays a test in its own language. Reading a settings file is the clearest example of the
second kind — what is checked there is the defaults, the trip through the file and the schema
stamp, not a table (D-255).

| Folder | Rule |
|---|---|
| `platform-paths/` | what a program is called and every path built from that, on Windows, macOS and a made-up system (`PlatformConventions`, `RealClaude`, `CommandLinks`, `ClaudeInstall`, `UserPathList`, `BridgeCommand`, `ClaudeShellLookup`, `AikoMarketplace`) |
| `folder-layout/` | where Aiko keeps its files on Windows and on macOS (`AikoFolders`) |
| `launch-command/` | the command name of an environment, and what makes a command bad (`LaunchCommand`) |
| `shim-launch/` | which environment a start of Claude Code belongs to (`ShimLaunch`) |
| `hook-events/` | what a hook of the persona plugin says a session is doing (`HookEvent`, `ActivityRecord`) |
| `tray-mood/` | which face an event brings, which one Aiko has while nothing happens, which reset comes next and when she looks at the limits again by herself (`TrayMood`, `LimitSnapshot`) |
| `snapshot-name/` | the file name one environment reports into (`SnapshotName`) |
| `stored-file/` | what Aiko does with its own file after a read: use it, set it aside as .bad, or keep it from saves when it could not be read (`StoredFile`) |
| `snapshot-leftovers/` | temporary files of a bridge that Aiko removes when it starts (`SnapshotLeftovers`) |
| `update-manifest/` | a signed release manifest made with openssl (`UpdateManifest`) |
| `memory-keys/` | what may be a key of a fact, and when a key is found in a message (`MemoryRules`) |
| `memory-long/` | the long-term memory: what moves a fact there, its places, how it stands in the context, and the facts a message brings once in a session |
| `memory-nudge/` | which messages speak in the first person and get the memory note (`MemoryNudge`) |
| `memory-limits/` | how long a fact may be with its meaning and keys (`MemoryRules`) |
| `agent-account/` | where the program of Codex is found, the folder that keeps the sign-in of an environment, and what the settings say at every stage (`AgentAccounts`, `AccountLine`) |
| `agent-description/` | an agent known only by its description: how it starts and comes back, what its tools do, and which descriptions are broken (`AgentDescription`, `AgentLaunchPlan`) |
| `agent-limits/` | the limits of Codex from the file of its session, which agent is in use (D-675), which one an environment and the tooltip show, and the rows of the panel of Spend (`CodexJournal`, `LimitBadge`, `AccountView`) |
| `agent-persona/` | which session of an agent beside Claude Code gets the persona of Aiko by its start hook (`AgentPersona`) |
| `codex-session/` | a session of Codex: the settings its start brings, what its hooks and its title say, the sign both bring to the tab, what the guard prints for it, and whether its hooks are reviewed (`AgentLaunchPlan`, `TerminalEvent`, `TerminalPulse`, `GuardHook`, `HooksReview`) |
| `launch-plan/` | the arguments and the environment of the Claude Code a conversation starts (`AgentLaunchPlan`) |
| `limit-badge/` | which limit the title bar of the terminal names (`LimitBadge`) |
| `limit-glitch/` | how often the names of an environment near its limit glitch, by step (`LimitGlitch`, D-614) |
| `shell-ask/` | what a command line asks Claude Code and how it reads the answer, and the link under a Ctrl+click (`ShellAsk`, `ShellLink`) |
| `shell-screen/` | how the output of a command line is laid out and cut into one block per command by the marks of shell integration, from real recordings of three shells (`ShellScreen`, `ShellBlocks`, `VtParser`) |
| `notices/` | which change of a session plays the sound, and the counts and the one sign of the tray and the taskbar button (`Notices`, `SessionCounts`) |
| `fill-moment/` | how the divisions of a bar light up one by one, which of them sound and with which note, and when the reward comes as a release ships (`FillMoment`, D-630) |
| `taskbar-button/` | what the middle and the corner of the taskbar button of the terminal window show, and which app id the window takes so that Windows draws it (`ButtonLook`, `TaskbarIdentity`); Windows only, the Mac has no taskbar button |
| `window-signal/` | which state colours the terminal window: a question, a limit near its end, a stopped session or work |
| `voice-tint/` | the colour of the voice of the personality in the terminal output |
| `window-zoom/` | the steps of the zoom of the terminal window and the font of the terminal at each (`WindowZoom`) |
| `branch-chips/` | the chips of the left column of the window: the face of the Agents chip, one sign and the number of all who wait, the row of the tip, the limit in three steps from 50 %, 75 % and 90 % (D-608), what stays on a narrow chip and the words of the title bar (`BranchChips`, D-595) |
| `card-links/` | the links in the words of a card: the cards, decisions and files they name, the cards that name this one, and the decisions of a log (`CardLinks`, `DecisionLog`, D-644) |
| `board-step/` | ↑ and ↓ on the Plan, a deck and the dashboard: the neighbour row in the order a person reads the board (`BoardStep`, D-585) |
| `card-words/` | the words of the limits in both languages: the name of a window, the percent, the word of a tone, the reset, the pace and how fresh the numbers are (`CardText`), and who waits for the person in the tip of the icon (`TrayText`) |
| `count-query/` | the query of the daily version check: the version only with counting off, six fields with it on (`CountQuery`) |
| `deck-folder/` | where a session of a deck starts and which deck a folder belongs to: the first folder of the deck or the Office folder, the deepest folder wins (`OfficeRefs.SessionFolder`, `OfficeRefs.DeckOfFolder`) |
| `claude-md-exclude/` | the line in `claudeMdExcludes` that keeps the CLAUDE.md of environment 1 out of a second environment, and how the list is patched (`ClaudeMdExclude`, `SettingsJsonPatch`) |
| `redirect-headers/` | which headers go on after a redirect: a token stays with its host (`RedirectHeaders`); Windows only, the Mac sends no token |
| `log-paths/` | a line for the log without full paths (`LogText`), for the logs of both platforms |
| `file-mention/` | the files that "@" offers in the field: where the word starts, which files, in which order, what the field becomes (`FileMention`) |
| `conversation-file/` | a conversation of Claude Code read from the start and the end of its file, for the palette of sessions (`ConversationFile`) |
| `conversation-saved/` | whether an agent saved a conversation, by the path of its description: an empty path or id is not saved, a folder that cannot be read is unsure (`ConversationSaved`) |
| `session-search/` | what the palette of sessions finds, in three groups (`SessionSearch`) |
| `text-match/` | how the lists of the terminal match what is typed, and the quick pick of a folder for a new session (`TextMatch`) |
| `terminal-title/` | what a session does, read from the title the terminal shows (`TerminalTitle`) |
| `checklist-keys/` | the checklist of the first run in the language of the series: the sign of an item by its state, the keys line with and without every answer, and the verb of a pair from the words of a button (`ChecklistKeys`, AIKO-664) |
| `series/` | the shared parts of the screens of the series: the state signs and their colours, the steps of brightness of a progress, the divisions of a column of a flat bar, the hold that confirms a delete or a close and its key after it (`StateSigns`, `StepBars`, `HoldToConfirm`, `SpentHold`, D-551, D-552, D-557) |
| `face-shuffle/` | the next mood of the chibi in the first run and on the Personality page for a roll (`FaceShuffle`, D-656, D-669) |
| `input-map/` | one key per action on every screen: the key of each action and the actions each screen offers, no two on one key (`InputMap`, D-567) |
| `pane-widths/` | the width of a side panel: what it shows in a window, where a drag of its line ends, the pair of Ctrl+B in the keys line and the widths kept in `terminal.json` (`PaneWidths`, `TerminalSessions`, D-560) |
| `office-route/` | where a tool call of the Office works: the environment it names or the one of its deck, and the calls that answer from every environment (`OfficeRoute`, D-563) |
| `document-keys/` | the keys line of a card or a release in the panel: which pairs, which are ready or wait with a count, the key that does each, the words of the red strip before a release goes, and the line of a linked session (`DocumentKeys`, D-553, D-585) |
| `terminal-events/` | what a hook of the terminal says a session is doing (`TerminalEvent`) |
| `terminal-copy/` | text copied out of a terminal: rows wrapped by the width joined again, the shared indent gone (`TerminalCopy`) |
| `editor/` | what a key does in the editor under the terminal, what a send writes, the history of a command line and Tab for a path (`EditorKeys`) |
| `release-notes/` | the titles of the notes of a newer release, read from GitHub (`ReleaseNotes`) |
| `terminal-keys/` | what Ctrl and a key do in the terminal window, with Shift or without, and when the key is left to the program (`TerminalKeys`); Ctrl on Windows, Cmd on the Mac |
| `terminal-sessions/` | the list of sessions as the file `terminal.json`: adding, closing, moving, and what a broken file reads as (`TerminalSessions`) |
| `session-name/` | the name of a session with an empty name field, and how a name and a folder are kept (`SessionName`) |
| `terminal-window/` | the rows of the list of sessions, the process to stop before a fifth one starts, where the window opens and what is chosen in it, and when a new window opens on the dashboard (`SessionRows`, `ProcessCap`, `WindowPlace`, `TerminalWindowModel`) |
| `transcript-path/` | where that file is (`TranscriptPath`) |
| `file-link/` | which words look like a file with a line, which files the system would start, and where a link leads (`FileLink`, `LinkTarget`) |
| `voice-input/` | what a press, Esc and the mic do to a recording, and what the line under the input and the mic button show (`VoiceInput`) |
| `dictation/` | which words of a recording are confirmed and which are the grey tail (`DictationText`) |
| `voice-hint/` | what the recogniser is told before it listens, which files of a session it hears of, and in which language (`VoiceHint`, `FileTouch`) |
| `voice-model/` | where the speech models come from, which one a setting names, when each engine is ready, and how an OpenAI key is checked and shown (`VoiceModel`) |
| `dictated-mark/` | the mark that a message was dictated, and when the agent hears about it (`DictatedMark`) |
| `office-checklist/` | which lines of a card are its checklist, and how a tick, a removal and a new item change the text (`Checklist`) |
| `office-backups/` | which daily copies of the Office are made, removed and offered back, and the copy a restore makes first (`OfficeBackups`) |
| `office-read/` | how office.json reads: a null or missing key gives the default of the model, a daily norm of 0 or less gives 5 (`OfficeFile`) |
| `office-save/` | what a change of the Office writes: a spoiled file only for a real change, the free .bad name, the file that takes the moved cards first (`OfficeFile`, `OfficeArchiving`) |
| `office-deck-code/` | the code of a new deck, made from its name (`OfficeDecks`) |
| `office-deck/` | a new deck and an edit of one: the agent needs the owner's word, an edit keeps the code and the cards (`OfficeCards.AddDeck`, `OfficeCards.EditDeck`) |
| `office-release/` | a release ships only with every criterion ticked, a shipped one takes no tick; a deleted release leaves its cards in the deck (`OfficeReleases`) |
| `office-day/` | the roll to a new day and week, repeating cards that come back with an open checklist, a skip, the start of a repeat, and the must mark only the owner takes out of Today (`OfficeDay`) |
| `office-place/` | a status by hand, a card let go on the deck screen and a card restored from the archive, with the checklist rule of done (`OfficeCards.Place`, `OfficeBoard.Drop`, `OfficeArchiving.Restore`) |
| `office-sessions/` | a session linked to a card or a release, the card it takes next, whether the panel at the terminal stays, and the links of closed sessions (`OfficeSessions`) |
| `office-day-plan/` | the proposal of "plan the day" within the norms of all environments (`OfficeDayPlan`) |
| `office-consent/` | the yes to the Office: the step «Офис» of the checklist for every environment, the switch of one environment with its parked folder, and the answer for a file from before the question (`OfficeConsent`, `OfficeFolders.Ensure`, D-601) |
| `office-dashboard/` | the dashboard: the boards of the 7 days and the 90 days window, the summary of today, the selection, the roll, how long a thing waits and the heights of the columns on whole pixels, the panel that takes the whole stage in a narrow window, measured by the width the panel asks for (`OfficeDashboard`, `DashSelection`, `DashWaiting`, `DashHeights`, D-550) |
| `spend-journal/` | the spend journal: the counters a log of Claude Code gives, once per answer and from the place the last reading stopped, the deck by folder and the release by the link of the session, the weight by price, the window of days, one row for each release of an environment and the words of a weight (`SpendReader`, `SpendJournal`, `SpendBoard`, D-556) |
| `office-first-deck/` | an Office with no deck in any environment, where the column, the Plan, the dashboard and the keys line say how to make the first deck (`OfficeDecks.NoneIn`, `OfficeDecks.NewDeckPair`, D-602) |
| `office-decks/` | the register of decks and the deck screen: counts, «сейчас», groups by release with the shipped ones folded, where a dragged card lands, the selection, Esc and the keys lines, a deck by months and the weights of the column of decks (`OfficeDecks`, `OfficeBoard`, `DeckSelection`, `DeckMonths`, `DeckWeights`, D-554, D-595) |
| `office-plan/` | the Plan: the boards of both scales, the selection, the change of scale and the moves of a drag (`OfficePlan`, `PlanSelection`, D-549) |
| `office-search/` | the search of the title bar: what it finds in conversations, releases, cards and the archive of two environments, the filter, the arrows, Esc and the keys line (`SearchFinding`, `SearchMoves`, D-555) |
| `office-roadmap/` | the roadmap column of a release by its month, and when it is overdue (`OfficeReleases`) |
| `office-start/` | the text of the Office hook at session start: the question or, after /compact and resume, the word to go on, and the work of a session linked to a release or a card (`OfficeStartText`, `OfficeWorkNow`, D-547) |
| `office-text/` | which titles, descriptions and comments the agent tools warn about, and how a card reference is read (`OfficeText`, `OfficeRefs`) |
| `office-waves/` | the waves of a release (D-592): who may add, rename, delete and mark them live, the cards laid into them and out, a deleted wave leaving its cards in the release, the groups of a release by waves (`OfficeWaves`) |
| `deck-move/` | a deck moving to the Office of another environment: who may move it, new numbers for its cards and releases, its archive, blockers and session links (`OfficeDeckMove`) |
| `release-feed/` | the feed of a shipped release: its done cards in the order they were done, the line of what each changed, and the draft of notes made from it (`ReleaseFeed`, AIKO-626) |
| `command-guard/` | the commands the hook of Aiko stops before they run in any permission mode (D-594): git push, git reset --hard, git clean (with -f or without it), a recursive delete and a delete outside the folder of the project, in Bash and PowerShell (`CommandGuard`). A known limit: an alias from the settings files of git (`p = push` in ~/.gitconfig, then `git p`) is not stopped, because the guard does not read the settings of git |

A path in these files is written for the platform the case names. Windows cases keep the
backslashes people have on their disks today.
