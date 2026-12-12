"""Count how much people discuss a set of topics in one ISO week, from free public sources.

Read-only. The script never posts, votes or sends messages. It keeps only numbers per topic
and source: no usernames, no post texts.

Usage:
    python -I pulse.py --topics topics.json --week 2026-W48 [--out pulse-2026-W48.json]
                       [--env .env] [--sources reddit,hn,bluesky,telegram,wikipedia] [--pause 1.0]

Sources:
    reddit     Reddit Data API, application-only OAuth (read-only). Needs REDDIT_CLIENT_ID and
               REDDIT_CLIENT_SECRET in the environment or in the --env file.
    hn         Hacker News search by Algolia. No key.
    bluesky    Bluesky public search (api.bsky.app). No key.
    telegram   Public channel previews at t.me/s/<channel>. No key.
    wikipedia  Wikimedia page views per article. No key.

Only the Python standard library is used, so the script runs anywhere Python 3.9+ runs.
"""
import argparse
import base64
import datetime as dt
import html
import json
import os
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

USER_AGENT = "aiko-pulse/1.0 (read-only weekly counts; https://github.com/Slayumind/aiko)"
SOURCES = ["reddit", "hn", "bluesky", "telegram", "wikipedia"]


# ---------- week and environment ----------

def week_window(week_id):
    """ISO week like 2026-W48 -> (start, end) as UTC datetimes, end exclusive."""
    m = re.fullmatch(r"(\d{4})-W(\d{2})", week_id)
    if not m:
        raise ValueError(f"week must look like 2026-W48, got {week_id!r}")
    monday = dt.date.fromisocalendar(int(m.group(1)), int(m.group(2)), 1)
    start = dt.datetime(monday.year, monday.month, monday.day, tzinfo=dt.timezone.utc)
    return start, start + dt.timedelta(days=7)


def week_range(spec):
    """'2026-W48' -> ['2026-W48']; '2026-W41..2026-W48' -> every ISO week in between."""
    first, _, last = spec.partition("..")
    start, _ = week_window(first)
    end, _ = week_window(last or first)
    out = []
    while start <= end:
        y, w, _ = start.isocalendar()
        out.append(f"{y}-W{w:02d}")
        start += dt.timedelta(days=7)
    return out


def load_env(path):
    """Read KEY=VALUE lines. Comments and empty lines are skipped. Values are never printed."""
    values = {}
    if path and os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if not line or line.startswith("#") or "=" not in line:
                    continue
                key, _, value = line.partition("=")
                values[key.strip()] = value.strip().strip('"').strip("'")
    for key in ("REDDIT_CLIENT_ID", "REDDIT_CLIENT_SECRET"):
        if os.environ.get(key):
            values[key] = os.environ[key]
    return values


# ---------- HTTP ----------

class Http:
    """Small HTTP client with a pause between requests. Tests replace `fetch`."""

    def __init__(self, pause=1.0):
        self.pause = pause
        self._last = 0.0
        self._cache = {}  # GET answers of this run, so a channel page is read once for many topics and weeks

    def fetch(self, url, headers=None, data=None):
        key = None if data is not None or headers else url
        if key in self._cache:
            return self._cache[key]
        result = self._fetch(url, headers, data)
        if key and result[0] == 200:
            self._cache[key] = result
        return result

    def _fetch(self, url, headers=None, data=None):
        wait = self.pause - (time.monotonic() - self._last)
        if wait > 0:
            time.sleep(wait)
        req = urllib.request.Request(url, data=data, headers={"User-Agent": USER_AGENT, **(headers or {})})
        for attempt in (1, 2):
            try:
                with urllib.request.urlopen(req, timeout=30) as resp:
                    return resp.status, resp.read().decode("utf-8", "replace")
            except urllib.error.HTTPError as e:
                return e.code, ""
            except (urllib.error.URLError, TimeoutError, ConnectionError, OSError):
                # A dropped connection or a timeout: wait and try once more, then report status 0.
                if attempt == 2:
                    return 0, ""
                time.sleep(max(self.pause, 1) * 5)
            finally:
                self._last = time.monotonic()

    def json(self, url, headers=None, data=None):
        status, body = self.fetch(url, headers, data)
        if status != 200:
            raise SourceError(f"HTTP {status} from {urllib.parse.urlsplit(url).netloc}")
        return json.loads(body)


class SourceError(Exception):
    pass


def in_window(ts, start, end):
    return start.timestamp() <= ts < end.timestamp()


# ---------- sources ----------

