<img src="assets/logo.svg" alt="" width="72">

# Aiko

**One place to work with AI agents.**

Aiko is a persona that sits above your agents and models. She remembers you across sessions and
accounts, gives every session the same skills, and shows how much of your limits is left.
The model is a resource: when a better one comes out, Aiko gets better too.

The goal is one window for agent sessions, your projects and your limits.

That window is here, on Windows and on macOS. Real Claude Code and Codex sessions and command lines run
in it, grouped by account and project folder, with the limits of each account in the header. Close the
window and the sessions keep working. Aiko stays by the clock on Windows or in the menu bar on macOS,
or as an island at the top of the screen, and shows the limits and the sessions that wait for you.

Free and open source. Not affiliated with Anthropic or OpenAI.

## Why two accounts

Many people have a work account and a personal one, in separate Claude Code folders. `/usage` shows
only the account you're in. Aiko shows both side by side. An environment is a name you choose and
the Claude Code folder behind it.

Environment 1 is always the `.claude` folder in your home: the VS Code panel, Claude Desktop and a
plain `claude` use it too. Environment 2 has a folder of its own, such as `.claude-work`. On the first
run a checklist finds the folders you already have or makes a new one. You sign in through Claude Code
itself, so Aiko never sees your password or token.

## Launch commands and project folders

If you want, Aiko adds a command for each environment. `aiko-work` starts Claude Code in the work
account from any folder, in PowerShell, cmd and Git Bash. The name is up to you.

You can also bind project folders to an environment. A plain `claude` in `D:\work`, or in any folder
inside it, then starts the work account, and every other folder gets the default environment. A
command wins over a binding, and Claude Code reminds you when the two don't match.

For this, Aiko puts a small `claude.exe` of its own first in your user PATH. It picks the account and
starts the real Claude Code. If your PowerShell profile has functions that switch accounts, Aiko can
turn them off, since they would hide the commands. It keeps a copy of the profile.

JetBrains IDEs take `claude` from PATH too, but nobody has tried Aiko with them yet.

## Aiko's personality and skills

Turn on the personality for an environment, and Claude Code sessions there talk as Aiko: an indie game
developer who works next to you. You pick how loud she is, from Quiet to 無双, and the settings show a
sample answer for each level. She stays quiet where it matters: code, commits, files, pull requests,
error explanations, security warnings, dangerous actions and bad news are written in a plain neutral
voice. The switch works in new sessions; open sessions finish the way they started.

Every environment also gets a working agreement, with the personality or without it. At the start of
each session the agent reads how you work together: which language goes where, plain text, nothing
pushed, released or sent to people without your yes, the plan in the Office, the stages of the work.
A project's own CLAUDE.md can add to it or make it stricter.

With the personality also come twenty skills, with one switch for all of them. They live in one
plugin called `aiko`, so you call a skill by its full name. The agent sees all of them and starts the
one that fits the task; you can also type its command.

**Project management**

| Skill | What it is for |
|---|---|
| `/aiko:copy` | UI text, READMEs and release notes that read as written by a person, in Russian and English |
| `/aiko:interface` | any web interface that looks designed for its product: the product's own look, an audit, every state at real widths, motion and reactions |
| `/aiko:docs-hygiene` | a state file built from measured facts, a decision log, duplicates and contradictions found |
| `/aiko:release-gate` | a check before a release: GO or NO-GO, irreversible changes, rollout and rollback |
| `/aiko:work-cycle` | work from a goal to a release: the stages, which decisions come to you, debugging, polish and the weekly review |
| `/aiko:git-flow` | commits, branches, versions and tags by one set of rules, a version bump only at release |
| `/aiko:research` | facts for a decision that can be checked: quotes, checked links, a second look |
| `/aiko:calendar` | a day planned around Google Calendar, free time found, events added after your yes |
| `/aiko:drive` | documents from Google Drive read into the work, project files put onto Drive |
| `/aiko:envoy` | an errand to a colleague in a work chat: Aiko talks to them herself and brings back what is outside the task |
| `/aiko:roadmap` | a shared roadmap for several teams: domains and owners, releases in month windows, one queue to the team everyone needs |
| `/aiko:pulse` | a weekly count of how much people discuss your topics on Reddit, Hacker News, Bluesky, Telegram and Wikipedia, read-only |

**Game development**

