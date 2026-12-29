---
name: work-cycle
description: How a piece of work moves from goal to release - the eight stages of a release or a big feature, the flow of a small task, which decisions go to the user, debugging, polishing after feedback in classes, and the end-of-week review. Use when starting or planning a release, a feature or a task, when debugging, when polishing after the user's feedback, or at the end of the week.
---

# Work cycle

The plan of work lives in the Office (`office`): decks, cards with checklists, releases with a
goal and criteria. The project's `CLAUDE.md` or `AGENTS.md` names its gate, rollout and documents. Name
the current stage in every report.

## Stages of a release or a big feature

| # | Stage | Result | Skills | Next when |
|---|---|---|---|---|
| 1 | Goal | a release in the deck: goal and acceptance criteria | `office` | the user agrees |
| 2 | Questions | questions about the user's path and UX, answers in DECISIONS | — | no questions left |
| 3 | Mockups | three different directions, then polish, then approval | `aiko:interface`, `aiko:copy`, `aiko:palette` | the user approves |
| 4 | Build | feature branch, tests, gate green | project skills | gate green |
| 5 | Testing | automated tests and a click-through for the user | `aiko:playtest` for games | the user checked |
| 6 | Polish | fixes from feedback | — | the user is happy |
| 7 | Release check | GO or NO-GO, irreversible steps, rollout order, rollback | `aiko:release-gate` | GO and the user's yes |
| 8 | Release | see "Shipping" below | the project's rollout | — |

**Stage 2.** Ask in rounds of a few questions, each with its context. Word each question so that
"yes" accepts your recommended answer. Ask as many as the plan needs. Write the answers to DECISIONS.
A risky assumption gets a short spike: throw the spike code away, write the facts to RESEARCH.

**Stage 3.** Mockups and their variants live in the project's main artifact, not in new ones. No tool
for artifacts (usual in Codex): edit the source of the page and give the user its path. Write
no product code until the look is approved. Change an approved mockup only when the user asks.

**Stages 4–6.** Put the cards of the release into Today; they are the steps.

**Stage 5.** The click-through is one summary: address, role, steps, what the user should see.

## A release from goal to ship

