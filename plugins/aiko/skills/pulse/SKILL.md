---
name: pulse
description: Count how much people discuss a set of topics each week in free public sources - Reddit, Hacker News, Bluesky, public Telegram channels and Wikipedia page views - and turn the counts into a weekly "people discuss this" signal next to news. Read-only, numbers only, no usernames or post texts kept. Includes a script with no dependencies. Use when tracking market or industry trends week to week, when checking whether a topic is a lasting trend or a one-week spike, or when a weekly review needs a community signal beside press coverage.
---

# aiko pulse

News tells you what companies and governments did. **Pulse** tells you whether people talk about it.
A trend that grows in both is strong; one that grows in only one is often noise or a short spike.

The script counts, for one ISO week and for each topic, how many posts and comments match the topic's
keywords in each source. It keeps only these numbers.

## 1. Describe the topics

A topics file is JSON with a list of topics. Each topic has an `id` and a block per source; leave out a
source the topic does not need.

```json
{"topics": [
  {"id": "game-jobs",
   "reddit":    {"subreddits": ["gamedev", "Games"], "queries": ["layoffs", "laid off", "studio closure"]},
   "hn":        {"queries": ["game studio layoffs"]},
   "bluesky":   {"queries": ["gamedev layoffs"], "lang": "en"},
   "telegram":  {"channels": ["app2top"], "queries": ["сокращ", "увольн"]},
   "wikipedia": {"articles": [{"lang": "en", "title": "Video game industry"}]}}
]}
```

How to pick keys so the numbers mean something:
- **Queries name the change, not the area.** "layoffs", "student visa refused", "AI scribe" - not
  "gamedev", "education", "AI". A broad word counts everything and moves with the size of the site.
- **2-4 queries per source**, in the language of the community. Telegram queries are word stems
  (`увольн` finds «увольнения» and «уволили»).
- **Subreddits and channels where the people of the trend talk**: teachers in r/Teachers, developers
  in r/gamedev. Check that the channel or subreddit is public and active.
- **Wikipedia articles** measure public interest. Use the main title, not a redirect: a redirect has
  almost no views.

Keep the keys next to the trend they belong to, in the project's own files, so they change together.

## 2. Check the keys first

```bash
python -I "<skill base directory>/scripts/pulse.py" --topics topics.json --week 2026-W48 --check-keys
```

It prints up to 3 matches per key with the words around them. A short stem catches other words:
"ии" (AI in Russian) matches inside «компании», "омс" inside «Томск», "хит" inside «архитектура».
Fix such keys before a long run: a wrong key makes a confident, wrong line.

## 3. Run it

```bash
python -I "<skill base directory>/scripts/pulse.py" --topics topics.json --week 2026-W48 --out pulse-2026-W48.json
```

- `--env .env` - file with the Reddit keys (default `.env` in the current folder). Keys can also come
  from environment variables. The script never prints them.
- `--sources hn,bluesky` - run only some sources. Without Reddit keys, Reddit is skipped and named in
  `errors`; the other sources still run.
- `--pause 1.0` - seconds between requests. Keep it at 1 or more: these are free services.
- `--week 2026-W41..2026-W48` - a range of weeks for history. The file is saved after every week, and a
  line on stderr says how many weeks are done and about how long the rest will take. Measure the first
  week before you promise a time: one week of 24 topics is about 2.5 minutes.

The skill's base directory is shown when the skill loads. Tests: `python -m unittest` in `scripts/`.

## 4. Read the result

```json
{"week": "2026-W48", "from": "2026-11-23", "to": "2026-11-29",
 "topics": {"game-jobs": {"reddit": {"posts": 23, "comments": 410}, "hn": {"stories": 2, "points": 140, "comments": 61},
                          "bluesky": {"posts": 7, "likes": 121}, "telegram": {"posts": 3, "views": 5400},
                          "wikipedia": {"views": 31000}}},
 "errors": []}
```

Raw numbers from different sources cannot be added: Reddit is large, Hacker News is small. Compare
**each source with itself**. `scripts/index.py` does it:

```bash
python -I "<skill base directory>/scripts/index.py" pulse-*.json --out pulse-index.json
```

Files merge by week, topic and source, so a re-run of one failed source adds to the rest. The method:

1. For each topic and source, take the median over all weeks. A week where the source failed is a gap,
   not a zero.
2. Index = this week / median × 100. 100 is a usual week; 200 is twice as much talk.
3. The topic's pulse is the median of its source indexes. A median keeps one noisy source from
   deciding alone.
4. Show the pulse as a thin line beside the news line of the same trend. Rising together - a strong
   trend. Only one rising - noise, a spike, or press ahead of people.

A source with fewer than 3 posts a week is noise: mark it, do not draw a line from it.

## Sources: what works and its limits

| Source | Key | What it gives | Limits and traps |
|---|---|---|---|
| Reddit | free app, read-only | posts and comments in the week per subreddit and query | Without OAuth every request is blocked (403). Access is by request: Reddit Help, "Data Access Request", role "developer". Search works by relevance windows, so very old weeks are partial. |
| Hacker News (Algolia) | none | stories, points, comments in the week | Fuzzy search: the script quotes the query and turns typo tolerance off. |
| Bluesky | none | post count (`hitsTotal`, up to 10 000) and likes | Use `api.bsky.app`; `public.api.bsky.app` answers 403. Without login only the first page of a search is given (a second page is 403), so the script reads `hitsTotal` from the first page. It searches words, not phrases, so the script quotes a query of several words. `hitsTotal` stops at 10 000: a topic at the cap cannot rise. |
| Telegram | none | posts with the query and their views, per public channel | Reads the public preview `t.me/s/<channel>`; a wrong channel name redirects. Only public channels. |
| Wikipedia | none | page views of articles in the week | Daily data with one day of delay; weekly granularity is not offered, the script sums days. |

Checked by live requests on 2026-11-30. Google Trends answers 429 to scripts and has no free API, so it
is not here. X, TikTok, Instagram and LinkedIn need paid access.

## Rules

- **Read-only.** The script only reads public data. It never posts, votes, comments or sends messages.
- **Numbers only.** No usernames, post texts or links are kept. The output is counts per topic.
- **Keys stay local.** Keys live in `.env` or environment variables, the `.env` file is in `.gitignore`,
  and neither the keys nor the Reddit token reach the output or the console.
- **Be polite.** One run a week, a pause between requests, the User-Agent names the script.