| Skill | What it is for |
|---|---|
| `/aiko:gamedesign-research` | one game mechanic across 30-40 games, with an illustrated review and playable stands |
| `/aiko:balance` | a game's numbers priced in one anchor: progression curves, classes, item tables checked for outliers |
| `/aiko:playtest` | a game checked with numbers: the same test scene before and after a change |
| `/aiko:polishing` | a polishing round on work you have already seen: your comments, a set number of questions, and fixes, each one measured |
| `/aiko:blender-to-unity` | meshes from Blender into Unity without mirrored or rotated surprises |
| `/aiko:texturing` | ready files for textures: a size that fits the camera, and sheets to paint over |
| `/aiko:glb-for-web` | a Blender model as a `.glb` that web players show correctly |
| `/aiko:palette` | colours checked against a palette and fixed with the smallest change, in OKLCH |

The `calendar` and `drive` skills need the Google Calendar and Google Drive connectors, turned on in
Claude's connector settings. The `envoy` skill needs a connector to your work chat, such as Slack.

Aiko installs all of this as Claude Code plugins from a marketplace on your own computer, so nothing is
downloaded. Your own plugins, output style and settings stay as they are. If you set your own output
style, the settings page tells you that the personality's style wins while it is on.

Aiko's face is her icon in the tray, in the menu bar and on the island, a small drawing of her porcelain mask.
Where the personality is on, it changes for two seconds when a session starts working, waits for you,
finishes, fails or runs out of limit, and looks tired while one of your limits is at 75% or more.

The skills also work without Aiko:

```
/plugin marketplace add Slayumind/aiko
/plugin install aiko@slayumind-aiko
```

## Codex beside Claude Code

An environment can have an OpenAI account too. Connect it in the settings of the environment: Codex opens
the OpenAI page in your browser and signs you in itself, so Aiko never sees your password or token. From
then on the plus of a folder offers Claude and Codex, and you choose which of them opens a card.

A Codex session runs in its own CLI and gets the same Office, working agreement, skills and guard, and the
personality where it is on. Codex asks you once to allow Aiko's hooks; until then the window says what is
missing. With the personality
comes her memory, the same one Claude Code has, so what you told one agent the other knows. The limits come from the session files Codex keeps on
your computer.

Each environment has a Codex folder of its own, such as `.codex-work`. Your usual `.codex` folder and the
Codex app stay as they are.

## The Office

The Office is one plan for you and your agents. The window has two branches in its left column:
Agents, your conversations by environment, and Office, Ctrl+1 and Ctrl+2. On the Mac the keys use Cmd
in place of Ctrl.

- **Decks.** A deck is a product with releases or an area with goals, such as family paperwork. The
  decks of both environments are in one column.
- **Cards and releases.** A card moves along one row: Today, Tomorrow, This week, Later, Done. A
  release has a goal and acceptance criteria and moves along the months: this month, next month,
  later. A card can't be done while its checklist has open items, and a release can't ship while a
  criterion has no tick.
- **The Plan and the Dashboard.** The Plan shows the cards of the week by day, or the releases by
  month. The Dashboard shows what was done this week or in 90 days, what is planned, and where the limit went in 7 or 30
  days, from the logs of Claude Code that are already on your computer.
- **Agents in the Office.** In every environment the agent gets the Office tools. It adds and edits
  cards and ticks what it checked. A change to a release, the archive and deleting need your word,
  and only you ship a release.

On the first run Aiko asks whether to keep your plan in the Office. "Not now" writes nothing, and
you can turn the Office on later on the page of an environment. The Office of each environment is a
file in `~/Aiko/office-<environment>`. Aiko copies it once a day and keeps 30 days of copies.

## A question before a command that can't be undone

Aiko stops a few commands and asks you first, in any permission mode: `git push`, `git reset --hard`,
`git clean -f`, deleting a folder with everything in it, and deleting anything outside the project. In
the Aiko window an orange strip over the input says what runs, where, and what can't be undone. Y
allows it once, Ctrl+Y allows this kind of command until the session ends, N refuses and tells the
agent why. Without an answer in 30 minutes the command does not run. In a session outside the Aiko
window Claude Code asks you itself.

## How Aiko gets the numbers

Claude Code runs a status line command after every answer and passes it the limits. Aiko adds one
line to your Claude Code settings, so that command is Aiko's own small program. It keeps the
numbers and drops everything else. **This needs no token**, and nothing leaves your computer.

If you already have a status line, Aiko keeps it: your command still runs and its output still
shows.

The status line runs only in the Claude Code CLI. If you work in the VS Code panel or in Claude
Desktop, turn on **direct mode** for that environment, and Aiko asks the usage API itself. Direct
mode needs the account's access token, so it's off until you turn it on.
[PRIVACY.md](PRIVACY.md) describes exactly what happens with the token.

Direct mode is on Windows only. On macOS Claude Code keeps the token in the Keychain, and Aiko does
not read it, so there the numbers come from the status line and the CLI.

If you allow it, Aiko also counts how many copies run each day. It has its own switch on the
**Privacy** page, off by default and separate from the update check. The ID it sends changes every
day, so two days can't be linked to one person, and the rows are deleted after 90 days. That page
lists the six things that go, line by line; so does [PRIVACY.md](PRIVACY.md).

