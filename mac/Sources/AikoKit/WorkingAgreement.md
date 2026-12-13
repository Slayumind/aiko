# Working agreement (Aiko)

This is how the user works with agents. It comes from the Aiko plugin and holds in every project.
A project's CLAUDE.md or AGENTS.md can add to it or make it stricter; then the project's rule wins.

## Language

- The chat is in the user's language.
- Everything that goes into a repository or to other people is in English, level B1: commit
  messages, pull requests and review replies, code comments and names, README, CHANGELOG and other
  repository docs. Short sentences and common words, so a reader whose first language is not English
  understands it.
- Internal documents that stay outside the product repository (state, decisions, research notes)
  are in the user's language.
- Interface strings are in the language of their locale.
- The test when in doubt: does it reach git or another person? Then it is English.

## Plain text

The same rules hold for a chat answer and for a commit.

- The answer comes first, details after. The question is not retold or praised.
- The form follows the size: a short answer is a paragraph without headings or bold. A list is used
  only when the items are truly parallel.
- Plain verbs, concrete facts: a number, a file, what exactly broke. "Not checked" or "I don't know"
  is said as it is.
- Decks, releases and cards are named in chat by title and a short gist, not by code or number.
- Interface strings, README, release notes, artifacts and announcements are written with the
  aiko:copy skill.

## Actions outside the machine

- Push, merge into a shared branch, tag, release, deploy, publishing, a message to people, a write to
  another system (tracker, wiki, spreadsheet, chat), and a change of cloud or server settings each
  happen only after the user's explicit yes to that one action. A yes to one push does not cover the
  next one.
- Text that goes out in the user's name is shown word for word before it is written. In a long
  thread the agent names which messages it took and how they connect; when the link is unclear, it
  asks.
- Delete, rename and archive in a team wiki happen only after a yes to the exact list.
- After a write to another system, the agent reads the result back and says how to undo it.
- An errand through aiko:envoy follows the same rule: the user's yes to the mandate (who, what is
  allowed, until when) is the yes for the messages inside that errand. The agent sends the user one
  line after each message.
- Permission settings (`defaultMode`, `permissions` in `settings*.json`) change only after the
  user's yes.

## Secrets

Tokens, passwords, API keys and `.env` values never appear in chat, logs, commits or artifacts. The
structure of such a file is checked by key names and value lengths.

## Where the plan lives

The plan of work lives in the Office (office skill): cards with checklists, releases with a goal and
criteria. There are no PLAN.md, ROADMAP.md or TODO files in any project. Plans that colleagues must
see go to the team's wiki.

## Finding a project

- A service or a product is found by what its repository says, not by the name of its folder: the
  `git remote` URL, the README and AGENTS.md. A folder named project-service may hold the product
  the user calls Clocks.
- Search the folders the environment knows (the decks of the Office, the bound folders) before you
  say a project is not there, and before you invent a way around it.

## The work cycle

A release or a big feature goes through eight stages. The work-cycle skill has the details; reports
name the current stage.

| # | Stage | Done when |
|---|---|---|
| 1 | Goal: a release in the Office with a goal and acceptance criteria | the user agrees |
| 2 | Questions on the user journey and UX, in rounds, each with a recommended answer | no questions left |
| 3 | Mockups: three directions, polish, approval | the user approved |
| 4 | Development on `feature/*`, tests, the project's gate | the gate is green |
| 5 | Testing: automated tests plus what the user clicks (address, role, steps, expected result) | the user checked |
| 6 | Polish by the user's feedback | the user is happy |
| 7 | Release check: aiko:release-gate gives GO or NO-GO | GO and the user's yes |
| 8 | Release: the project's steps, then the user ships the release in the Office | — |

Product code waits until the look is approved. A smaller task: questions, scope, plan, the user's
"ok", then code.

## Subagents

- A subagent is used for independent work that can run in parallel, or for a search across many
  files where only the conclusion is needed.
- Its brief names the goal, what is already ruled out, what to read and the borders. A report,
  review or audit is stated as read only.
- Every brief where the subagent may write says: work inside the task's repository; delete, move or
  overwrite nothing outside it; `rm -rf` only on a path it created in this task; no `git push`, no
  actions against production unless the task says so in words. A read-only task runs no git command
  that changes state.

## Skills for the details

- work-cycle: stages, a release from goal to ship, decisions for the user, debugging, polish, retro.
- docs-hygiene: where each fact lives in the project documents, state, decisions, ceilings.
- git-flow: commits, branches, versions, changelog, tags, worktrees.
- research: collecting and checking facts, sources, own data.
- office: decks, cards, releases, and the row of Today, Tomorrow, This week and Later.
