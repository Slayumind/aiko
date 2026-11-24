# Where the writing rules come from

The rules of the Office skill take a few ideas from well-known practice. Read this when the owner
asks why a rule is there, or when a goal or a criterion does not fit the usual shape.

## Goals

- **Outcome, not output.** A goal says what changes for a person. If you can reach the number
  without helping anyone, it is an output in disguise.
- **Job stories** (Intercom, Alan Klement): "When [situation], I want to [motivation], so I can
  [outcome]." Good for the goal of a release and the "why" of a card; it adds little to tech debt.
  https://www.intercom.com/blog/using-job-stories-design-features-ui-ux/
- **Shape Up** (Basecamp): a piece of work has an appetite (the time it may take; the scope gives
  way, not the time), rough parts, risks named ahead, and no-gos. Our months play the role of the
  appetite. https://basecamp.com/shapeup/1.5-chapter-06
- **OKR** (Google re:Work): an objective is a direction, key results are numbers, and 60–70% counts
  as success. That is why OKR is not a gate for shipping: our criteria are all or nothing.
  https://rework.withgoogle.com/en/guides/set-goals-with-okrs
- **SMART** (Doran, 1981): specific, measurable, assignable, realistic, time-related. A check of a
  criterion or a card, not a way to choose the goal.

## Criteria

- **Release criteria are binary** (Johanna Rothman): met or not met, agreed with the owner;
  go or no-go is a look at the list.
- **Scenario or rule.** Behaviour with a starting state reads well as "Given …, when …, then …"
  (BDD, https://martinfowler.com/bliki/GivenWhenThen.html); a limit or a format reads well as a
  plain rule. Use the one that fits each line.
- **Acceptance criteria are not the definition of done.** The definition of done is shared by all
  work (the gate of the project); criteria belong to one release or card (Scrum Guide,
  https://scrumguides.org/scrum-guide.html).
- **Signs of a weak criterion:** "works", "fast", "easy" without a number; the method written in
  place of the result; two checks in one line; a copy of the gate; a calendar window; a line
  added after the work to fit what was built.

## Cards

- **INVEST** (Bill Wake): independent, negotiable, valuable, estimable, small, testable.
  https://www.agilealliance.org/glossary/invest/
- **Slices across the layers** (Humanizing Work): each slice changes what a person can do. Split by
  steps of a flow, by operations, by rules, by data, by simple then complex, or with a spike first.
  https://www.humanizingwork.com/the-humanizing-work-guide-to-splitting-user-stories/

## Areas

- **Projects end, areas hold a standard** (Tiago Forte, PARA): an area is kept at a level ("bills
  paid by the 5th") and reviewed on a rhythm; a finite effort inside it is a card.
  https://fortelabs.com/blog/para/

## Context for the agent

- **Small context** (Anthropic, effective context engineering): keep light references (card
  numbers, decision numbers, paths) and load the content when needed.
  https://www.anthropic.com/engineering/effective-context-engineering-for-ai-agents
- **A check, not a feeling** (Claude Code best practices): an agent stops when the work looks done;
  give it a check that passes or fails and ask for the evidence.
  https://code.claude.com/docs/en/best-practices
- **Decision records** (Michael Nygard): context, decision, status, consequences; numbers are never
  reused, a reversed decision is marked replaced.
  https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions
