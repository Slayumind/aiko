# Changelog

All notable changes to Aiko are listed here.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and Aiko uses
[semantic versioning](https://semver.org/spec/v2.0.0.html). The same notes in Russian are in
[CHANGELOG.ru.md](CHANGELOG.ru.md), under the same headings.

## [0.9.1] - 2026-12-30

### Added

- **The agent knows that a message was dictated.** Where the personality is on, Aiko tells the agent that
  words may be misheard, so it asks about a piece that makes no sense instead of guessing.

### Changed

- **Voice input works as soon as you turn it on.** The speech model is now tinyasr, and it is inside Aiko.
  Before, Aiko used Whisper and downloaded a 465 MB model first. The text now comes sooner too: on a Windows
  laptop it is usually ready in under half a second after you stop, and with Whisper a phrase took almost
  three. tinyasr reads one language per recording, English or Russian. The installer is about 35 MB larger
  because of it.
- **Whisper is a choice now.** To use it, pick it on the **Window** page in settings. If you dictated with
  Whisper before, its model is still on the disk: pick Whisper there and press **remove model** to free
  465 MB.

### Fixed

- Voice input hears the names of the files the session works with again. The hint to the recogniser had
  only the folder and the branch.
- Voice input works on a Windows computer without Microsoft Visual C++ Redistributable. Whisper can't start
  there, so voice input did nothing even after the download. tinyasr doesn't need it, and the settings now say
  what Whisper needs before anything is downloaded.
- Whisper keeps the words of a long recording. After the first half a minute it could lose a large part of
  what you said.

## [0.9.0] - 2026-12-29

### Added

- **Codex sessions beside Claude Code.** Connect an OpenAI account on the first run or in the settings of an
  environment, and the plus of a folder offers Claude and Codex. Codex runs in its own CLI, in the folder
  and the account of the environment, and a closed session goes on where it stopped. Each environment has
  its own Codex folder; your usual `.codex` is not touched.
- **Codex works by the same plan and rules.** It gets the Office, the working agreement, the skills and
  Aiko's personality where it is on. The guard asks you before a `git push` from Codex too. Codex asks
  you once to allow Aiko's hooks. With the personality comes the memory, the same one Claude Code has.
- **Codex reads the rules of your project.** Where a folder has a `CLAUDE.md` and no `AGENTS.md`, a Codex
  session gets the `CLAUDE.md`. Aiko's skills say what to do in Codex where it has no tool Claude Code has.
- **The signs of a session work for Codex.** You see when it works, waits for your answer, is done or has
  run out of its limit.
- **A sign for each agent.** Claude and Codex have a sign of their own beside their name: at their accounts,
  in the choice of the default provider and at the plus of a folder. The top line of a session says its
  agent in words, after the name of the session.
- **The limits of Codex.** An environment shows one number, of the agent closer to its limit, with the
  sign of that agent. Spend shows both agents, each with its 5-hour and weekly limit. Aiko reads this from
  the session files of Codex and never sees the token.

### Changed

- **Aiko has a new look.** The window has a black ground, large headings and thin lines in place of
  frames and shadows. In the Plan one part of the bar is one card, so you see how full a day is. The
  settings, the first run and the tray icon follow the same look.
- **Aiko has a new face and a new icon.** The face is a drawing of her porcelain mask, one for each state: she is
  free, works, waits for you, is done, has failed, is near a limit or out of it. The same face is the icon of
  the app, in place of the white ring. It has no square under it: a black line goes around the head, so you see
  it on a dark and on a light bar. On the first run and on the Personality page she now shows twelve moods.
- **Aiko's face stands where the limit rings were.** Before, the tray, the menu bar of the Mac and the button of
  the window drew a ring for a limit, and the face came for two seconds. Now the face is there all the time.
  With the personality on she looks tired as soon as one of your limits is at 75%, and sleeps when no agent has
  room left. The numbers are in the tooltip, on the environments of the window and on the Dashboard.
- **Only the agents you work with count.** The limit of Codex tires Aiko and stands on the environment while a
  Codex session is open. Close the last one, and it is only in Spend. Claude counts in the same way, also
  when it runs in an editor or another terminal; with the personality off, Claude always counts.
- **Settings are words and keys.** An action is written with its key beside it instead of a button, and
  a choice, such as the language, is a row of words with the chosen one in brackets. The OpenAI key and the speech model are removed
  with `Del`, as everything else; `K` saves the key and `M` downloads the model.
- **The list says what each session does.** A session takes two lines: under its name is what it does or
  waits for, without the mouse. The sign at the left shows whether it is Claude or Codex. In a folder the
  sessions of Claude come first, then of Codex, then the command lines.
- **A session that cannot start says why in place.** When Claude Code, Codex or the folder is missing, a red
  strip under the session says what is not there, and the keys line says what you can do. In the list the
  session has the sign `/` and "did not start". Before, the list said it was asleep.
- **Each environment opens the session you left.** Go to another environment and back, or restart Aiko,
  and the last session you had open there is on the screen.
- **Aiko's messages to people look the same everywhere.** When you send her to a colleague, she signs on a
  line of its own, with a face, her name and whose agent she is, and writes without the quote bar. She
  explains who she is only to people who do not know her yet, and talks as loud as you set in Aiko.
- **The Office finds a number in any environment.** The agent opens a card or a release by its number
  even when it belongs to another environment, and says which one.

### Removed

- **The island at the edge of the screen is gone.** It repeated what the icon and the window show. If you had it
  on, Aiko moves to the tray by itself, or to the menu bar on the Mac, and your other settings stay as they are.
  Windows 11 may put a new icon under the arrow by the clock: drag it out once, and it stays in sight.

### Fixed

- **The question goes as soon as you answer.** After "yes" to a request of an agent the sign `?` stayed until
  its next step. Now the session shows at once that it works again.
- **The plugins of Aiko stay in place.** After an update an environment could lose the Office, the
  personality and the guard until the next start of Aiko. Now they stay installed.
- **A config folder you set yourself is respected.** `claude` used the environment of the project even when
  `CLAUDE_CONFIG_DIR` named a folder Aiko does not know. Now it runs in that folder.
- **The guard lets a rehearsal through.** `git push --dry-run` changes nothing, so it no longer stops for
  your answer.
- **`vim` and `less` work in a command line of Aiko.** The field under the terminal took the letters and `Esc`,
  so `q` could not close `less`. Now the field steps aside while such a program is open, and it gets every key.
- **Aiko's own words lean on the Mac too.** The font of the window has no italics, so on the Mac her lines stood
  upright in a session and on the Personality page. Now they lean, as on Windows.
- **The window fits at its narrowest.** The panel of a new deck, the question before quitting, the languages of
  the first run, the keys in the settings and the head of the Personality page went past the edge, words in the
  account frames broke in the middle, and a count could lose its last letters. The icons of the decks in the
  search stand in one line now, and the two choices of the Dashboard keep together. The release of a card and
  the line about the voice in the menu of the settings are read whole.
- **A deck says that it goes on past the edge.** In a narrow window the columns of the Plan, a deck and the
  Dashboard scroll sideways, and nothing showed it. Now a thin line stands at the edge that has more.
- **The field of a new card is always in sight.** In a narrow window it opened past the edge. Now the deck
  moves to it.
- **A key in a sentence stays in one piece.** On Windows a line could end with "Ctrl" and the next one began
  with "+Shift+K".
- **An account with no email or plan has no empty row.** The name of the row stood there with nothing beside it.
- **Selected text in a field has the ground of the terminal.** It was the blue of the system.
- **The menu of the settings lights up under the mouse.** Its rows, the free place for the second environment and
  the steps of the first run stayed as they were, while every other row of the window grows brighter.
- **The Mac window rests when nothing happens.** The dots of a starting session went on drawing out of sight
  after the session had started, and took a few percent of a processor all the time. Now they go away.
- **Space answers the question before Aiko quits.** With agents still at work, holding Space did nothing on
  Windows. Now it stops them and closes Aiko.
- **`Shift+←→` moves a release you opened whole.** The keys line named the key, but nothing happened. The line
  there no longer offers `↑↓`, and `Esc` says that it goes back.
- **The days of the spend stand apart.** In the 30 days the names of two days next to each other could run
  together, as `2829`, and the number of today was cut at the edge.
- **The search offers only the keys that work.** With nothing found or no row selected it still named
  `Enter`, and `Enter` did nothing.
- **The lines of the window meet exactly.** On a screen at 150 % or with the window made larger, the lines of
  the left column stuck out past its edge with a bright dot there, and the line over the keys could go pale.

## [0.8.1] - 2026-12-15

### Changed

- **A shorter privacy page.** `PRIVACY.md` says each fact once and is 50 lines shorter. How an update
  is installed is now in `SECURITY.md`.
- **Plainer Russian about the memory.** The hint on the Personality page and the count of a fact say in
  plain words when Aiko keeps a fact long-term. The English text has not changed.

### Fixed

- **Button names in the privacy and security pages.** They now match the settings: **install** with the
  version number, **restart Aiko**, **reset ID** and the **Window** page.

## [0.8.0] - 2026-12-15

Aiko knows what you mean without a retelling: she starts a task from its card in the Office and
remembers for months what matters about you.

### Added

- **Links in the text of a card.** A card, a decision (`D-12` from the `DECISIONS.md` of the project) or a
  file named in the description, the checklist or a comment opens with a click, and Esc brings the card
  back. A card also shows which cards name it.
- **Shipping a release has a sound.** A note for the divisions of its bar, higher as the bar fills, and
  a reward at the end. The bar is full in three seconds at most, however many cards there are.
- **The pinned button shows Aiko on Windows.** Aiko's face and the ring of the limit show on the button
  pinned to the taskbar, as on one that is not pinned.
- **Long-term memory.** What you say as a rule Aiko keeps long-term at once, anything else after it was
  useful on three different days. A session holds your rules whole and the rest as titles: a fact comes
  by itself when you name its topic. In Settings, Personality shows both memories, and the button
  with a disk keeps a recent fact long-term.

### Changed

- **The agent starts a new task from the Office.** It first looks for the cards on your task, and only then
  goes to the web, the files or an answer. You no longer have to say that a card exists,
  and a session does not open with a question about where the work comes from.
- **Aiko brings up a fact when it matters.** She mentions a fact about you only when the answer is not
  clear without it.
- **Voice input hears through noise.** With your own OpenAI key Aiko now uses `gpt-transcribe`: on our
  recordings with the noise of a room it gets half as many words wrong.
- **New sounds.** The three sounds of the sessions now come from an eighties arcade.
- **The polishing skill works by itself.** The agent makes the changes and measures each one; a second
  agent looks once at the end, if you agree. You set the number of questions, not of rounds.

### Fixed

- **The card beside a session closes with its link.** Unlink the session with the cross, and the panel on
  the right goes too. On Windows a click in the panel gives it the keys, so Esc closes it.
- **A card opens from its release.** On Windows, with a deck by months, a click on a card in the panel
  of a release only closed the panel. Now the card opens in any scale, the second time too.
- **A held Space stays out of the next session.** Keep Space down after a session closed, and it no
  longer types spaces into the session beside it.
- **The charts of the dashboard say what they show.** On Windows a division under the mouse names its
  card or release and the deck, and in Spend the deck and its tokens.
- **The Plan goes quiet as a whole.** With a card or a release selected, the names of the other decks
  fade with their rows.
- **A click on a file never starts a program.** Without VS Code, Aiko shows a program or a script in
  its folder. Other files open as before.
- **The settings button on the Mac.** While the settings are open, its highlight reaches the edge of
  the window.
- **Releases move between months on a deck.** On Windows a release did not lift off in the month view of
  a deck. Now you drag it to another month or to another place in the same one, the end included.

## [0.7.0] - 2026-12-13

The Office moves into Aiko: one plan for you and your agents, in the window and in files on your
computer. Everything here works on Windows and on the Mac; on the Mac the keys use Cmd where they
use Ctrl on Windows.

### Added

- **Two branches in one window.** The left column switches between Agents and Office, Ctrl+1 and
  Ctrl+2. Agents lists your conversations by environment, each with one sign: `*` works, `?` asks
  you, `~` is free, `/` stopped, `-` sleeps. The face on the Agents chip shows the most important
  of them. The chip of an environment shows its limit from 50%.
- **A limit that speaks up.** From 75% of a limit the names and the frame turn yellow, from 90%
  orange, at 100% red, as in Claude Code, and now and then a name glitches. With the personality on,
  Aiko says once at 75% and once at 90% how much is left, about the work at hand.
- **A new icon.** A white ring on a dark plate, which reads on a dark and on a light taskbar. The
  button of the window stands on the same plate, and Aiko's face takes the whole place of the rings.
  The Mac had a blank icon before: now the ring is in the Dock and the Finder, and while the window
  is open the Dock icon shows your limit and Aiko's face too.
- **The Office.** The decks of both environments are in one column. A deck is a product with
  releases or an area with goals. A card moves along one row: Today, Tomorrow, This week, Later,
  Done. A release moves along the months: this month, next month, later. A card or a release
  opens in the panel on the right, and Enter opens a release in full.
- **The Plan and the Dashboard.** The Plan shows the cards of the week by day; Tab switches it to
  releases and goals by month. The Dashboard shows what you did this week or in 90 days, and one line
  over it says what is planned, how much room today has, the limits and who waits for your answer.
  Press V, and it shows where the limit went in 7 or 30 days: by environment, deck, skill and
  subagent. Point at a deck in the column, and its cards stay bright.
- **Agents work in the same Office.** In every environment the agent gets the Office tools and a
  skill on how to write goals, criteria and cards. It adds and edits cards, ticks what it checked
  and writes one line about what changed for you. A change to a release, the archive and deleting
  need your word, and only you ship a release. Ctrl+Enter on a card or a release starts a session
  on it, in the folder of its deck.
- **A question before a command that can't be undone.** `git push`, `git reset --hard`,
  `git clean -f`, deleting a folder with everything in it and deleting outside the project stop
  and wait for you, in any permission mode. An orange strip over the input says what runs, where,
  and what can't be undone. Y allows it once, Ctrl+Y for this session, N refuses.
- **Shipping is a moment.** Hold Space on a release with every criterion ticked: the strip fills
  green, and the release shows its cards, days and criteria. C copies a draft of the changelog
  from the feed of the release.
- **Your plan stays with you.** The Office of each environment is a file in its own folder. Aiko
  copies it once a day and keeps 30 days of copies; restore any of them from the settings. On the
  first run Aiko asks whether to keep your plan in the Office, and "Not now" writes nothing.
- **A working agreement in every environment.** At the start of each session the agent reads how
  you work together: which language goes where, plain text, no push or message to people without
  your yes, the plan in the Office, the stages of the work. A project's own CLAUDE.md can add to
  it. New skills: `/aiko:work-cycle`, `/aiko:git-flow` and `/aiko:research`.
- **The pulse skill.** `/aiko:pulse` counts each week how much people discuss your topics on
  Reddit, Hacker News, Bluesky, public Telegram channels and Wikipedia. It only reads and keeps only
  numbers, so you can tell a lasting trend from a one-week spike.

### Changed

- When you say stop or ask "why", the agent first checks the fact its work rests on, on the live
  system, and shows what it measured and what it only concluded (`/aiko:work-cycle`,
  `/aiko:research`).
- **One line of keys.** Each screen has the keys of its actions in the line at the bottom, and a
  click on a pair does the same as the key. Deleting a card, closing a session and stopping all
  sessions ask with a red strip: hold Space for half a second, or press Esc to keep it.
- The first run speaks the language of the window: steps with `[x]` and `[ ]`, answers as keys,
  ↑↓ between steps. Enter always leads on, each step says if it can be skipped, and you can pick the
  language of the window before the first one. The last page has one clear action, and after it the
  window opens on the Plan of the Office.
- Every motion in the window takes one of three times, and the window draws nothing while nothing
  changes.
- The skills ask in rounds of three or four questions, with the recommended answer first. Before
  the agent calls a card done, it runs a check and shows the output in the session.

### Removed

- The tabs of environments in the title bar: environments are chips at the bottom of the left
  column now.
- The Next button of the first run: each step answers with its keys.

### Fixed

- A session that asks you a question with choices, or shows a plan to approve, now shows that it
  waits: in its row and on the Agents chip.
- A second environment no longer loads the CLAUDE.md of the first one a second time.
- On the Mac Aiko no longer closes right after the start when there is no environment yet, as on a
  first run.
- On the Mac the terminal had a wide grey scroll bar even with nothing to scroll. Now it is thin, as in
  the rest of the window, and shows only when there is something above.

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
