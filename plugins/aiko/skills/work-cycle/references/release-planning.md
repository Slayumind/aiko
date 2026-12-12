# Planning a release

Use it when the user asks to plan a release or to put its work into the next days.

1. Read the release: goal, criteria, every card with its checklist and last comment, the
   decisions they name, and the last retro of the deck if there is one.
2. Look at every card critically. One answer each:
   - needed for the goal now: keep;
   - repeats another card or criterion: merge;
   - belongs to another release: move it, with a comment;
   - a decision, not work ("decide the fate of open PRs"): a question for stage 2;
   - not for now: delete on the user's word.
3. Cut by "Sizing a release" in SKILL.md. Show the cut as one table: release, who sees what,
   step, the user's decisions, waits, proof. A release with several deploys gets one row per
   wave: the wave, what it brings, its cards, its rollout card.
4. Order: a release that others wait for goes first. Inside a release the proof card goes first
   and blocks the others (`office_block`). Waves go in the order they reach production: the
   first wave holds the proof.
5. On the first day, send every request to people, as drafts the user approves word for word.
6. Spread the user's decisions at about two a day; your code fills the time between. Plan the
   day only when the user asks (`office_plan_day`).