def reddit_token(http, env):
    cid, secret = env.get("REDDIT_CLIENT_ID"), env.get("REDDIT_CLIENT_SECRET")
    if not cid or not secret:
        raise SourceError("REDDIT_CLIENT_ID and REDDIT_CLIENT_SECRET are not set")
    auth = base64.b64encode(f"{cid}:{secret}".encode()).decode()
    body = http.json("https://www.reddit.com/api/v1/access_token",
                     headers={"Authorization": f"Basic {auth}"},
                     data=b"grant_type=client_credentials")
    if "access_token" not in body:
        raise SourceError("Reddit did not return a token")
    return body["access_token"]


def reddit_count(http, token, conf, start, end, max_pages=5):
    """Posts and comments in the window that match the queries, per subreddit search."""
    age_days = (dt.datetime.now(dt.timezone.utc) - start).days
    span = "week" if age_days <= 7 else "month" if age_days <= 31 else "year"
    seen, posts, comments = set(), 0, 0
    for sub in conf.get("subreddits", []):
        for q in conf.get("queries", []):
            after = None
            for _ in range(max_pages):
                params = {"q": q, "restrict_sr": "1", "sort": "new", "t": span, "limit": "100"}
                if after:
                    params["after"] = after
                url = f"https://oauth.reddit.com/r/{urllib.parse.quote(sub)}/search?" + urllib.parse.urlencode(params)
                data = http.json(url, headers={"Authorization": f"Bearer {token}"})
                children = data.get("data", {}).get("children", [])
                older = False
                for ch in children:
                    p = ch.get("data", {})
                    ts = p.get("created_utc", 0)
                    if ts < start.timestamp():
                        older = True
                    if in_window(ts, start, end) and p.get("id") not in seen:
                        seen.add(p.get("id"))
                        posts += 1
                        comments += int(p.get("num_comments", 0))
                after = data.get("data", {}).get("after")
                if older or not after:
                    break
    return {"posts": posts, "comments": comments}


def hn_count(http, conf, start, end):
    stories, points, comments = 0, 0, 0
    for q in conf.get("queries", []):
        params = {"query": f'"{q}"', "tags": "story", "typoTolerance": "false", "hitsPerPage": "100",
                  "numericFilters": f"created_at_i>={int(start.timestamp())},created_at_i<{int(end.timestamp())}"}
        data = http.json("https://hn.algolia.com/api/v1/search?" + urllib.parse.urlencode(params))
        stories += int(data.get("nbHits", 0))
        for h in data.get("hits", []):
            points += int(h.get("points") or 0)
            comments += int(h.get("num_comments") or 0)
    return {"stories": stories, "points": points, "comments": comments}


def phrase(q):
    """Bluesky searches words, not phrases: "game ban" also finds a football player's 2-game ban.
    A query of several words goes in quotes so the words must stand together."""
    q = q.strip()
    return f'"{q}"' if " " in q and not q.startswith('"') else q


def bluesky_count(http, conf, start, end):
    """One request per query. Anonymous search answers 403 to a second page (checked 2026-11-30),
    and the first page already carries hitsTotal, the number of posts in the window (capped at 10 000).
    Likes are summed over the first 100 posts only."""
    posts, likes = 0, 0
    iso = lambda d: d.strftime("%Y-%m-%dT%H:%M:%SZ")
    for q in conf.get("queries", []):
        params = {"q": phrase(q), "since": iso(start), "until": iso(end), "limit": "100", "sort": "latest"}
        if conf.get("lang"):
            params["lang"] = conf["lang"]
        data = http.json("https://api.bsky.app/xrpc/app.bsky.feed.searchPosts?" + urllib.parse.urlencode(params))
        batch = data.get("posts", [])
        total = data.get("hitsTotal")  # capped at 10 000: a topic at the cap cannot rise further
        posts += total if isinstance(total, int) else len(batch)
        likes += sum(int(p.get("likeCount") or 0) for p in batch)
    return {"posts": posts, "likes": likes}


_TG_POST = re.compile(r'data-post="([^"/]+)/(\d+)"')
_TG_TIME = re.compile(r'<time datetime="([^"]+)"')
_TG_VIEWS = re.compile(r'class="tgme_widget_message_views">([^<]+)<')
_TG_TEXT = re.compile(r'class="tgme_widget_message_text[^"]*"[^>]*>(.*?)</div>', re.S)


def _views(text):
    text = text.strip().upper().replace(",", ".")
    mult = 1000 if text.endswith("K") else 1_000_000 if text.endswith("M") else 1
    try:
        return int(float(text.rstrip("KM")) * mult)
    except ValueError:
        return 0


