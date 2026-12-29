# What a check does to the computer it runs on

Read this list before you start a `--try-*` check on a computer somebody works on. A check is in
one group, the strongest that fits. A new check gets a line here; `CheckMannersTests` looks after it.

All of them run in a home of their own, made up or a copy: the settings of Aiko stay as they are.

## Takes the mouse

Ask the person first, every time. The check moves the real mouse and clicks for a few seconds, and
a window of Aiko stands on top. A click or a key can land in the window of somebody else.

| Check | What it does |
|---|---|
| `--try-settings` | clicks in the settings and presses real keys |
| `--try-island` | drags the island to the left edge |

## Costs money or limits

Ask first too. The programs in these checks are real, and so are the accounts.

| Check | What it does |
|---|---|
| `--try-terminal` | opens the terminal window on the screen, with real sessions |
| `--try-editor` | talks to Claude Code on Haiku, off the screen |
| `--try-terminal-hooks` | talks to Claude Code on Haiku, with no window |
| `--try-voice-cloud` | sends a recording to OpenAI with `OPENAI_API_KEY` |

## Changes what you name

The check writes to the folder or the file in its arguments. Give it a copy.

| Check | What it changes |
|---|---|
| `--try-access` | adds the status line to a folder of Claude Code |
| `--try-restore` | takes the parts of Aiko out of a folder of Claude Code |
| `--try-plugin-removal` | takes the plugins of Aiko out of a folder of Claude Code |
| `--try-skills` | installs the skills into two folders |
| `--try-direct-expired` | puts false credentials into an empty folder and removes them |
| `--try-profile` | turns functions of a PowerShell profile off and on |
| `--try-pin` | puts an icon into a shortcut |

## Seen on the screen

The mouse stays free, but a window or the island shows for a moment. Those with a star can also
take the keyboard from the person: a key they press may go to the check.

| Check | What is seen |
|---|---|
| `--try-shell` * | the whole app: an icon in the tray, the window, the menu, the island |
| `--try-stop` * | the window of the terminal, several times |
| `--try-full-screen` * | the window with a command line where less and vim run, for about ten seconds |
| `--try-keyline` * | a window on top, in the corner |
| `--try-ground` | a window in the corner, red for a moment |
| `--try-landing` | an island that goes to the bottom edge |
| `--try-unfold` | an island at the top that opens and closes |
| `--try-slot` | the place of a landing at the bottom, for three seconds |

## Off the screen, but takes the keyboard or the clipboard

| Check | What it takes |
|---|---|
| `--try-first-run` | the keyboard, for a moment |
| `--try-look` | the keyboard, for a moment |
| `--try-office-keys` | the keyboard, while it runs |
| `--try-shell-view` | the clipboard; what was there is put back after |

## Quiet

No window on the screen, nothing taken from the person.

| Check | |
|---|---|
| `--try-activity` | `--try-calm` |
| `--try-claude` | `--try-column` |
| `--try-commands` | `--try-crash-guard` |
| `--try-first-run-sheet` | `--try-idle` |
| `--try-island-moves` | `--try-office-store` |
| `--try-pixel-circle` | `--try-pty` |
| `--try-rename` | `--try-row-close` |
| `--try-shell-blocks` | `--try-steady` |
| `--try-stopped` | `--try-surface-leak` |
| `--try-tab` | `--try-voice` |

## Doors in the window

What a check does to the computer lives here, in `Aiko.Checks`: the real mouse, made-up sessions, pictures.
A member named `…ForCheck`, `…ForSnapshot` or `Try…` stays in `Aiko.App`: it reads or sets the private
state of its class, and moving it out would open that state to the whole window. A test fails when no
check and no test uses such a door.
