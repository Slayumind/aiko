# Privacy

Aiko shows how much of your Claude Code and Codex limits is left. This page lists what it reads, what
it sends and where it keeps things.

Aiko has no analytics service and no crash reporting service. It counts how many copies run each
day, and only if you allow it: see **Counting** below. That count has its own switch, separate from
the update check.

## What Aiko reads

Everything here stays on your computer unless **What Aiko sends** says otherwise. Where a file is
kept is listed in **Where Aiko keeps things**.

- **The numbers Claude Code reports.** After every answer Claude Code passes Aiko's status line
  command a small piece of JSON. Aiko keeps only the limit percentages and their reset times. The
  working folder, the session ID and the transcript path in the same JSON are dropped and never
  written anywhere.
- **The Claude Code settings file**, to add its lines and keep yours. Aiko copies the file before
  the first change.
- **Which folders look like Claude Code accounts**, by their names and dates. Aiko only checks that
  the credentials file exists and doesn't open it.
- **Whose account a folder belongs to.** Aiko reads the email address, the plan and the organization
  from `.claude.json` and shows the email and the plan, so you can tell your environments apart. It
  never writes them to a file or the log and never sends them.
- **Whether Codex is signed in.** In the settings of an environment Aiko runs `codex login status` and
  reads only whether it succeeded. When you connect an account, Aiko runs `codex login`, and you sign
  in at OpenAI in your browser. Aiko never opens the files Codex keeps and never sees its token.
- **What a Codex session gets from Aiko.** When you start one in Aiko's terminal, Aiko gives it the
  working agreement, the skills, the guard, and the Office where you turned it on, for that run only.
  It also gives the personality and the memory, where the personality is on in the environment, and
  tells Codex to read the `CLAUDE.md` of the folder when there is no `AGENTS.md`. What the model reads
  there, the memory too, goes to OpenAI, as the rest of the session does. Aiko asks Codex itself
  whether you allowed its hooks, and looks for a saved conversation by the name of its file, without
  opening it. On Windows Aiko also runs one empty command in Codex's sandbox, to see whether that
  sandbox works on your computer.
- **What your Codex limits are, and what Codex spent.** Codex keeps a file of every session in the folder
  of the environment. Aiko reads the end of the newest ones for the percentages, their reset times and
  the end of a limit, and keeps them in memory. For the Spend view it reads the token counts of each
  answer, the model and the folder, as it does for Claude Code. Your messages and the answers in the
  same file are not kept.
- **The access token, in direct mode only.** See **The token**.
- **Session events, where the personality is on.** A hook reads the kind of event (working, waiting
  for you, finished, failed, ended), the session ID and whether the session runs outside Aiko's
  terminal. It keeps the state, the time and that mark in a small file per session, named by a hash of
  the ID. The prompt, tool input, paths and answers are not read. The file goes away when the session
  ends; files older than a day are removed when Aiko starts.
- **Which session heard about its limit, where the personality is on.** So that Aiko warns about a
  limit once per session, she keeps the session ID, the step of the limit and the time in
  `limit-voice` for 8 days. No text of the session is kept.
- **What a session in Aiko's terminal does**, to show it in the list of sessions: "reading
  office.mjs", "running: npm test", "waits for permission". A hook reads the kind of event, the name
  of the tool, a file name without its folder, and the first 40 characters of a command, a search or
  the host of a web page. Your messages and the model's answers are not read. Only the last event is
  kept, and the file goes away when you close the session. The session's name is the title the
  program sets for its terminal.
- **Commands before they run, in every environment.** Before Claude Code, or Codex in Aiko's
  terminal, runs a Bash or PowerShell command, Aiko's guard checks the command and its folder for
  things that can't be undone: `git push`, `git reset --hard`, `git clean -f`, deleting a whole
  folder or anything outside the project folder. Other commands run as before and nothing of them is
  kept. When a session in Aiko's terminal runs one of these, Aiko keeps the command, its folder and
  the time in `permissions` until you answer, 30 minutes at most. A kind of command you allow for
  the session (Ctrl+Y) is kept until you close the session or Aiko starts again. Outside Aiko's
  terminal Aiko keeps nothing, and Claude Code asks you itself.
