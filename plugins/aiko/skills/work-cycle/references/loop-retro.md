# Loop retro

Use it when the work goes in circles: fix, review, new findings of the same kind, fix again. The
user says "we are going in circles", or a class came back after its rule was rewritten. The retro
finds why the loop keeps going. It changes nothing while it runs: read only, and another session
may keep working.

## Sources

- The session transcripts of the work (Claude Code keeps them as JSONL in the project's folder of
  the config directory, Codex in `sessions` of its own). The user's messages, the agent's reports,
  subagent launches and their results are enough. Parse them with a script; never read a big file
  whole.
- The decision log of the project and its archive.
- The code and the branches, read through `git log`, `git show` and `git diff` only, so the
  working copy of another session stays as it is.
- The cards of the release.

Split the reading between read-only subagents if the user agreed: early sessions, late sessions,
decisions and code. Check each key claim against its source before the user sees it.

## What to build

1. **A chronicle.** One row per session: the goal, what was delivered, the user's decisions and
   corrections in their words with the time, the review rounds with the number of findings.
2. **A decision graph.** For each decision: who made it and which earlier decision it patches. Count
   the patches. Many decisions "after the review" mean the review is doing the design.
3. **A class table.** Every finding goes into a class named by the life of the state (order and
   resend, late joiner, state that outlives the truth, memory and limits, capture inside foreign
   code). For each class: when it first came, whether it came back after a fix or a redesign, and
   which part of the design feeds it, with `file:line`.
4. **The key decision, point by point.** If an audit or a big decision set the direction, check
   each of its points in the code: done, partly, not done, reverted. A point that was moved to the
   end of the plan counts as not done.
5. **Choices made as fixes.** Find design choices that came as the answer to one finding (a
   delivery path, where the truth lives, a limit). They are the usual root.

## What to hand over

- A document for the user, in the user's language, outside the product repository: five to seven
  lines of conclusion on top, one to three recommendations with options, pros, cons and risks,
  then the tables with sources.
- A brief for the next session in the card: what to read, the questions for the user one by one
  with a recommended answer, and the rules that hold from now on.
- After the user's word, a process lesson goes the same day into a skill, the project's rules or
  the plan (the order of cards, a blocker). Memory holds only a pointer: a rule in memory does not
  change the next plan.