def telegram_parse(page):
    """Messages of one t.me/s page: (id, timestamp, views, text)."""
    out = []
    parts = _TG_POST.split(page)
    # split gives [head, channel, id, chunk, channel, id, chunk, ...]
    for i in range(1, len(parts) - 2, 3):
        msg_id, chunk = int(parts[i + 1]), parts[i + 2]
        t = _TG_TIME.search(chunk)
        if not t:
            continue
        ts = dt.datetime.fromisoformat(t.group(1)).timestamp()
        v = _TG_VIEWS.search(chunk)
        m = _TG_TEXT.search(chunk)
        text = html.unescape(re.sub(r"<[^>]+>", " ", m.group(1))) if m else ""
        out.append((msg_id, ts, _views(v.group(1)) if v else 0, text))
    return out


def telegram_count(http, conf, start, end, max_pages=40):
    queries = [q.lower() for q in conf.get("queries", [])]
    posts, views = 0, 0
    for channel in conf.get("channels", []):
        before = None
        for _ in range(max_pages):
            url = f"https://t.me/s/{urllib.parse.quote(channel)}" + (f"?before={before}" if before else "")
            status, page = http.fetch(url)
            if status != 200:
                raise SourceError(f"HTTP {status} from t.me/s/{channel}")
            msgs = telegram_parse(page)
            if not msgs:
                break
            for _, ts, v, text in msgs:
                if in_window(ts, start, end) and (not queries or any(q in text.lower() for q in queries)):
                    posts += 1
                    views += v
            before = min(m[0] for m in msgs)
            if min(m[1] for m in msgs) < start.timestamp():
                break
    return {"posts": posts, "views": views}


def wikipedia_count(http, conf, start, end):
    views = 0
    last = end - dt.timedelta(days=1)
    for art in conf.get("articles", []):
        lang, title = art.get("lang", "en"), art["title"].replace(" ", "_")
        url = ("https://wikimedia.org/api/rest_v1/metrics/pageviews/per-article/"
               f"{lang}.wikipedia/all-access/user/{urllib.parse.quote(title, safe='')}/daily/"
               f"{start:%Y%m%d}/{last:%Y%m%d}")
        status, body = http.fetch(url)
        if status == 404:
            continue  # no views recorded, or the title is wrong; listed in errors by the caller
        if status != 200:
            raise SourceError(f"HTTP {status} from wikimedia.org")
        views += sum(int(i.get("views", 0)) for i in json.loads(body).get("items", []))
    return {"views": views}


# ---------- run ----------

def run(topics, week_id, sources, env, http):
    start, end = week_window(week_id)
    result = {"week": week_id, "from": start.date().isoformat(), "to": (end - dt.timedelta(days=1)).date().isoformat(),
              "topics": {}, "errors": []}
    token = None
    if "reddit" in sources and any("reddit" in t for t in topics):
        try:
            token = reddit_token(http, env)
        except SourceError as e:
            result["errors"].append(f"reddit: {e}")
    counters = {
        "reddit": lambda c: reddit_count(http, token, c, start, end) if token else None,
        "hn": lambda c: hn_count(http, c, start, end),
        "bluesky": lambda c: bluesky_count(http, c, start, end),
        "telegram": lambda c: telegram_count(http, c, start, end),
        "wikipedia": lambda c: wikipedia_count(http, c, start, end),
    }
    for topic in topics:
        row = {}
        for src in sources:
            if src not in topic:
                continue
            try:
                value = counters[src](topic[src])
                if value is not None:
                    row[src] = value
            except (SourceError, ValueError, KeyError) as e:
                result["errors"].append(f"{topic['id']} {src}: {e}")
        result["topics"][topic["id"]] = row
    return result


def _snippet(text, q, width=40):
    i = text.lower().find(q.lower())
    if i < 0:
        return text[:width * 2].replace("\n", " ")
    return "..." + text[max(0, i - width):i + len(q) + width].replace("\n", " ") + "..."