- **The working agreement.** At the start of a session in every environment Aiko gives the model a
  fixed text about how you work with agents. This hook reads nothing.
- **The Office, where you turned it on.** The plan is `office.json` and `archive.json`, copied once a
  day to `backups` and kept there for 30 days. The model gets today's cards at the start of a session
  and reads and changes cards through Aiko's Office tools during it. It sees what the tools give it,
  as it sees everything else in the session.
- **Pictures you paste into the editor.** A picture from the clipboard is saved as a PNG in a folder
  of its session, and Claude Code gets its path. The folder is removed when you close the session.
- **Your conversations, when you search them.** The palette of sessions (Ctrl+Shift+K) also finds
  conversations started outside Aiko. For this Aiko reads the start and the end of each conversation
  file in your environments: the folder, your first message and the title. It keeps them in memory
  while it runs and writes them nowhere. Conversations of programs, such as `claude -p`, are left
  out.
- **What your sessions used, for the Spend view.** Aiko reads the conversation files of your
  environments and keeps only the token counts of each answer, the model, the folder, and the names
  of skills and subagents, never your messages or the answers. It writes day counters to one file a
  month, such as `spend-2026-12.json`, and remembers where it stopped in each file.
- **Your message, where the personality is on.** The memory and the personality are turned on
  together. There a hook reads each message you send for two things: the keys of facts in the memory,
  to give the model the facts you named and note that they came up today; and words like "I" or
  "my", to remind the model that the message may hold something worth remembering. The message is
  read in memory only and is **not** stored, logged or sent anywhere by Aiko.
- **The memory file.** What the model saves about you, at most 42 recent short facts and 67
  long-term ones, is one file, `memory.json`. The model gets it at the start of a session where the
  personality is on, some long-term facts only as titles until you name their topic. So that a fact
  is given once, Aiko notes the ids of the facts each session got, such as F12, for 8 days. You can
  read, change and erase the memory on the Personality page or in the file. Turning the personality
  off does not erase it. Aiko never sends it anywhere; the model sees it as it sees everything else
  in the session.
- **The terminal window.** Its sessions are real terminals: Claude Code, Codex or a shell, run as you would
  run them yourself. Aiko shows what they print and passes your keys to them, and doesn't store, log
  or send any of it on its own. Two features of a shell session ask Claude Code when you start them:
  see **Explain and suggest**. `terminal.json` keeps each session's name, folder, environment and the
  ID of its conversation, never the conversation itself, and a short hash of the hooks you allowed
  in Codex.

## What Aiko sends

Nothing, unless you turn on or start one of these.

- **Direct mode** (off by default, set per environment): Aiko asks `api.anthropic.com` for the
  limits of that account, at most once every three minutes, with that account's access token and an
  honest user agent, `Aiko/<version>`. The token goes nowhere else.
- **Update checks** (off by default): Aiko asks `slayumind.org` for the latest version once a day
  and when you press the button. When a newer one is out, it asks `api.github.com` for the notes of
  that release, which carries nothing about you. See **Updates**.
- **Counting** (off by default, its own switch): the same request also says that one copy ran today.
  With counting off, the address holds only `v`, the version of Aiko, and the site writes nothing.
  With update checks off and counting on, Aiko still makes the request and ignores the version in the
  answer.
- **Voice input** (off by default): on this computer no sound leaves it; with your own OpenAI key
  each recording goes to OpenAI. See **Voice input**.
- **Explain and suggest** in a shell session, each only when you start it:
  - **Explain** under a failed command sends the command, its exit code and the end of its output,
    up to 6,000 characters.
  - A line that starts with `#`, such as `# find big files`, asks for a command. It sends that line,
    the name of the shell and the name of the session's folder, not its path. A line without `#` is
    never sent, in any language.

  Aiko runs `claude -p` in the session's environment for this, so the question goes to Anthropic
  like any other message to Claude Code and uses that account's limits. Aiko keeps neither the
  question nor the answer.

The `calendar` and `drive` skills don't change this. They are instructions for Claude: Claude uses
your Google Calendar and Drive through the connectors you set up in Claude, and the Aiko app itself
sends nothing to Google.

