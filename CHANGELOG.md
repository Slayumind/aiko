# Changelog

All notable changes to Aiko are listed here.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and Aiko uses
[semantic versioning](https://semver.org/spec/v2.0.0.html). The same notes in Russian are in
[CHANGELOG.ru.md](CHANGELOG.ru.md), under the same headings.

## [Unreleased]

The Office moves into Aiko: decks, cards, releases and the plan of the day, in the window and in
files on your computer. Agents in your sessions read and change the same Office with their tools.

### Added

- **Two branches in one window.** The left column holds Agents and Office, Ctrl+1 and Ctrl+2.
  Agents are your conversations with agents, by environment. The face on the Agents chip shows who
  works, who waits for you and who stopped, and the chip of an environment shows its limit
  from 50%: white, light violet from 75% and violet from 90%.
  The Office is one plan for both environments: its decks are in the column, and the Plan and the
  Dashboard are two views of them. Point at a deck and its cards stay bright. The title bar keeps
  only the search, the settings and the window buttons.
- **The Office in the window.** It is the second branch of the window. Each deck in three columns (Backlog, To do, Done) with cards grouped by release. A card opens in
  a window of its own, with its checklist, comments and the actions as icons. Drag a card to change
  its column or its place.
- **Releases with a goal and criteria.** A release has a goal and acceptance criteria and is planned
  by month: this month is a promise, next month a forecast, later an intent. The roadmap shows the
  releases of every deck in three columns. A release that missed its month is marked as moved. A
  release opens in its own window, where you edit it, tick its criteria and ship it. The window
  closes once the release ships, and its deck opens from the window in one click.
- **Done means done.** A card can't be marked done while its checklist has open items, and a
  release can't ship while a criterion has no tick. The agent tools follow the same rule.
- **Today and the daily norm.** A card can be for today, for tomorrow or for later this week, with
  a norm of cards per day for each environment. What you did not finish yesterday stays in Today. A
  daily or weekly card comes back to Today by itself.
- **Products and areas.** A deck is a product with releases, or an area with goals and no versions,
  such as family paperwork. The pencil of a deck changes its name, kind, icon and colour.
- **Agents work with the Office.** In every environment the agent gets the Office tools and a skill
  on how to write goals, criteria and cards. It adds and edits cards and ticks what it checked. New
  decks and changes of a deck, the goal of a release, archive and delete need your word, and only
  you ship a release.
- **The release of a session at the terminal.** A session linked to a release shows its name and
  "3 of 12 done" on the terminal's frame; a click opens the release.
- **Your data stays with you.** The Office of each environment is a file in its own folder, first in
  the list of folders. Aiko copies it once a day and keeps 30 days of copies; restore any of them
  from the settings. Archived cards go to a separate archive, where you bring them back or delete
  them.
- **Both environments in one Office.** Today, the roadmap, the decks and the archive show your
  personal and your work environment at once, one under the other, each with its own norm of the
  day. A new deck asks which environment it goes to.
- **A working agreement comes with the personality.** At the start of every session the agent reads
  how you work together: which language goes where, plain text, no push, release or message to
  people without your yes, the plan in the Office, the stages of the work. A project's own
  CLAUDE.md can add to it or make it stricter. Turn the personality off, and the agreement goes
  with it.
- **Three new skills:** `/aiko:work-cycle` takes work from a goal to a release, `/aiko:git-flow`
  keeps commits, branches and versions to one set of rules, and `/aiko:research` collects facts for
  a decision so that each one can be checked.

### Changed

- The agent sizes a release before work: one role that gets the change, a step from a day to a
  week, and an estimate from your decisions and the waits on people, not from its own code. A new
  guide walks a planning session, and the release check builds the image when dependencies change.
- The `copy` skill aims at a text people understand on the first read. Before it writes, the agent
  lists the words the reader never saw. It keeps who acts, what was before and why, and a reader
  who was not in the work can check the text. Hiding that an AI helped is no longer the goal.
- In an errand, an empty line inside a Slack quote now shows as a gap.
- The `work-cycle` skill asks for the proof before the features: a bench or a measurement that a
  decision names is built first, and review only checks a diff. When work goes in circles, a
  loop retro finds why before the next round.
- **One row of tabs in the title bar.** Your environments, each with its 5-hour percent and marks of
  sessions that wait, then a line, then the sections of the Office. Hold the pointer on an
  environment to see its limits. The tabs get shorter in a narrower window. Below 720 pixels the
  session list leaves its column: click the chosen environment to open it.
- A session closes from its row: a cross shows on hover, and a tick next to it confirms. Two
  clicks, and a double click closes nothing.
- The release line at the terminal counts the ticked criteria of the release, not the cards done.
- Every icon of the window has a line of one screen pixel at 100, 125 and 150%, and tick boxes in
  the settings are text: `[x]` and `[ ]`.
- One hover in the whole window. Under the pointer, words and icons slowly get brighter. Rows and
  buttons no longer get a grey ground: a grey ground now means only "chosen". The tabs in the title
  bar react to the pointer too.
- The chosen tab in the title bar now meets the line between environments and the Office, and the
  card of limits stands right on the line under the bar. The card opens after the pointer rests on
  a tab for a moment, so it no longer jumps out when the pointer only passes by.
- **A quiet violet near the end of a limit.** From 90%, the name of the chosen environment, the
  frame of the terminal and the words of the session list turn violet. Icons and states keep their
  colours. The "limit N%" badge is gone from the frame and from the card of limits: the percent is
  on the tab already.
- Sleeping sessions are quiet in the list, so the ones at work stand out.
- A session started on a release first looks at where the work stopped and offers two or three
  ways to go on. You choose, then it takes a card.
- After the conversation is compacted, the agent again sees the release, its open criteria and the
  card it works on, and does not ask again where the work comes from. The card it works on is the
  last one whose checklist it changed; a done card is not shown.
- The ground of the chosen Office tab now reaches the line before it at every screen scale and
  window zoom. At 150% a dark pixel stayed between them.
- In plan mode the agent reads the Office without asking you each time: the tools that only read
  it now say so to Claude Code. Tools that change the Office still ask while you plan.
- The name of an environment tab grows brighter under the mouse again after you pick another tab.
  Only its percent did.
- The card of limits no longer jumps while a session works: it stays under the tab of its
  environment when the title bar is drawn again. The list of sessions in a narrow window does the
  same.
- A second environment no longer reads the CLAUDE.md of the first one. Claude Code finds that file
  in your home folder and used to load it into every session of the second environment, once more
  next to its own instructions. Aiko now adds that one file to `claudeMdExcludes` of the second
  environment, but only when it has a CLAUDE.md of its own.
- The Office skill now says how to group work: one card for one topic, not one card for each small
  task. What is not for now gets deleted, not parked, and "today we work on X" puts X in
  today's focus.
- `/aiko:docs-hygiene` now also says which fact goes to the Office or the team wiki, and in which
  language each document is written.
- The Office skill asks questions in rounds of three or four at most, with its recommended answer
  first, so "yes" accepts it. Before `/clear` or when it leaves a card unfinished, it hands the work
  over in a comment on the card. When a piece of work ends, it picks how to go on: in the same
  session, after `/clear`, with a subagent, or with `/compact` as the last resort.
- `/aiko:release-gate` checks the project's standards and the release goal apart, with evidence for
  each criterion. It says whether a change can be undone and who is hit if it goes wrong. After GO
  it names the next steps but does not take them.
- Debugging in `/aiko:work-cycle` starts with a command that turns red on the bug: a failing test or
  a one-line repro. The fix is done when the same command turns green.

### Removed

- The arrow that opened the limits of all environments under the title bar: each tab shows its own
  limits on hover now.
- The button that hid the session list, and Ctrl+Shift+B.

### Fixed

- A lit row in a list no longer runs under the scroll bar: the bar has its own room beside the rows.
- A session that asks you a question with choices, or shows a plan to approve, now shows that it waits: in its row and on the tab of its environment.

## [0.6.0] - 2026-11-19

Aiko gets a window. Claude Code and the command line run in it, on Windows and macOS, grouped by
account and project folder. Everything in it has a new look: one mono typeface, straight lines,
and colour only where it means something.

### Added

- **Real terminals in the Aiko window, on Windows and the Mac.** Claude Code runs as it is, with its own input,
  menus and permission prompts, and a command line (Git Bash or PowerShell) opens in the folder of
  its session. Sessions are grouped by environment and folder. Ctrl+= and Ctrl+- zoom the text of the
  window and the terminal together: 100, 115 or 130%. On the Mac the same keys use Cmd.
- **Sessions keep running.** Close the window, and Claude Code goes on working. After a restart of
  Aiko a conversation continues where it was, and a command line opens in the same folder. Quitting
  Aiko asks first when something still runs.
- **The list says what each agent does.** A mark shows whether she works, has a question or is done,
  and a second line says what she did last: "reading office.mjs", "waits for permission: npm test".
  Point at a folder and press "+" for Claude Code, ">_" for a command line or the folder mark to
  open it in Explorer; Ctrl+Shift+T opens a quick pick of your folders. Drag a session to put it in
  another place in its folder.
- **One place to type.** Type in the line of Claude Code, with its menus. Ctrl+G opens an editor for a
  long text, Ctrl+V puts a screenshot in as a picture and a file as its path, and
  Ctrl+Shift+Space writes down what you say. Ctrl+C copies a selection with its paragraphs whole.
- **Any conversation, one key away.** Ctrl+Shift+K finds a session or a conversation you started
  in another terminal or in VS Code, by its name or your first message, and continues it here.
  Ctrl+Tab goes to the next session.
- **Command lines as blocks.** In a session of Git Bash or PowerShell each command is a block: a grey
  rule when it passed, a red one with the exit code when it failed, an orange one while it runs, and
  its time. A long output folds to its first lines. Point at a block for Copy, Fold and, after a
  failure, Explain: Claude Code says under the block why it failed. Start a line with "#" and say what you
  need, in any language, and a command comes up under the field; Tab takes it, Enter is yours.
  Ctrl+Shift+F finds text in the output, Ctrl+click opens an address or a file. vim, less and other
  full-screen programs run in the terminal itself.
- **Aiko tells you when an agent needs you.** No pop-ups: the tray icon and the button of the window
  on the taskbar show how many agents wait for you, in orange. If none wait, they show how many
  stopped, in red, and a green dot says one has finished. The number stays until you open that
  session, and only a question comes with a sound. The button draws the same ring as the tray, and a
  limit over 90% turns it violet; Aiko's face takes its place at the same moments as in the tray. If you
  pin Aiko to the taskbar, Windows draws the button from the pin: the ring stays still, and the face
  comes in its corner. While the window is open or minimized, the button stands in for the
  tray icon and the island; close the window and they come back, the island with the agents that
  wait, have finished, stopped and work.
- **Everything in one window.** A click on the tray icon or the island opens it, and the menu of the
  icon keeps Open, Settings and Quit. Each environment is a tab in the title bar with its ring and
  percent; the arrow opens the limits of all of them in place, says how fresh they are and offers
  Sign in when an account needs it. The gear and Ctrl+, open the settings right there; Esc or a tab takes
  you back to the sessions; the project folders are on the page of their environment. The first
  run happens in the same window, one step at a time. The card of limits and the settings window are
  gone.
- **The interface skill.** `/aiko:interface` builds and polishes a web interface so it looks made for
  its product: a page, an app screen, a dashboard, a form or an embed. It starts from the product's
  own look, finds the signs of AI-looking UI, fixes the screen in passes from spacing to motion and
  checks every state at desktop and phone widths. Events get a visible answer where they happen, from
  a tick on a saved field to glass reactions like in Mac video calls, and a small tool measures the
  motion frame by frame.
- **The roadmap skill.** Aiko builds and keeps a shared roadmap for several teams. She collects what
  each domain owner already has, cuts the work into domains with owners and borders, and writes every
  release as one short card: why, what changes for each role, pains, unblocks and acceptance criteria.
  Releases sit in month windows: this month is a promise, next month a forecast, later an intent. The
  asks to a team that every domain needs, such as IT, go into one queue with priority marks. It works
  with any tools: a wiki, a tracker, a sheet or a web page.
- **The envoy skill.** Send Aiko to help a colleague in Slack or another work chat. You give her the
  task and the limits once; she asks the questions, checks the thread and does the work, and brings
  back anything outside the task. Her messages start with her face and name, so nobody takes them for
  yours. The copy skill now helps with messages to colleagues too.
- **Game skills that measure.** Playtest lets a ladder of agents play, from one that does nothing to
  a strong search, and checks that more skill wins more. Balance picks a number like enemy speed the
  same way, with `balance.py depth`. Game research writes each system as a short rules sheet and
  finds rules that never fire.

### Changed

- **A new look.** The window, the settings and the island now look like a precise work tool: one
  mono typeface, straight lines and frames with a caption in their top line. Colour comes only where
  it means something: in the mark of a session with its word, and in the frame of the chosen
  environment in the open header.
- **New state colours.** Working is white, done is green and asleep is paler, in the list, on the
  tabs, on the island and on the taskbar button. Limits have their own scale, from white to violet,
  and the app icon has a violet ring.
- **Marks on the tabs.** The tab of each environment shows how many of its sessions wait, are done or
  stopped, and the marks unfold the same way as on the island.
- **The voice of Aiko.** With the personality on, her opening and closing lines come in their own
  colour in the terminal, and the opening line starts with a face that fits the message. Claude Code
  still draws everything. The quiet temperament, code, commits and files have no faces.
- **The island** sits close to the edge of the screen and has cut corners. At a side edge it stays
  one row, as at the top.
- **The first run on a new computer.** A button installs Claude Code in a PowerShell window, and Next
  waits until it is there. The steps go in one order, the counter starts at zero, and the last step
  lists what Finish changes. The privacy step names what is never sent, and the update check
  mentions the count only when statistics are on.
- **The window says what it can do.** A magnifier in the title bar opens the search of conversations,
  and a quiet line under a session names its keys. The open island puts the letter of each
  environment before its ring. A session that did not start says why and offers to start again,
  to install Claude Code or, when its folder is gone, to leave the list.

### Fixed

- Voice input no longer adds names from Aiko's memory to what you said. The recogniser was told
  the keys of the memory as a hint and sometimes gave one back alone, in the middle of speech. The
  memory is no longer part of the hint, so it is not sent to OpenAI with the sound either.
- The log keeps only the name of a file or folder, not its full path. A system error used to write
  the whole path there, though the privacy notes say the log has no working folders.
- Aiko runs as one copy. Starting it again, from the Start menu, a pinned button or with a folder
  dropped on it, opens the window of the Aiko that already runs. Before, every start added one more Aiko to the tray.
- A session that stopped before your first message, or stayed empty until Aiko restarted, now
  starts again. Before, Enter or the restart only said "No conversation found".
- A mistake in one window no longer closes Aiko: the tray, the island and the sessions keep running.
- Restarting for an update, Remove Aiko, Start over and removing an environment ask first when
  sessions still run, as quitting does, and the question shows over the settings. Before, some of
  them stopped the sessions without a word, and on the Mac "Don't restart" left two Aikos running.
- A settings file Aiko cannot read is no longer replaced with the defaults. A broken one is kept as
  .bad, now on the Mac too, and one that another program holds for a moment is left alone.
- A command that prints fast no longer slows down typing in the window.
- The voice key says so when voice input is off, and a note about voice input now shows in a
  session of Claude Code too.
- When Claude Code does not open for a sign-in, the checklist and the page of the environment say so.
- Your own status line no longer holds the status line of Claude Code when it starts a program in the
  background.
- Your own settings of Claude Code, such as CLAUDE_CODE_GIT_BASH_PATH, reach the sessions in the
  terminal.
- Renaming an environment keeps its sessions, also with the window open.
- If OpenAI refuses voice input halfway, the words it already wrote stay in the field. When the
  account of the key is out of money, Aiko says so instead of asking you to check the key.
- The bridge no longer leaves temporary files next to the limit snapshots, and Aiko clears the old
  ones when it starts.

### Removed

- The Mood setting and its emoji face. Aiko's face is always the drawing, and the temperament stays
  as it was.

## [0.4.1] - 2026-10-12

A faster start on Windows. Nothing else changes for you.

### Changed

- **Aiko starts faster on Windows.** Windows loads the video driver for Aiko's first window, and
  that took more than half of the start. Aiko now loads it in the background while the rest of the
  start goes on. On the laptop where this was measured, the start went from 800 ms to 650 ms.

## [0.4.0] - 2026-10-11

Aiko gets a memory. Her personality, her skills and her memory now turn on together, with one
switch per environment. The Windows build is still not signed.

### Added

- **Memory.** Aiko keeps a small memory about you: who you are, how you like to work, your projects
  and your taste. It is one file on your computer, at most 42 short facts, shared by every
  environment where Aiko is on. The model saves a fact quietly when you tell it something about
  yourself, and you can ask it to remember or forget. Nothing is sent anywhere by Aiko.
- **The memory on the Personality page.** You see every fact, sorted into four groups with their
  limits. You can pin a fact, edit it, remove it, add one yourself, open the file or erase the
  memory. A fact that is too long for the model is marked, and the page says what to do.
- **Removing Aiko asks whether to keep the memory.** The choice is on by default. The file
  `memory.json` then stays in Aiko's settings folder, and Aiko finds it there if you install it
  again. Uninstalling from Installed apps on Windows cannot ask, so it keeps the memory.

### Changed

- **One switch turns on all of Aiko.** Her personality, her skills and her memory are parts of one
  thing. The switch of an environment on the Personality page turns all three on there, and off
  again. Turning her off does not erase the memory. The separate switch for the skills is gone.
- If Aiko was already on in an environment, the memory starts with this update. Aiko opens the
  Personality page once after it. The page says what the memory reads and writes: each message you
  send is read for the keys of the facts and is not stored, and one permission line for the two
  memory tools is added to that environment's `settings.json`. [PRIVACY.md](PRIVACY.md) has the
  details.
- After an update of Aiko, Claude Code now gets the new version of her plugin by itself. Before,
  it kept the old copy until the temperament was changed.
- **Updates are one line on the General page.** It says where the update stands and offers one
  action: check, install, restart or open the download page. A download shows its percent in
  place of the button.
- The `aiko:docs-hygiene` skill knows that a project may keep its tasks in a tracker. It no longer
  offers to create `PLAN.md` and `ROADMAP.md` for such a project.
- The `aiko:copy` skill writes task cards and briefs: a title that starts with a verb, one or two
  sentences and a checklist, a long brief in a comment. It writes in the reader's language and keeps
  product names as they are spelled.
- `aiko:copy` finds phrases a translation leaves behind in Russian, such as «задачи живут в трекере».
  It no longer reports code in straight quotes or «зеленеет» next to «зелёные».

### Fixed

- **The daily check on macOS.** The Mac app asked for a new version only when you pressed the
  button in settings, so the daily count from a Mac was sent only then too. Now it asks two
  minutes after it starts and then once a day, as the switches say and as Windows does. A newer
  version is named in the tooltip of the icon or the island.

## [0.3.1] - 2026-10-09

A small update: a new skill for game balance and a fix for the checksum list. The Windows build is
still not signed.

### Added

- **The balance skill.** `/aiko:balance` prices every number of a game in one anchor resource,
  usually health. It builds progression curves with hand-made spikes, compares classes, and checks a
  table of items for ones that are too strong, too weak or never worth taking. A small Python script
  does the sums.

### Fixed

- **The checksum list.** The release build wrote a line for `SHA256SUMS.txt` into the list itself,
  and `sha256sum -c` failed on that line. For 0.3.0 the file was fixed by hand. Now the build writes
  only the release files into the list.

## [0.3.0] - 2026-09-23

Aiko comes to macOS. One version tag now builds both systems, and the Mac app is signed and
notarized by Apple. Aiko can also install its own updates when you ask, after it checks a signed
list of files. Also new: the polishing skill, and fixes for the card, the settings lists and the
personality. The Windows build is not signed yet.

### Added

- **Aiko for macOS.** The same app on the other system: the ring in the menu bar, the island on any
  edge of the screen, the card with the limits of both environments, the first run checklist and the
  settings. It reads the numbers from Claude Code the same way, keeps environments apart the same way
  and speaks the same two languages. macOS 14 or newer, Apple silicon and Intel. Direct mode is the
  one thing it does not have: the token lives in the Keychain there, and Aiko does not read it.
- **A macOS download.** One version tag now builds both systems and publishes one release. The macOS
  app comes as a disk image, signed with an Apple Developer ID and notarized by Apple, so it opens
  the normal way. [SECURITY.md](SECURITY.md) shows how to check it.
- **Aiko installs its own updates, when you ask it to.** Press **Download and install** on the
  General page and Aiko downloads the new version from GitHub; press **Restart now** and it starts.
  Windows and macOS both do this. Nothing is downloaded or replaced until you press the button.
- **Every update is checked before it is installed.** A release carries a list of its files signed
  with an ECDSA P-256 key, and Aiko ships the public half. If the signature or the file does not
  match, nothing is replaced and the log says why. A build with no key installs nothing at all.
- **Remove Aiko, from inside Aiko.** A new item on the General page of settings takes everything
  back and then removes the program: on Windows through the uninstaller, on macOS by moving the app
  to the Bin. Accounts and history stay where they are. Before, macOS had no way to remove Aiko
  whole, only "Start over" and a drag to the Bin.
- **A twelfth skill, `/aiko:polishing`.** It runs a polishing round on work you have already seen.
  First it asks how many questions and how many rounds of fixes you want. Then it sorts your
  comments, asks only about real choices and checks each round of fixes with measurements.
- **Code signing policy.** [CODE-SIGNING.md](CODE-SIGNING.md) says which files will be signed through
  SignPath Foundation and who approves each release.

### Changed

- **The card shows a percentage without a word next to it.** "42% used" is now "42%". The
  bar and the row name already say what the number is.
- **Every interface text was read through**, in both languages. The checklist now says that Aiko
  turns the line in your PowerShell profile off, not that it removes it; that is what it does.
- **Clearer skill descriptions** in settings and in the skill files. Each one now says what the
  skill does, in plain words.
- **The limits survive a fractional reset time.** A reset time with a fraction in it used to throw
  and take the whole status line report with it; it is now read down to the second.
- **Every file in a release is attested**, not only the Windows installer.
- **PRIVACY.md** now also lists the `PATH` folder and the shell profile change, and describes what
  the update path does on each system.

### Fixed

- **A mouse click picks an item in the settings lists again.** On Windows, a click on a language or
  on the environment of a folder closed the list and changed nothing. The keyboard worked.
- **The weekly limit of the model no longer comes and goes in direct mode.** Each reply of Claude
  Code hid the row, and the next answer of the usage API brought it back. The row now stays until
  its own reset.
- **Aiko keeps her own gender in Russian and does not guess yours.** She still sometimes answered
  a correction with a masculine «Понял»; the prompt now names that place. And she no longer puts
  gendered forms on you, like «ты прав» or «ты готова»: she does not know your gender, so she
  words it without one.

## [0.2.3] - 2026-09-17

Two skills for your calendar and Drive, skills grouped by what they are for, and a personality that
stays herself.

### Added

- **The calendar and drive skills.** Claude plans your day around Google Calendar, finds free time and
  adds events, and brings documents from Google Drive into the work or puts project files onto Drive.
  Nothing is written, moved or shared without your yes. Both need the Google connectors turned on in
  Claude's settings.

### Changed

- **Skills are grouped by what they are for:** project management and game development, in settings
  and in the README.

### Fixed

- **Aiko talks about herself as a woman in every reply.** Short words like «готова» and «уверена»
  sometimes came out in the masculine.
- **Fewer game references, and better ones.** Aiko names a game only when the thing you work on
  really works like it, not as a joke at the end of every report.

## [0.2.2] - 2026-09-17

All skills become one plugin with one switch, and a new skill checks games with numbers.

### Added

- **The playtest skill.** It helps Claude test a game with numbers instead of a feeling: named test
  scenes, game state the tools can read, before and after tables, and short tests that use the real
  controls. It works with any engine and has notes for the web, Unity and Godot.
- **The commit in the version line.** Settings and the diagnostics text show the build as
  `0.2.2+42cb34b`, so two builds of one version can be told apart in a bug report.

### Changed

- **All skills are one plugin, `aiko`.** Claude Code used to list every skill twice, like
  `aiko-copy:aiko-copy`. Now it lists `aiko:copy`, `aiko:palette` and so on, and you call a skill by
  that full name. The settings page shows the full names.
- **One switch for all skills.** The skills come and go together, like the plugin in Claude Code.
  If you had switched off every skill, they stay off; if any skill was on, they are all on now.
- **Simpler texts for the texturing and playtest skills** in settings.

### Removed

- **A switch for each skill.** One switch for all of them took its place.
- **The eight one-skill plugins.** Aiko uninstalls them from every environment when it installs `aiko`.
- **The warning about an own skill with the same name.** The full name always reaches Aiko's skill,
  so there is nothing to warn about.

## [0.2.1] - 2026-09-16

Privacy gets its own page, and the count that was hidden behind the update switch gets its own
switch and its own question.

### Added

- **A Privacy page in settings.** It lists what leaves your computer field by field: the value, and
  what it is for. The list is there whether the count is on or off, because a list you only see
  after you agree is a list nobody read. **Reset ID** throws away the random value Aiko keeps, and
  **Open PRIVACY.md** goes to the full text.
- **A separate switch for the count.** Update checks and the count used to share one switch, so
  hearing about a new version meant being counted for it. Now they are two. It is still one request:
  with the count off, the identifier and the flags are not in it and the site writes nothing.
- **A question in the setup checklist.** The wizard asks about the count as its own step and will
  not finish without an answer. "Don't send" is an answer and it sticks.
- **A week and a month in the count.** Aiko remembers on your computer which week and month it has
  already reported and sends one flag for each, so the author can see how many copies come back
  without an ID that outlives a day. The weeks and months are calendar ones.
- **Whether the personality is on**, as a single yes or no, with the same daily ping.

### Changed

- The count now keeps its rows for 90 days and then deletes them. PRIVACY.md says so.
- Consent given in 0.2.0 is not carried over. It covered three values and this sends six, so Aiko
  asks again, once, and sends nothing until you answer.
- Diagnostics now reports whether statistics are on, next to whether update checks are.

### Fixed

- **The day is UTC on both sides.** Aiko hashed its identifier with the computer's own date while
  the site stored the row under its UTC date. East of Greenwich one copy could send two different
  identifiers inside one server day and be counted twice.
- **The personality no longer fades out during a working session.** The block that tells Aiko to go
  quiet in commits, plans and warnings was also switching off the rule that she is a woman, so she
  wrote about herself in the masculine in Russian. It also read as covering a whole day of work
  rather than the report in front of her, so the character never came back.

## [0.2.0] - 2026-09-15

Aiko gets a personality, eight skills and a face. All of it is off until you turn it on.

### Added

- **Personality.** Turn it on for an environment on the new Personality page, and new Claude Code
  sessions there talk as Aiko, an indie game developer who works next to you. Open sessions finish
  the way they started. Pick one of four temperaments, from Quiet to 無双; the page shows a sample
  answer for each. At every temperament, code, commits, files, pull requests, error explanations,
  security warnings, dangerous actions and bad news are written in a plain neutral voice. If you set
  your own output style, the page tells you that the personality's style wins while it is on. Tested
  with Claude Code 2.1.272.
- **Eight skills.** They come with the personality, each with its own switch:
  - `/aiko-copy`: text that reads as written by a person, for UI strings, READMEs, release notes and
    bad news, in Russian and English.
  - `/aiko-docs-hygiene`: a state file built from measured facts, an append-only decision log, and an
    audit of the documents for duplicates, contradictions and broken links.
  - `/aiko-release-gate`: a check before a release ships, for installers and web services alike: GO or
    NO-GO, irreversible changes, rollout order and rollback plan. It never pushes anything.
  - `/aiko-glb-for-web`: a Blender model as a `.glb` that web players show correctly, with an offline
    checker for size and extensions a player cannot decode.
  - `/aiko-blender-to-unity`: meshes from Blender into Unity with the right pose and handedness,
    blended normals and cut shared parts, with export scripts for Blender.
  - `/aiko-texturing`: texture sizes from the game camera instead of habit, a sheet or a tile, UVs
    from world position and guides for painters.
  - `/aiko-palette`: colours checked against a palette and fixed with the smallest change, in OKLCH,
    offline and without a key.
  - `/aiko-gamedesign-research`: one game mechanic studied across 30-40 games, as an illustrated
    review with sources, and on request small interactive stands to play with the systems.

  Aiko installs the personality and the skills as Claude Code plugins from a marketplace on your own
  computer, so nothing is downloaded. A new version of Aiko brings new versions of the skills by
  itself. Your own plugins and settings stay as they are.
- **Skills without Aiko.** `/plugin marketplace add Slayumind/aiko`, then
  `/plugin install aiko-copy@slayumind-aiko` or any other skill.
- **Aiko's face.** Seven faces, chibi or emoji. When a session starts working, waits for you,
  finishes, fails or runs out of limit, or when a limit crosses 90% or 100%, the face takes the place
  of the rings in the tray or on the island for two seconds, with a short animation. The island
  closes in around the face. The face follows a light or dark taskbar, and with animations turned off
  in Windows it switches at once. Nothing runs while nothing happens.
- **Meet Aiko.** An optional checklist item that tells what the personality does and turns it on in
  environment 1. If you set Aiko up before this version, the checklist opens on it once.
- **A warning about skills with the same name.** If you keep your own skill named like one of Aiko's,
  Claude Code gives the short name to yours. The Personality page says so under that skill.

### Changed

- **Removing Aiko takes its plugins with it.** Uninstalling Aiko, removing an environment and Start
  over take Aiko's plugins and marketplace out of Claude Code. Other plugins stay. The copy of
  `settings.json` is kept while anything of Aiko's is still in the file.
- **Privacy.** Where the personality is on, Claude Code tells Aiko when a session changes state. Aiko
  reads only the kind of event and the session ID, keeps the state and the time in a small local file
  with the ID hashed, and removes the file when the session ends. Nothing leaves your computer.
  [PRIVACY.md](PRIVACY.md) has the details.
- **The card in Russian** says «потрачено» instead of «истрачено». It is the everyday word.

### Fixed

- **Checksums.** `SHA256SUMS.txt` no longer lists the portable zip, which a release doesn't include,
  and it has plain LF line endings. In 0.1.0 both made `sha256sum -c` fail even though every file
  was fine. The file in the 0.1.0 release has been replaced.

## [0.1.0] - 2026-09-14

The first release. Everything below is new.

### Added

- **Tray icon.** A ring for one environment and a dot for the other, coloured by how much of each
  limit is used. The tooltip shows the numbers, so you can read them even when Windows 11 hides the
  icon under the arrow. A left click opens the card. The right-click menu swaps the environment in
  the ring, opens settings, refreshes the limits, checks for updates and quits.
- **App icon.** Aiko's logo, a green ring, in the Start menu, on the installer and on Aiko's
  windows.
- **Card.** Session, week and model limits for every environment: how much is used, when each one
  resets, and how long it lasts at your current pace once there's enough data. When a limit runs
  low, the card says so in a word as well as a colour. Beside each environment it shows the plan and
  whether the account is connected, or "working now" while a session in it is answering. **Open
  Claude Code** starts Claude Code in that environment
  (or **Sign in** when it isn't connected). A card opened by hovering closes when the mouse leaves.
  Click the icon or the card and it stays until you close it, or click the icon again. The card grows
  out of the icon when it opens and fades when it closes.
- **Island.** If you prefer, Aiko lives in a small window at the edge of the screen instead of the
  tray, with one ring per environment. Rest the mouse on it and it unfolds along the edge to show the
  percentage beside each ring; it also unfolds by itself for two seconds when a session crosses 75 % or
  90 %. It opens the card the same way the icon does. Pick it up
  and a pane of frosted glass shows where it will land on the nearest edge; along a side edge the rings turn
  into a column while it is still in your hand. Let go and it settles there, flat against the edge.
  It hides while a window is full screen.
- **Setup checklist.** On the first run, settings open on a checklist: install Claude Code, sign
  in, pick or create the second environment, access to the limits, launch commands, project folders
  and where to show Aiko. It finds your Claude Code folders and shows the exact line and the exact
  files before it changes anything. It keeps a copy of every file it changes, and "Not now" is a
  valid answer. It tells you where Aiko is and how to get the icon out from under the arrow. Later,
  **Add a second environment** and **Start over** open the same checklist in the same window.
- **Launch commands and project folders.** Aiko can add a command for each environment, such as
  `aiko-work`. It starts Claude Code in that account from any folder, in PowerShell, cmd and Git
  Bash. You can also bind project folders to an environment: a plain `claude` in a bound folder, or
  in any folder inside it, starts that account. For this, Aiko puts a small `claude.exe` of its own
  first in your user PATH. If your PowerShell profile has functions that switch accounts, Aiko can
  turn them off and keeps a copy of the profile.
- **Your own status line keeps working.** Aiko runs it through the same shell Claude Code uses and
  shows its output.
- **Works with no setup.** Claude Code started without `CLAUDE_CONFIG_DIR` uses the `.claude`
  folder in your home, and Aiko reads the same folder.
- **Settings** in one window with a menu on the left: a page for each environment, one for project
  folders and one for everything else. There is no Save button: changes apply at once, and a name or
  a command applies when you press Enter or leave the field. On an environment's page you see its
  account and plan, sign in again, rename it, change its command and remove it. Renaming keeps a
  command you already use and offers the new one. **Project folders** is one table of folders and
  their environments, and its last row is the environment for all other folders. **Check access**
  shows whether Claude Code still sends its limits to Aiko and sets it up again if not. **Copy
  diagnostics** gives a short summary for a bug report. Esc closes the window.
- **Direct mode** for the IDE panel and Claude Desktop, where Claude Code runs no status line. It's
  off by default and set per environment. It explains what it reads before you turn it on, reads
  the token for each request and never saves it.
- **Update checks,** off by default. The same request counts that one copy ran today, with an ID
  that changes every day. One switch turns off both. [PRIVACY.md](PRIVACY.md) lists what is sent.
- **English and Russian.** When you change the language, the window reopens in it straight away.
- **Uninstall** puts your status line back, takes Aiko's folder out of PATH together with the launch
  commands, turns your PowerShell profile functions back on, and removes the startup entry and
  Aiko's folders. It deletes a Claude Code settings file only if Aiko created it and nothing else was
  added.
- **Aiko repairs its own line.** If Aiko is reinstalled in another folder or Git gets installed,
  Aiko fixes its line at startup. It never adds the line where you said no. If one of Aiko's
  settings files can't be read, Aiko keeps it as a `.bad` file and doesn't overwrite it.