def check_keys(topics, week_id, sources, http):
    """Print a few matches for every key, so a key that catches other words shows up before a long run.
    Example: the stem "ии" also matches inside "компании"; "омс" matches inside "Томск"."""
    start, end = week_window(week_id)
    out = sys.stdout
    for t in topics:
        print(f"== {t['id']}", file=out)
        tg = t.get("telegram") if "telegram" in sources else None
        if tg:
            for channel in tg.get("channels", []):
                status, page = http.fetch(f"https://t.me/s/{urllib.parse.quote(channel)}")
                msgs = telegram_parse(page) if status == 200 else []
                for q in tg.get("queries", []):
                    hits = [m[3] for m in msgs if q.lower() in m[3].lower()][:3]
                    print(f"  telegram {channel} {q!r}: {len(hits)} on the first page", file=out)
                    for h in hits:
                        print(f"    {_snippet(h, q)}", file=out)
        hn = t.get("hn") if "hn" in sources else None
        if hn:
            for q in hn.get("queries", []):
                params = {"query": f'"{q}"', "tags": "story", "typoTolerance": "false", "hitsPerPage": "3",
                          "numericFilters": f"created_at_i>={int(start.timestamp())},created_at_i<{int(end.timestamp())}"}
                try:
                    data = http.json("https://hn.algolia.com/api/v1/search?" + urllib.parse.urlencode(params))
                except SourceError as e:
                    print(f"  hn {q!r}: {e}", file=out)
                    continue
                print(f"  hn {q!r}: {data.get('nbHits', 0)} stories", file=out)
                for h in data.get("hits", [])[:3]:
                    print(f"    {h.get('title', '')[:100]}", file=out)
        bs = t.get("bluesky") if "bluesky" in sources else None
        if bs:
            for q in bs.get("queries", []):
                params = {"q": phrase(q), "since": start.strftime("%Y-%m-%dT%H:%M:%SZ"),
                          "until": end.strftime("%Y-%m-%dT%H:%M:%SZ"), "limit": "3", "sort": "latest"}
                if bs.get("lang"):
                    params["lang"] = bs["lang"]
                try:
                    data = http.json("https://api.bsky.app/xrpc/app.bsky.feed.searchPosts?" + urllib.parse.urlencode(params))
                except SourceError as e:
                    print(f"  bluesky {q!r}: {e}", file=out)
                    continue
                print(f"  bluesky {q!r}: {data.get('hitsTotal', '?')} posts", file=out)
                for p in data.get("posts", [])[:3]:
                    print(f"    {_snippet(p.get('record', {}).get('text', ''), q.split()[0])}", file=out)
        wk = t.get("wikipedia") if "wikipedia" in sources else None
        if wk:
            for a in wk.get("articles", []):
                one = wikipedia_count(http, {"articles": [a]}, start, end)
                note = "" if one["views"] else "  <- no views: check the title, a redirect has none"
                print(f"  wikipedia {a.get('lang', 'en')}:{a['title']}: {one['views']} views{note}", file=out)


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--topics", required=True, help="JSON file with {'topics': [...]}")
    ap.add_argument("--week", required=True, help="ISO week, e.g. 2026-W48, or a range 2026-W41..2026-W48")
    ap.add_argument("--out", help="write the result here; default: print to stdout")
    ap.add_argument("--env", default=".env", help="file with REDDIT_CLIENT_ID and REDDIT_CLIENT_SECRET")
    ap.add_argument("--sources", default=",".join(SOURCES))
    ap.add_argument("--pause", type=float, default=1.0, help="seconds between requests")
    ap.add_argument("--check-keys", action="store_true",
                    help="show 3 matches per key for the last week instead of counting; run before the first count")
    args = ap.parse_args(argv)
    # Post texts carry emoji; a Windows console in cp1251 cannot print them and the run would stop.
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8", errors="replace")
    with open(args.topics, encoding="utf-8") as f:
        topics = json.load(f)["topics"]
    sources = [s for s in args.sources.split(",") if s in SOURCES]
    http, env = Http(args.pause), load_env(args.env)
    weeks = week_range(args.week)
    if args.check_keys:
        check_keys(topics, weeks[-1], sources, http)
        return 0
    results = []
    began = time.monotonic()
    for k, w in enumerate(weeks, 1):
        results.append(run(topics, w, sources, env, http))
        spent = (time.monotonic() - began) / 60
        left = spent / k * (len(weeks) - k)
        print(f"week {k} of {len(weeks)} ({w}) done, {spent:.1f} min so far, about {left:.0f} min left",
              file=sys.stderr, flush=True)
        if args.out:  # write after every week, so a crash keeps what is done
            save(args.out, results)
    if not args.out:
        print(json.dumps(results[0] if len(results) == 1 else {"weeks": results}, ensure_ascii=False, indent=1))
    else:
        errors = sum(len(r["errors"]) for r in results)
        print(f"{args.week}: {len(topics)} topics, {len(weeks)} weeks, {errors} errors -> {args.out}")
    return 0


def save(path, results):
    doc = results[0] if len(results) == 1 else {"weeks": results}
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        f.write(json.dumps(doc, ensure_ascii=False, indent=1))
    os.replace(tmp, path)


if __name__ == "__main__":
    sys.exit(main())