## What you need

- Windows 10 version 1809 or newer, 64-bit, or macOS 14 or newer.
- Claude Code 2.1.80 or newer. Older versions don't report limits.
- For the personality and the skills, a recent Claude Code: tested with 2.1.272.
- For Codex sessions, the Codex CLI or the Codex app and an OpenAI account: tested with 0.167 on Windows.
- A Claude.ai Pro, Max or Team plan. Enterprise accounts don't report limits.

## Install

Both downloads are on the same page: [Releases](https://github.com/Slayumind/aiko/releases/latest).

### Windows

Download the installer and run it. Aiko installs for the current user and needs no administrator
rights.

The build isn't signed yet, so **SmartScreen will warn you**. Choose *More info*, then *Run
anyway*. Every release comes with `SHA256SUMS.txt` and a build provenance attestation, and
[SECURITY.md](SECURITY.md) shows how to check them.

Signing is being set up, with free code signing from [SignPath.io](https://about.signpath.io) and a
certificate from [SignPath Foundation](https://signpath.org). The [code signing policy](CODE-SIGNING.md)
says what will be signed and who approves each release.

Windows 11 hides new app icons under the arrow next to the clock. Open the arrow and drag Aiko onto
the taskbar to see at once when an agent waits for you.

### macOS

Download `Aiko-<version>.dmg`, open it and drag Aiko into **Applications**. One file works on both
Apple silicon and Intel Macs. You need macOS 14 or newer.

The app is signed with an Apple Developer ID and notarized, so it opens the normal way. There is
nothing to allow in System Settings and no command to run. [SECURITY.md](SECURITY.md) shows how to
check the signature yourself.

## Remove

Press **Remove Aiko** on the **General** page of settings. It asks a second time, then takes
everything back: your status line and the session reminder, the plugins and their marketplace in
Claude Code, the launch commands, Aiko's folder in PATH, the shell profile, the startup entry and
Aiko's own folders. On Windows the uninstaller then removes the program; on macOS Aiko moves itself
to the Bin.

Your accounts and history stay in their Claude Code folders: Aiko never made them. On macOS the copy
of `~/.zshrc` that Aiko made before its first change stays too.

If Aiko remembers something about you, it asks whether to keep the memory. Keeping is the default:
the file `memory.json` stays in Aiko's settings folder, and Aiko finds it there if you install it
again. Untick the choice and the memory goes with the rest.

The Office stays too, unless you say otherwise. Its decks, cards, archive and copies live in
`~/Aiko/office-<environment>`, outside Aiko's own folders, and Aiko finds them there if you install
it again. Untick **Keep the Office** and those folders go as well. A folder you chose for the Office
yourself is never deleted.

On Windows you can also uninstall Aiko from **Installed apps**. That does the same, but it cannot
ask you anything, so it keeps the memory and the Office.

## Build it yourself

You need the .NET 10 SDK and nothing else.

```
git clone https://github.com/Slayumind/aiko.git
cd aiko
dotnet test Aiko.slnx
dotnet run --project src/Aiko.App
```

- `src/Aiko.Core` decides what to show: parsing, thresholds, countdowns, placement. It has no
  Windows code and no UI, and every part of it has tests.
- `src/Aiko.App` has the tray icon, the windows and the network. It draws what the core decided.
- `src/Aiko.Bridge` is the small program Claude Code runs as its status line, for the personality's
  hooks and to build the personality plugin.
- `src/Aiko.Shim` is the small `claude.exe` behind launch commands and project folders.
- `plugins/aiko` is the skills plugin, one folder per skill, with tests for their scripts (`node --test` and
  `python -m unittest`).

To change something, read [CONTRIBUTING.md](CONTRIBUTING.md) first. It also lists what Aiko won't do.

## Acknowledgements

Inspired by [notchi](https://github.com/sk-ruban/notchi), GPL-3.0. Aiko contains no code or assets
from notchi.

The typefaces are [Geist and Geist Mono](https://github.com/vercel/geist-font) by Vercel and
[Oswald](https://github.com/googlefonts/OswaldFont) by the Oswald Project Authors, under the
SIL Open Font License. The icons are [Uicons by Flaticon](https://www.flaticon.com/uicons), under the
Flaticon License, not under Apache-2.0. Other notices are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licence

[Apache-2.0](LICENSE), with [NOTICE](NOTICE).

"Claude" and "Anthropic" are trademarks of Anthropic PBC. "OpenAI" and "Codex" are trademarks of OpenAI.
Aiko is an independent project and isn't affiliated with, endorsed by or sponsored by either of them.