## Counting

The author of Aiko wants to know roughly how many people use it. That's the only thing Aiko
measures, and this is how.

**What is sent**, together with the question about the latest version:

- `v`: the version of Aiko you run;
- `os`: the version of Windows or macOS;
- `day`: an ID that **changes every day**;
- `w`: a single 1, when this is the first run of this week;
- `m`: a single 1, when this is the first run of this month;
- `p`: 1 or 0: whether the personality is on in at least one environment.

**Nothing else.** No name, account, folders or limits. Nothing about which skills you use, what
the memory holds, which projects you work on, or how long Aiko has been running. The settings page
lists these six lines and says what each one is for.

**How the ID works.** Aiko makes a random value once and keeps it in `install-id` in its settings
folder. That value never leaves your computer. Aiko sends a hash of the value and today's date, cut
to sixteen characters. Tomorrow's hash has no link to today's, so two days of requests can't be
joined into one person. The site counts copies per day and never follows one copy over time.
**reset ID** on the **Privacy** page throws the value away, and so does deleting the file.

**How a week and a month are counted.** The daily IDs don't join up, so Aiko answers this itself:
`reported.json`, next to `install-id`, remembers which calendar week and month it has already
reported, and Aiko sets `w` or `m` once per period. The site adds those up. That file never leaves
your computer either.

**How long it's kept.** The rows are deleted after 90 days.

**What the server sees.** Like any web server, `slayumind.org` sees the IP address a request came
from. The site's code never reads or stores it: the count uses only the ID Aiko sends. The content
network and reverse proxy in front of the site see the address as they see every request, and their
access logs are outside this project's control.

**How to turn it off.** Use **Send anonymous statistics** on the **Privacy** page in settings. It's
off until you turn it on. **Check for updates** next to it is a separate switch.

## Updates