- **Start.** The user describes the release as a goal. You write a brief and split it into 3–5 key
  cards in Later; more than 5 — offer to cut it before code. Size it first ("Sizing a
  release"). Check the cards against DECISIONS.
- **A brief that carries a key decision** (where the truth lives, how data is delivered, a limit,
  a move of stored data) goes to the user before code, with one line: "keeps points 1–4 of
  decision N: yes".
- **An evening summary** while a release is in work: three lines in a comment on the card in work
  — done, not done, tomorrow. The user should never learn the state by surprise.
- **Two kinds of criteria.** Fixed criteria change only by a separate decision of the user.
  Refinable ones (numbers, layout, words) may change during work.
- **Details in one session together**, when the release goes into work: a round of questions,
  mockups, cards spread over working days. A question that comes up later waits for the next
  acceptance point.
- **Iteration is a stage of its release.** Polish after real use is not a new release; a new goal is.
  Only refinable criteria change. New work becomes a card or the next release, on the user's word.
  A criterion that cannot be met: do not rewrite it. Bring the choice — hold the release, ship with a
  note, or move the criterion.
- **Is it needed for the goal?** Ask this when you add a release, card, criterion or plan step, and
  again when you take it into work. Each step helps someone now, or you drop it and say so. When the
  user asks for something that works against their own goal, say it before the plan.
- **Acceptance** — one summary for the release or the day, done in one pass. Tick a criterion right
  after its check. Two platforms are two criteria.
- **The card report** comes after the last decision on the card.
- **Irreversible changes on production** go after a rehearsal on a copy, with a rehearsed rollback.
- **Until the release is live, only fixes for its blockers go into it** and into the branch that
  collects work. Docs, debt and next steps wait. Each extra commit is a new run and a new place to fail.
- **A step that touches the production environment for the first time** (image build, variables, a
  script in the image): run it yourself first in the production image on this machine. Add a staging
  server only for a reason stronger than "we would catch the same thing".

### Sizing a release

A release changes something for people: what a student, a tutor or a parent sees, or how a team
works. A team release names the team that takes it. Neither: it is a card inside a release.
Size a release before it goes into work, and again each time a card is added to it.

1. **Who gets the change, and what will they do differently?** One role. Other roles are guards:
   a line "nothing changes for X" with its scenario, not a second goal.
2. **One sentence.** "And … and" in the goal means two releases.
3. **Count what takes calendar time**, not your code:
   - the user's decisions: questions, mockups, acceptance by hand;
   - unknowns that need a spike;
   - waits: colleagues, IT, a bucket or a domain, a release of another team.
4. **Estimate = the user's decisions ÷ 2 a day + the waits.** Your code takes hours and fits
   inside those days; it does not set the date. Never estimate by experience or by how long
   people take. An estimate without this sum is not an estimate.
5. **A step.** A fix (no new decision, no new state) is a day. An improvement (one decision, no
   mockups) is 2–3 days. A feature or a platform step is a week at most. Bigger: cut it into
   waves, or into releases if the goals differ.
6. **The proof is inside.** Each release brings its own scenarios to the gate. "Reliable from day
   one" means every slice ships on green scenarios, not a reliability card at the end.

**Waves.** A release is a goal with criteria; a wave is a part of it that goes to production on
its own: "Wave 3 of 6 is live". A release that reaches people in several deploys gets a wave for
each (`office_wave_add`, on the user's word). Each wave is one deploy, a week at most, and
something a person can use on its own. A wave has no criteria: the checks of its rollout are a
card inside it ("Roll out wave 3: smoke, notes, handover"). Lay the cards into waves yourself
(`office_set_wave`); a card that does not go out with one deploy stays in the release without a
wave. A goal of an area has no waves. A small release with one deploy needs none.

Write the estimate with the release: "Estimate: N decisions, M waits → K days". On ship, a
comment gives the fact on the same points. Ask for every wait on the first day of the release.
For a planning session, follow `references/release-planning.md`.

### Shipping (stages 7–8)

1. `aiko:release-gate` gives GO or NO-GO.
2. The user says yes to this release.
3. The project's own release steps: tag or merge to the production branch, changelog, deploy.
   In a release with waves these steps run once per wave: after the check on production, mark
   the wave live (`office_wave_live`). The release ships when its last wave is live and every
   criterion is ticked.
4. The tails: backups after the deploy checked, monitoring alive (a test event arrived), merged
   branches deleted, state doc rewritten, DECISIONS appended, artifact and shared pages updated.
5. Ask the user to ship the release in the Office window. Only the user can; the tool refuses you.

A release with all criteria ticked ships right away, without waiting for the weekly review.

## Decisions for the user

- **Reversible technical decision**: make it yourself, write it to DECISIONS, show the day's
  decisions in one summary.
- **Irreversible, visible to other people, or touching production data**: bring it apart. Give the
  options with pros, cons and risks; what each blocks and unblocks; your recommendation.
- **A blocker that holds a deck**: bring it yourself, with 2–3 options and a recommendation. It is
  your work, not the user's homework. The user picks in the conversation.
- A short "ok" to a big decision late in a long day: ask whether to put it off.

## When the user says stop

- "Stop", "why", "I do not understand" or a second correction on one topic means: check the base,
  not dig deeper. Name the one fact the work rests on and check it on the live system before any
  new work. More proof for the same line is not an answer.
- Show what is, with sources: what was measured and what was concluded. A conclusion written as a
  fact in a note or a doc is the usual cause.
- The user's product scenarios come before technical options. If they have not described them,
  ask; do not choose for them.
- Nothing goes to another team or person until its claim was checked live in this session.

## A smaller task

1. **Questions first**, one list in three groups: what the user can do; how it looks and behaves;
   how we build it. Skip what the docs or code answer.
2. **Borders**: what is in and what is out. Acceptance criteria as checkable lines.
3. **Plan, then "ok", then code.** The plan names files, migrations, tests, risks and where you are
   unsure. For an Office task, the plan is the card description. A small, clear task gets steps 1–3
   in a few lines, but still a plan before code.
4. **Build.** A feature branch, one seam per pass, one fix per branch. Pin behaviour that already
   exists with a test first. A change with stored state (settings, data, another service) starts with
   a rule in DECISIONS for every case: a new choice, a value already saved, a call from outside, the
   service does not answer. Then a failing test per case, then code.
5. **Hand-over**: what the user should click. The report has three parts: what is done; what was left
   out on purpose and why; what debt stays. Close debt you find during the task in the same task; the
   report lists only what cannot be closed, with the reason. For an Office task, the report is also a
   comment on the card, and remaining debt becomes a card of type debt.

## Debugging

- Touch no code until the mechanism is explained. Name the input that breaks it; give `file:line`;
  keep what you saw apart from what you guess.
- **First a command that turns red on the bug**: a failing test or a one-line repro. Write it before
  any fix. The fix is done when the same command turns green.
- Check known traps first: RESEARCH, the project's rules.
- **Write 3–5 hypotheses.** Rule them out one by one, the cheapest check first. Note what each check
  showed.
- **Tag temporary debug logs** with one tag, for example `[dbg-<topic>]`. Before the commit, search
  for the tag and remove every line with it.
- Other smells go to the report, not into this fix.
- After two or three approaches fail, stop and report what you ruled out and why.

## Polishing in classes

- **A comment is a class.** "The button sits under the input" is the class "element covered". Fix the
  whole class in the whole project and say how you searched.
- **Keep a rule in one place**: where the choice is offered and where a bad call fails loudly. A check
  on each save path misses the next path. When review finds a new case of the same class twice, stop
  and rewrite the rule. If the rewritten rule draws the same class again, the design makes it:
  audit with outside research on how mature systems solve it, not a new rule.
- **A class becomes a check**: a test or a measure on a snapshot that you run before showing. The
  user's eye is for taste, rhythm and feel.
- **Visual acceptance is written in advance and grows**: each new class is a line in it.
- **One round, all comments.** Fix everything with its class and check, then show. No ping-pong over
  one detail.

## Proof before features

- **A card goes to Done after its checks ran in this session.** For each item of the checklist,
  run what proves it (a test, a command, a measurement) and let the output be seen. An item that
  only a person can check stays open, and a comment says who checks it.
- **When a decision names its proof** (a bench, a load run, a measurement), build the proof first.
  Features that depend on the decision wait for it.
- **Review is not acceptance.** It checks that a diff is correct. Agreed scenarios in the gate show
  that the product works. Live state (sync, streaming, presence) needs a bench of scenarios.
- **A finding that changes the design** (where the truth lives, how data is delivered, a limit)
  goes to the user as a decision; it is not fixed in place and not written as a rule "after the
  review".
- **A number that steers the design is measured first.** Not measured: say so, do not choose by it.
- **A brief lists the points of the decisions it must keep**, as checklist items. A brief that
  disagrees with a decision is a stop.
- **When the work goes in circles**, run a loop retro before the next round:
  `references/loop-retro.md`.

## A screenshot is not a check

A screenshot proves only that something was drawn. Prove logic, data, migrations and strings with
tests and by reading the code. Look only for visual questions: layout, contrast, 375 px, a frame.

## The week

**End of the week**, with the user, for every deck that had work (steps in `office`,
`references/weekly-review.md`): done cards, shipped releases, a digest of what changed in the product
from a user's view (a paragraph and a screenshot per feature that reached production), and a retro —
what helped, what got in the way, what changes. A rule change goes to the rules or the project's
`CLAUDE.md`, a decision to DECISIONS, new work to a card. Done cards and cards of a shipped
release stay in Done until the review; archive only what the user names.

## Card description

In the user's language, as a person would say it. No headings, no bold labels.

One or two sentences (why the card exists, what you must know to start, what was ruled out, what it
waits for), a checklist of yes-or-no results, links to decisions, cards and one or two main files.

A task for an agent needs a **brief**: what to read, borders, how to check, rollout and rollback,
safety rules. The brief is the first comment on the card; the description says "Full brief in the
comment". After a translation, read the text again without the original.
