---
name: copy
description: Write and edit text that a reader understands on the first read, without decoding it, in Russian and English. Covers UI strings and i18n messages (buttons, errors, empty states, dialogs, toasts), artifacts and reports, README and docs, release notes, announcements, bad news, commit and PR text, task cards and briefs in a tracker, messages to colleagues in Slack or a work chat, and translations between the two languages. Use when writing or reviewing user-facing copy, when a text sounds generic, corporate, translated or AI-written, when cards or tickets need to be short and clear, or when the user asks «сделай живее», «человечнее», «звучит как ИИ», «непонятно», "make it sound human", "hard to read".
---

# aiko copy

The goal: the reader understands the text on the first read and spends no effort decoding it.
Clear first, alive second.

Hiding that an AI helped is not the goal. Model patterns are a problem because people have to
decode them: word pairs nobody says, stamps with no meaning in them, metaphors to translate back
into facts, and phrases so compressed that the reader rebuilds the missing links alone.

## 1. The project's voice wins

Look for a Voice section in the project's AGENTS.md or CLAUDE.md and follow it over this skill.

No Voice section? Use these defaults, good for a personal site, an app or a small game:
- Dry and exact, a little warm. A light touch in empty states and 404; none in errors, statuses, toasts.
- The product speaks as "I" / «я», never "we" / «мы». Statuses stay impersonal: "Palette saved."
- Russian says «ты». English uses contractions ("didn't"). ё everywhere.
- Full stop at the end of toasts, empty states and descriptions; none on buttons, labels, titles.

A work or client project with its own brand is different: there, ask, or write two variants
(**A** dry and exact, **B** warmer) and let the user pick. After a pick, write the decisions into
the project's Voice section (see "Decide once" in `references/ui-copy.md`).

English in a repository (commits, code comments, README) stays plain: short sentences and common
words, readable for someone whose first language is not English.

**Language.** Write in the reader's language: the user's own language in a chat and in their
tracker, the locale's language in UI strings. Do not pick a language because it is the default.
Names of products, features and tools keep their original spelling inside any language:
"Blender", "Pull Request", not «Блендер», «Запрос на слияние».

## 2. Read only what the task needs

| Task | Read |
|---|---|
| UI strings, `messages/*.json`, dialogs, forms | `references/ui-copy.md` + tells for that language |
| Release notes, changelog, announcement, bad news, apology | `references/voice.md` |
| Long text: artifact, report, README, docs, post | `references/tells-en.md` or `references/tells-ru.md` |
| Task cards, tickets, release goals, a brief for an agent | `references/tasks.md` |
| A message to colleagues in Slack or a work chat, sent in the user's name | `references/work-chat.md` |
| A translation, or a text first written in the other language | tells for the target language, the part on calques |
| Commit message, PR, short chat reply | nothing more; sections 3–5 are enough |

## 3. Process

1. **Reader and result.** Who reads this, and what should they know or do after? One sentence.
   If you cannot say it, the text is not ready.
2. **What the reader does not know.** List the words that come from your own work: internal names,
   statuses, fields, steps, file and feature names. Replace each with what the reader sees, or drop it.
3. **Write it plainly**, the way you would say it to a colleague at the next desk.
4. **Cut the filler, keep the links**, with the checklist below. Never cut who acts, what was before,
   why, or the words that join the parts («потому что», «поэтому», «который», "because", "that").
   Aim for clearer, not shorter. For a file, run the script (section 6).
5. **Read it aloud in your head.** Would a person say this? On which word would the reader stop?
6. **Cold reader**, for a text that goes to other people. With the user's yes for subagents, a
   subagent plays the real reader: their role, what they know and what they never saw. It marks
   every line it had to read twice or would ask about ("what does this mean?"). Rewrite those
   lines; do not shorten them.

## 4. Core rules

1. Point first: the answer, result or action in the first sentence.
2. Specific over impressive: a number, a name, a file, what exactly broke. "20 MB, up from 5" beats
   "much bigger".
3. Plain words and verbs: "need", not "require"; «проверить», not «осуществить проверку»; "is", not
   "serves as".