Aiko never downloads or replaces itself on its own. The daily check reads a version number and
nothing else. Downloading starts when you press **install** with the new version number on the
**General** page, and the new version starts when you press **restart Aiko**. The files come from
GitHub: Aiko may open `github.com`, `api.github.com` and GitHub's two file stores, and nothing else.
How an update is checked before it is installed is in [SECURITY.md](SECURITY.md#update-signatures).

## Voice input

Voice input turns what you say in the terminal into text in the field. It's off until you turn it
on, on the **Window** page in settings, and you choose who listens.

- **On this computer** (the default). When you turn it on, Aiko downloads the speech model once:
  `ggml-small.bin` of Whisper, 465 MB, from Aiko's own release on GitHub, and checks its SHA-256 before
  it uses it. On Windows you can choose another model, tinyasr, which comes the same way:
  `tinyasr-en-ru-uk.tzf`, 36 MB. The sound is read on your computer and goes nowhere.
- **OpenAI with your own key**. Each recording is sent to `api.openai.com` with the model
  `gpt-transcribe` and your key, and is billed to that key. The page says this next to the
  choice.

As a hint to the recogniser Aiko adds the name of the session's folder, its git branch and the names
of files from the conversation, never anything from the memory. With OpenAI the hint goes with the
sound.

A recogniser mishears words, so Aiko tells the agent that a message was dictated. When you send
dictated words to an agent, Aiko writes the time to a small file of that session in `dictated`. Where
the personality is on, its hook reads the file, removes it and adds one line to the message: words may
be misheard, ask when a piece makes no sense. The file never holds the words. It goes away when you
close the session.

After each recording the log gets one line of numbers: the model, the length of the sound, how long the
text took, the processor time and the memory. Never the words.

**The key** is kept in Windows Credential Manager, or the Keychain on macOS, as "Aiko: OpenAI key for
voice input", encrypted for your account on this computer. Aiko never writes it to a file, the log
or the settings, and shows only its last four characters. **remove key** deletes it, and so does
removing Aiko.

The microphone is open only while you record: from the first press to the second. On macOS the
system asks once whether Aiko may use it. Aiko keeps no recording and no text of it: the sound lives
in memory until the words are in the field.

## The token

Claude Code keeps an access token in its own folder. In direct mode Aiko needs that token to ask
about your account. **Direct mode is on Windows only.** On macOS Claude Code keeps the token in the
Keychain, and Aiko does not read the Keychain, so nothing on a Mac ever reads your token. The rules
on Windows:

- Aiko reads the token again before every request and keeps it in memory only for that request.
- Aiko never writes the token to a file, a cache, a log or the screen.
- Aiko never refreshes the token and never writes to the credentials file. A refresh replaces the
  refresh token, and that could sign Claude Code out.
- When the token has expired, Aiko leaves it alone. It waits for Claude Code to refresh it and shows
  the numbers it already has, with their time.

Without direct mode, Aiko never touches the token.

## Where Aiko keeps things

- `%APPDATA%\Aiko` (`~/Library/Application Support/Aiko` on macOS): settings, the list of
  environments, `terminal.json`, `install-id`, `reported.json`, and `memory.json` once the memory is
  used.
- `%LOCALAPPDATA%\Aiko`: the limit numbers, the last direct mode answer, a short log, the speech
  models in `models` (`~/Library/Caches/Aiko/models` on macOS), `permissions`, `limit-voice`, `dictated`, the
  session state files and `memory-given.json`, the pictures for Aiko's taskbar button in `pin`,
  Aiko's plugins (rules everywhere, personality and Office where those are on) and the local
  marketplaces with the skills, one for Claude Code and one for Codex.
- Windows Credential Manager or the macOS Keychain: the OpenAI key, if you saved one.
- `%USERPROFILE%\.claude*\settings.json`: the status line, Aiko's marketplace and plugins, and the
  permission rules that let the model use the memory and Office tools without asking each time, with
  a copy of the original file next to it. A permission rule goes away when you turn its part off in
  that environment. Claude Code keeps its own copies of the plugins in its
  `plugins` folder.
- `%USERPROFILE%\.codex-<name>`, one for each environment where you connected Codex: Codex keeps its
  sign-in and its own files there, and installs Aiko's skills as its plugins. Aiko leaves your usual
  `.codex` folder alone.
- The Office folder of each environment where the Office is on, `~\Aiko\office-<name>` unless you
  chose another: `office.json`, `archive.json`, `backups`, `spend-*.json` and `spend-read.json`.
- The taskbar shortcut, if you pinned Aiko: while the window is open, its icon shows her face.
  The usual icon comes back when you close the window or remove Aiko; an icon you chose
  yourself stays.
- Your user `PATH`: Aiko's command folder at the start, if you agreed in the setup checklist.
- Your PowerShell profile: the account-switching functions you ticked are turned off, with a copy of
  the profile next to it.
- One value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, if you asked Aiko to start
  with Windows.

Removing Aiko puts all of this back: the status line, the plugins and permission rules, `PATH`, the
profile functions and the start value. It deletes the OpenAI key and both of Aiko's folders.

Three things may stay. **The Codex folders** stay with their sign-ins, as your Claude Code folders do.
**The memory**: when you press **remove Aiko** in settings and the memory holds something, Aiko asks whether to keep it, and the answer is "keep" unless you untick it. Then
`memory.json` stays alone in the settings folder, and Aiko finds it if you install it again.
Everything else there goes, the lock file and a `memory.json.bad` copy too. When you uninstall from
**Installed apps** on Windows nobody can ask you, so the memory is kept. An empty memory is not
kept. **The Office folders** stay unless you untick **Keep the Office**; then Aiko deletes only the
folders it made, never one you chose. To remove what stayed, delete it by hand.

You can delete any of the folders by hand at any time, and Aiko starts again with its defaults.

## The log

The log records what Aiko did: when it started, when a card opened, when a check failed. It's 256 KB
at most and starts over when it's full.

Three kinds of your data are in it, because a wrong number can't be investigated without them:

- **limit percentages**, when direct mode is on;
- **the names you gave your environments**;
- **the name of a Claude Code folder** when Aiko changes its settings file: `.claude-personal`, not
  the full path.

The log has **no tokens**, session IDs, working folders, model answers or anything you wrote. It
stays on your computer and Aiko never sends it. **Copy diagnostics** in settings copies a short
summary without those three things, for you to paste into a bug report.
