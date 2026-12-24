---
name: docs-hygiene
description: Keep a project's documents honest - which file holds which fact, what goes to the Office or the team wiki, and in which language. Rebuild the state from git and tests, append a decision, audit the docs for size limits, duplicates, contradictions and broken links, keep claude.ai artifacts in step. Use when the user asks to update the state, record a decision, check or set up the docs, asks where a fact belongs, or docs disagree with the code.
---

# aiko docs hygiene

Project documents rot in one way above all: the same fact gets written in two places, one copy
changes, and now the documents disagree. This skill keeps the habits that stop it.

**One fact lives in one file. Every other file links to it.** Before you write a fact, find where it
already is. Found a copy: keep one by the layout and put a link in place of the other.

**Tasks live in the Office, not in files.** No `PLAN.md`, `ROADMAP.md` or `TODO.md` in any project.
How to write cards and releases is in the `office` skill.

## 1. Find the project's layout first

Look for a section about documents in `CLAUDE.md` or `AGENTS.md` (often called "Documents" or
"Docs"). It names the files, what each one holds, the deck code and, sometimes, a size limit for each.
Follow it.

No such section? Use the layout in `references/layout.md`, and tell the user which files you assumed.
If the project has none of these files, offer the layout; create files only after a yes.

## 2. Pick the task

| The user wants | Do |
|---|---|
| "update the state", "where are we" | section 4 |
| "write down this decision", "why did we…" | section 5 |
| "check the docs", "clean up the docs", something looks inconsistent | section 6 |
| "where does this go", "set up the docs" | section 3 and `references/layout.md` |
| "update the artifact" | section 3, "Artifacts" |

## 3. Where things live

Each place has its own reader. The reader decides how often it changes.

| Place | Reader | Update |
|---|---|---|
| project documents | you | as you work, inside the layout and its limits |
| the Office | the user and you | at the start of work, when the focus changes, after a result, at the end |
| the team wiki (Notion or similar), work projects only | colleagues | when a release ships, when a service colleagues use changes, when the user asks |

- Plans, checklists and next steps live only in the Office. Documents hold "why" and "how it works".
  Notes inside a session are fine; by the end of the session they go into a card and the note file is
  deleted.
- Plans and service state that colleagues must see go to the team wiki, not to a file in the
  repository.
- Your auto-memory is not a place for state, plans or decisions: those are STATE, the Office and
  DECISIONS. A rule for every session of the project goes to `CLAUDE.md` or `AGENTS.md`.
- No `office_*` tools in this session: you may read `office.json` in the environment's Office folder.
  Edit it only through the tools, because an edit by hand skips their rules.
- A deck description: the first paragraph is for a person, in the user's voice, what the project is and
  why it matters to them; the same thought opens PRODUCT. After a blank line, for the agent: where the
  repository and documents are, the stack in one line, branches and the gate. No state, task lists,
  secrets or server addresses. Up to 2000 characters.
- A work deck never holds personal data of customers, logins, secrets, exports or logs.

**Language.** Everything inside the product repository is English B1: `AGENTS.md`, README,
CHANGELOG, comments in code, commit messages. Internal documents outside the product repository are
in the user's language.

**Project skills.** A project skill keeps only its own numbers, paths, scripts and traps. It starts
with a link to the plugin skill it builds on and does not retell its method.

### Artifacts

A project has one or two claude.ai artifacts: the main one (what the project is, the roadmap, open
decisions, mockups in progress) and, if needed, a tool (a calculator, lore). Put a new mockup or
its variants in a block of the main artifact; do not start a new artifact for a release.

The artifact is a showcase. The documents and the Office are the source: facts flow from them to the
artifact, never back. Update it when a release ships, from STATE, the Office (`office_roadmap`,
`office_release`) and open decisions. Edit only the source in `docs/artifact/`. Before you publish,
read the live version: the user may have changed it. A mockup that is built leaves "mockups in
progress", and DECISIONS gets an entry.

No tool for artifacts in this session (usual in Codex): edit the source, give the user its path, and
say that the published page is still the old one.

## 4. Rebuild the state file

Rewrite the state file (for example `docs/STATE.md`) whole. Do not append: a state file exists because
two appended status blocks once drifted apart.

Measure every fact yourself. Never copy a number from the old state file or from `CLAUDE.md`.

- Branches, commits per branch, tags: `git log --oneline`, `git branch`, `git tag`.
- Remote: `git remote -v`. Empty means the repository is local only; say so.
- Version: from the project's own version file (`package.json`, `Directory.Build.props`,
  `pyproject.toml`, `Cargo.toml`, `*.csproj` and so on). Name the file you read.
- Test count: **run the tests** and take the number from the output. Do not count test attributes with
  grep: parameterized tests (`[Theory]`, `@pytest.mark.parametrize`, `test.each`) run many cases per
  method, and a grep count comes out far too low.
- The deck code and the release in work: from the Office. Task lists stay there.

Keep it to one screen, about 40 lines: version, branches, what is in work, what blocks the next
release.

A fact you could not measure is written as "not checked", never as the old value. If what you measured
differs from another document, say it in your reply: the other document is probably out of date.

## 5. Append a decision

The decision log (for example `docs/DECISIONS.md`) is append-only.

1. Read the last entries and take the next free number `D-NNN`.
2. Search the log for the same decision. If it is there, do not add a second one: suggest correcting
   the old entry, or a new entry that replaces it.
3. If the new decision replaces an older one, add "**Replaces.** D-NNN". **Never edit or delete the old
   entry**: the history of decisions is the point of the file.

Format:

```
## D-NNN · YYYY-MM-DD · Short title

**Decision.** One or two sentences: what exactly was decided.
**Why.** One to three sentences: the alternative and why it is worse.
**Replaces.** D-NNN (only when true; otherwise leave the line out)
```

Write the entry in the language the log already uses.

If the reason or the replaced decision is not clear from the conversation, ask. An entry without a
"why" is useless: a year later the "why" is the only part anyone reads.

Last, check that the same fact did not also land in a card, PRODUCT or RESEARCH. A card names the
decision by its number.

## 6. Audit the documents

Report first. **Change nothing until the user says so.**

1. **Size limits.** Count lines (`wc -l` or reading the files) and compare with the limits from the
   project's layout. A file over its limit collects something that belongs elsewhere, most often in
   the decision log (`references/layout.md`, "Over a limit"). Name those parts.
2. **Duplicates.** Find statements made more than once, across files and inside one file. Match
   meaning, not exact strings: measured numbers, paths, key names, rules of behaviour, habits of
   third-party tools. For each: where the copies are, which copy should stay by the layout, and whether
   the copies already disagree.
3. **Contradictions.** Two documents that say different things. Check especially:
   - numbers: commits, tests, versions, measurements;
   - decisions that were replaced but are still quoted as current;
   - things marked "not done" or "out of scope" that are already built and working;
   - promises in public documents (README, privacy, security notes) against what the code does.

   Check against the code and git, not only against other documents: usually the document is out of
   date, not the code.
4. **Links.** Every link between documents points to a file and a heading that exist.
5. **Plans in files.** `PLAN.md`, `ROADMAP.md`, `TODO.md` or task lists in STATE: suggest moving each
   item into a card and deleting the file.
6. **Language.** Text in the product repository that is not English.

Report as a table of sizes, then lists of duplicates, contradictions, broken links, plan files and
language. Each item says what you suggest doing.
