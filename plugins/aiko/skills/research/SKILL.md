---
name: research
description: Collect facts for a decision so that each claim can be checked by its source and gives the same answer next week - two passes, quotes instead of retelling, checked links, caveats kept with numbers, a second agent for the verdict, and a plan before any query on own data. Use for research, a market or literature review, checking facts, numbers for a decision, or analysis of the project's own data.
---

# research

The goal: every claim can be checked by its source, and the same question next week gets the same
answer.

## Two passes

1. **Overview.** Collect sources and skim their conclusions to see the picture. Nothing from this
   pass goes into a document for a decision.
2. **Close reading.** Read each source in full. A fact gets a level of evidence only after this.

## Sources: papers, reports, pages

- **Quote, do not retell.** Every number and every conclusion rests on a word-for-word quote with
  its place: table, section, page. No quote, no claim.
- **Check the link before you read.** Check a DOI through Crossref and an arXiv number through the
  arXiv API: the title and the authors must match. Write links, numbers and years only from a
  source you opened, never from memory.
- **Keep the caveats with the number:** who took part (age, country, n), the conditions (for
  example, "while the AI was on"), significance and effect size.
- **Read only the abstract, a snippet or a retelling?** Then the fact is medium evidence at most,
  and you say so.
- **Use two agents.** The first extracts claims with quotes. The second gets only the claim and the
  source, not the first agent's summary, and gives a verdict: supports, partly supports, or
  contradicts. Sort out any disagreement yourself.
- **Build the final text from source cards** (one card per source: claims, quotes, caveats), not
  from short summaries. Every summary loses caveats.

## Own data: databases, logs, exports

- **Write the plan before the first run:** the question, the definition, numerator and denominator,
  the time window, the variables to match on, and the official metric to compare with. If the plan
  changes after you see the numbers, say so in the text.
- **Start from the official metric or dashboard.** If your number differs, explain why before the
  number goes into any text.
- **Write what was measured, not what you concluded.** "403 on reading the settings" is a
  measurement; "the rule is not set" is a conclusion from it, and it may be wrong.
- **Save the SQL as a file** in the repository next to the report, with the date. A rerun gives the
  same result.
- **Reproduce independently.** A second agent counts from the plan, not from the first agent's SQL.
- **Show an observational comparison as a range** (one with no random assignment): one result for
  each of several reasonable ways to match. If strict matching leaves only a small part of the
  sample, or moves the control group away from its usual level, treat that as a sign of bias, not
  as proof.
- **A number that a decision rests on** gets the top level only after an analyst checks it.
- **Keep personal data inside the query.** Only aggregates go out and into files. Delete exports
  with IDs after the count.

## Levels of evidence

The project's own scale and its rules live in its `DECISIONS`. If the project has no scale, name
the kind of evidence in words: experiment, observation, survey, estimate, opinion.
