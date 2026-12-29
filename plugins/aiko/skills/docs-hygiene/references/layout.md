# A default document layout

Use it when the project does not describe its own. Offer it to the user before creating any file.
A project may make a rule stricter, but it never keeps a second file for the same role.

| File | Holds | Lives like this | Limit |
|---|---|---|---|
| `CLAUDE.md` or `AGENTS.md` | what the project is (up to 5 lines), the layout itself, the stack, rules for the agent that only this project has, which skills to call | edited by hand | 120 lines |
| `docs/STATE.md` | where the project is right now: version, branches, the deck code. No task lists | rewritten whole | 40 |
| the project's deck in the Office | tasks, debts, ideas, blockers; releases with a goal and criteria | through the `office_*` tools | none |
| `docs/DECISIONS.md` | the decision log: what, why, what it replaces | append-only | 600 |
| `docs/PRODUCT.md` (or `BIBLE.md`) | how the product works now: what it is, its parts, its rules | edited in place; each change also gets a decision | 500 |
| `docs/RESEARCH.md` | how tools and services outside the project behave, with the date of the check | corrected as facts are checked | 280 |
| `docs/DESIGN.md` | design system and voice of the texts | edited as decisions are made | 300 |
| `docs/CHANGELOG.md` | 3 to 8 lines per version; the "why" lives in commit bodies | new entries on top | none |
| `docs/reference/` | archive: research, old reports and release notes, copies of outside texts | read when needed | none |
| `docs/artifact/` | the source of the project's claude.ai artifacts, the only copy you edit | edited, then published; from Codex only edited | none |

PRODUCT, RESEARCH and DESIGN are created when there is something to put in them.

**No `PLAN.md`, `ROADMAP.md` or `TODO.md`, in any project.** The plan lives in the Office (see the
`office` skill). A document names a card by its reference (`AIKO-571`), a card names a decision by
its number (`D-029`). Neither copies the other's text. A project without the Office keeps tasks in its
own tracker, and the same rule holds there.

Why these limits: the files read in every session (agent rules, state) stay small, so reading them
costs little. The decision log, the changelog and the reference folder are read only when a question
needs them.

## Over a limit

A file over its limit is not a reason to shorten sentences. It collects something that belongs
elsewhere: decisions go to DECISIONS, history to CHANGELOG or `reference/`.

**The decision log over its limit.** Older entries move whole to `docs/decisions/D-001..D-NNN.md`, and
the log starts with a link to that file. Numbers never change. This is the one file where going over the
limit is solved by moving, not by finding a better home for the content.

## Where a fact goes

- It is true now and will change soon: STATE.
- Someone has to do it: a card in the project's deck, in a release or without one.
- It waits for an answer (a question, the user's decision, a reply from outside): a blocker card,
  linked to the cards it blocks.
- It was decided against: an entry in DECISIONS and a comment with the "why" on the card.
- It was chosen, and a different choice was possible: DECISIONS.
- It is how the product itself works: PRODUCT.
- It is how a tool, a service or a library behaves: RESEARCH, with the date it was checked.
- It is how things look or sound: DESIGN.
- It is a rule for the agent in every session of this project: `CLAUDE.md` or `AGENTS.md`.

Anywhere else, write a link to that file instead of the fact.

## Adding the layout to a project

Add a short "Documents" section to `CLAUDE.md` or `AGENTS.md` with the table above, trimmed to the
files the project really has, and name the deck code. From then on the skill reads the limits from there.