4. One idea per sentence, and mixed lengths. A short sentence after two long ones.
5. Say who does it: «мы удалили», not «было удалено».
6. Say what it is, not what it is not. No "not X but Y".
7. Count honestly: two things are two, not three.
8. Facts carry the text; personality lives on the side (an aside, a short tag). Remove the joke and
   the facts must still work.
9. Bad news: decision → what it means for the reader → why. Own a mistake in one sentence, then say
   what is fixed. Apologise once, and only if it is your fault.
10. Say how finished it is, including what is rough or not checked.
11. Form follows size. A short reply is a paragraph. Lists only for parallel items; headings only
    when someone will scan.
12. Never tell the reader how they feel: "Don't worry!", «Не переживайте».
13. A translation carries the meaning, not the sentence. Read the result without the original and
    ask how a native speaker would say it. A text that keeps the source's headings, word order and
    figures of speech reads as a machine wrote it, even when every word is correct.
14. A report of changes says for each item what was before, what is now and why, in a full
    sentence. Check the "before" in the code or the decisions: what already worked is not news.

## 5. Checklist: where the reader stops

Each line below costs the reader effort, for one of the four reasons in the goal.

- Word pairs nobody says: every word is clear, the pair is not («урок честно засчитывается»,
  «ссылка уходит целиком»). Say what happens and to whom.
- Compression: a list item with no subject; pairs like «старшим — X, умелым — Y»; three nouns in
  a row; a dropped "that" or «который» that held the sentence together.
- Vague verbs where an action is meant: handle, address, support / «поправили», «обработали»,
  «доработали». Say what changed, for whom.
- Words from your own work that the reader never saw (step 2 of the process).

- Openers and closers: "Great question", «Конечно!», repeating the question, "Let me know if…",
  «Надеюсь, помог».
- «важно отметить», "it's worth noting", «давайте разберёмся», "Here's the thing", "Let's dive in".
- "not X but Y", «не просто…, а…», «это не X — это Y», «не только…, но и…».
- Lists of three by habit; staccato fragments; a punchy last line; a recap of what was just said.
- Inflated weight: «играет ключевую роль», "a pivotal moment", "underscores our commitment".
- Buzzword clusters: seamless, robust, leverage, delve / «уникальный», «комплексный», «эффективный».
- Канцелярит: «является», «данный», «осуществлять», nouns made from verbs, passive voice.
- Formatting a short text does not need: headings, bold terms with colons, Title Case, emoji.
- Vague authority ("experts say") and knowledge hedges ("based on available information").
- Uniform rhythm: every sentence the same length.
- Calques: a thing that "lives", "waits", "travels" or "learns" because the source language said so;
  the structure of the original kept line for line.

## Find a whole class, not one phrase

When a reader points at one bad phrase, the text has more of the same kind. Name the class
("inanimate things with living verbs"), search the whole text for it, and fix every hit. Then say
how you searched and what the search cannot see: a pattern outside your list stays in the text.

## Don't overcorrect

- Do not fake a human with typos, slang, invented anecdotes or forced jokes.
- «Ёлочки», the Russian em dash where grammar wants it, and ё are the norm. Keep them.
- One marker word is not a problem; a cluster is.
- No jokes where the reader loses data, money or time.
- Plain is not flat: keep a real opinion, a concrete example, and the occasional unexpected but
  exact word.

## 6. Script

`scripts/tells.mjs` finds the patterns above in files. A hit is a hint, not a verdict: read it and decide.
It needs Node.js 20 or newer. The path is relative to the skill's base directory, the folder
this SKILL.md is in.

```bash
node "<skill base directory>/scripts/tells.mjs" messages/ru.json messages/en.json README.md
```

- `.json` is read as i18n (hits by key path), `.md` and `.html` lose markup, anything else is text.
- A draft from stdin: `... | node tells.mjs --type md`.
- `--strict` exits with 1 when anything is found.
- After changing the rules, run `node --test` in `scripts/`. The tests check that good,
  well-typeset text stays clean; false positives cost more than misses.
