---
name: office
description: Work with the Office of Aiko, every environment at once - decks, cards, what is for today, releases and goals - through the office_* tools, and write them so that the owner and the agent stay focused - a release goal as an outcome, criteria that can be checked now, cards with a checklist of results. The Office is the one place for the plan of work, in place of PLAN.md, TODO lists or notes of the agent. Use at the start of a session, when the owner says "Office", "card", "deck", "release", "goal", "today", "focus", "plan my day", "what is next", names a card like AIKO-571, or when work needs a plan, a task list or a place to write what is left.
---

# Office

The Office holds the work of the owner and the agent: decks of cards, each card on one row from
today to later, and the releases of each deck. Both of you read and change the same files, so the Office is the one place
for a plan. The tools hold the rules (who may do what, "done" only with a closed checklist); this
skill teaches how to write and how to keep the context small.

## 1. The Office is the plan

- **Do not make plan files.** No PLAN.md, TODO.md or notes of your own for the work of a session.
  A plan of a task is the checklist of its card. A long brief for an agent is the first comment of
  the card; the description says "the full brief is in a comment".
- **A fact lives in one place.** A card links a decision by its number in the decision log, a document links a
  card by its reference (AIKO-571). Do not copy text from one to the other.
- **What you find on the way** is a line in the checklist of the card it belongs to, or a comment.
  A new card only on the owner's word. Close more than you open: the owner should see the work
  move, not the list grow.

- **Plans are intents, not dates.** A card has one field, when, on one row: today (a promise, work
  goes), tomorrow (a forecast), week (an intent: what we end the week with), later (the queue of the
  deck, the order is the priority), done. `office_move` moves cards along it. A card for today that
  is not done stays for today the next day; what is not done of the week goes first in later on
  Monday. A release has the same row by months: this month, next month, later, shipped.

## 2. Take only the context you need

Context is a limited resource: take the smallest set of facts that lets you act, and load more
only when you need it.

1. At the start of a session the Office asks: work from the Office, or something new? From the
   Office, read what is for today (`office_focus`) and the deck of the folder (`office_decks` marks it).
2. Read lists short (`office_list` with `deck`, `release`, `when` or `query`), then open only the
   cards you work on (`office_show` with their references). Do not show whole decks.
3. Follow links on demand: the blockers of a card, its release (`office_release`), the decisions it
   names (search DECISIONS for the number). Leave the rest closed.
4. When the owner names a thing in his own words, search for it (`office_list` with `query`) before
   you ask what he means.
5. A session that works on a release is linked to it (`office_session_link`); the terminal shows
   the release and its count of ticked criteria. It starts with a review of where the work stopped
   and two or three ways to go on; the owner chooses (section 4). Link it yourself as soon as the
   work is a release or a card of the Office, also when the session did not start from its window:
   otherwise the terminal shows nothing.
6. One session sees the Office of every environment. `office_decks`, and `office_list` or
   `office_focus` without a deck, answer from all of them, each under its name. A card or deck code
   leads to its environment by itself; for a release of another environment pass `environment`.

**When a phase ends** (a card done, a plan agreed, the context getting long), take the first way
that fits:
1. Go on in the same session: the next piece needs what is already in the context.
2. `/clear` and start fresh from a handover (section 4): the next piece is new, or the context is long.
3. Give the next piece to a subagent: it stands apart, and only its result matters here.
4. `/compact`, as the last resort: the work has no clean point to stop at.

## 3. How to write

Write in the language of the deck or of the owner. Names of products and tools stay as they are.
Short sentences, plain words. Read the text again without the original after a translation.
In a work deck, name a colleague as "Name S." and link a thread instead of copying it; never write
the names or data of children or students, logins, secrets, exports or logs.

**A release goal** (or the goal of an area deck) — one sentence: the result for a person, not a
thing you ship. Test it: who will notice the change, and what will they do differently? A job
story helps: "When …, I want …, so I can …".
- Good: "I keep decks, cards and releases in the Aiko window; agents work with them in a session."
- Bad: "Ship the Office screens."

Name one role that gets the change; other roles are guards ("nothing changes for X"). Size the
release before work (`work-cycle`, "Sizing a release"): the estimate stays with the release, the
fact comes as a comment when it ships.

**Release criteria** — 3 to 7 lines. Each one:
- is yes or no, and can be checked now: no "after a week", no "works", "better" or "fast" without
  a number;
- checks one thing: one result, one platform per line;
- proves a part of the goal: if you cannot say which part, it is not a criterion;
- says what a person can do or see; a quality criterion (speed, size, security) has a number and
  how it is measured;
- does not repeat the gate of the project (tests green, review): that holds for every release.
A release ships only when every criterion is ticked. The owner ships it, in the window.

**Waves** — a release of a product that reaches production in several parts has a wave for each:
"Wave 3 of 6 is live". A wave has a short name of what it brings and no criteria; the checks of a
rollout are a card inside the wave ("Roll out wave 3: smoke, notes"). Lay the cards of the release
into waves (`office_set_wave`); a card may stay in the release without a wave. Mark a wave live
(`office_wave_live`) only after you checked it is in production. A goal of an area has no waves.

**A release name** — a short title in the style of game add-ons: "Cards & Decks", "Frames &
Sprites", "Spring Cleaning". No product before a colon: the deck already names the product.

**A card** — work of one to three days, one theme.
- Title: a verb and a result, up to 50 characters: "Add shapes to the Media Editor".
- Description: one or two sentences — why the card is there and what one must know to start; the
  numbers of the decisions and linked cards.
- Checklist: one line, one result with a yes or no answer — "Import shows every deck of the site",
  not "work on the import". At least one line says how it is checked (a test, a command, a screen).
- Cut work across, not by layers: "import one deck", then "import all decks"; not "backend of the
  import", then "screen of the import". More than about 8 lines or a second theme: split the card.
- Group by meaning, not by type: the title names one theme as an action, and every line fits it.
  "Ideas of the project" or "various debts" share only a type. A line with no neighbours is its own
  card.

**What is not for now is deleted, not parked.** The roadmap holds only releases with a near plan. A
card with no near plan is deleted on the owner's word; it goes to the archive only when it holds the
owner's thoughts.

**The row follows the talk.** "Today we work on X" asks to put X into today: do it and say so in
one line. A session that takes a card puts it into today; when today is already full, the tool
refuses and you ask the owner first. Plan the whole day (`office_plan_day`) only when asked.

**A deck description** — up to 2000 characters. The first paragraph is for a person, in the owner's
voice: what the project is and why it matters to them. After an empty line, for the agent: where the
repository and documents are, the stack in one line, branches and gate, what goes into the deck. No
state, task lists, secrets or server addresses.

**A goal of an area** (family, health, operations) is a standard that holds, not a finish line:
"bills are paid by the 5th". A finite piece of work inside an area is a card. A duty that comes
back is a repeating card: daily or weekly, with a short checklist that is the same each time.

**A comment** — a few lines: what changed and what is left. A report has three parts: what is
done, what was left out on purpose and why, what debt stays. No dates in the text: a comment has
its own.

## 4. Working on a release

1. Start with a review: the cards in work with their checklists and last comments, and the open
   criteria (`office_release`). Offer two or three ways to go on, your recommendation first, and
   wait for the owner's choice. Then link the session (`office_session_link`).
2. Take the card the owner chose, or the next in order (`office_session_next`): in the order
   of the row, nearest first. "Take another one" takes another one.
3. Tick a checklist line when its result is checked, not when the code is written. Mark the card
   done (`office_move` with `when: done`) only with the checklist closed, one card at a time, with
   `changed`: one line about what the person can do or see from today, not what you did. The tool
   refuses otherwise. The window shows the line under the title and in the feed of the release.
   In the terminal of Aiko the card then waits for the judge: at the end of your turn another model
   reads the session and checks each line of the checklist against what the session shows. Let the
   proof be seen before you ask for done: run the test, show the output, name the file and commit.
   An item it does not accept gets «!» and the reason comes back to you; fix it, show the proof,
   and move the card to done again.
4. **Hand over** before `/clear` or when you leave a card unfinished: a comment on the card with
   what is done, where to start, decisions by number and files by path. Give links, not copies
   of their content. The next session starts by reading that comment.
5. When every card is done, go through the criteria with the owner. Tick a criterion only after
   your own check, with `now`: what a person can do from today (`office_tick_criterion`). Say in
   the chat what the check was.

## 5. What is the owner's

You may, without asking: add cards, edit their text, tick lines, mark a card done, comment, move a
card along the row, tick a criterion after your check, lay cards into waves and mark a wave live
after your check. Only on the owner's words in this conversation,
with `ownerAsked: true`: a new deck, a change of a deck and its move to another environment (`office_deck_add`,
`office_deck_edit`, `office_deck_move`),
the goal, criteria and cards of a release, a new wave and a change or delete of one, a new release, its month on the roadmap, archive and
delete, the plan of the day. Only the owner, in the window: ship a release.

When a decision or a set of questions blocks work, it is a blocker card linked to the cards it
blocks: set the link with `office_block`, take it off with `office_unblock`. A thing decided against is not a card: it is a line in the project's DECISIONS.

**Ask in rounds** at stage 2 of a release and in any plan with open questions. A round has up to
3–4 questions. Put your recommended answer first and word the question so that "yes" accepts it:
"Keep one menu for both platforms? I recommend yes: …". When the client has a question tool, ask
one decision at a time with it. Ask only what the documents and the code do not answer. Stop
when no questions are left, not at a set number. The answers go to the project's DECISIONS, and
the cards link them by number.

## References

- `references/frameworks.md` — where these rules come from: SMART, OKR, job stories, Shape Up,
  acceptance criteria and the definition of done, INVEST and slicing, areas and projects.
- `references/weekly-review.md` — the review of done cards and shipped releases at the end of a
  week.
