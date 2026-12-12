"""Tests for pulse.py. Run from this folder: python -m unittest. No network is used."""

import contextlib
import datetime as dt
import io
import json
import os
import tempfile
import unittest

import pulse

WEEK = "2026-W48"  # 2026-11-23 .. 2026-11-29 UTC
IN_WEEK = dt.datetime(2026, 11, 25, 12, tzinfo=dt.timezone.utc).timestamp()
BEFORE_WEEK = dt.datetime(2026, 11, 20, 12, tzinfo=dt.timezone.utc).timestamp()


class FakeHttp(pulse.Http):
    """Answers by URL prefix and records every request."""

    def __init__(self, routes):
        super().__init__(pause=0)
        self.routes = routes
        self.calls = []

    def fetch(self, url, headers=None, data=None):
        self.calls.append((url, headers or {}, data))
        for prefix, answer in self.routes:
            if url.startswith(prefix):
                status, body = answer(url) if callable(answer) else answer
                return status, body if isinstance(body, str) else json.dumps(body)
        return 404, ""


def tg_page(messages):
    blocks = []
    for msg_id, iso, views, text in messages:
        blocks.append(
            f'<div class="tgme_widget_message" data-post="chan/{msg_id}">'
            f'<div class="tgme_widget_message_text js-message_text" dir="auto">{text}</div>'
            f'<span class="tgme_widget_message_views">{views}</span>'
            f'<time datetime="{iso}" class="time">x</time></div>')
    return "<html>" + "".join(blocks) + "</html>"


class WeekTests(unittest.TestCase):
    def test_week_window_is_monday_to_monday_utc(self):
        start, end = pulse.week_window(WEEK)
        self.assertEqual(start.isoformat(), "2026-11-23T00:00:00+00:00")
        self.assertEqual(end.isoformat(), "2026-11-30T00:00:00+00:00")

    def test_bad_week_is_rejected(self):
        with self.assertRaises(ValueError):
            pulse.week_window("2026-48")


class RangeTests(unittest.TestCase):
    def test_week_range_crosses_a_year(self):
        self.assertEqual(pulse.week_range("2026-W52..2027-W02"), ["2026-W52", "2026-W53", "2027-W01", "2027-W02"])

    def test_single_week(self):
        self.assertEqual(pulse.week_range("2026-W48"), ["2026-W48"])


class CacheTests(unittest.TestCase):
    def test_same_get_is_fetched_once(self):
        http = pulse.Http(pause=0)
        calls = []
        http._fetch = lambda url, headers=None, data=None: calls.append(url) or (200, "x")
        http.fetch("https://t.me/s/chan"); http.fetch("https://t.me/s/chan")
        self.assertEqual(len(calls), 1)


class NetworkTests(unittest.TestCase):
    def test_a_dropped_connection_becomes_status_zero_after_one_retry(self):
        import urllib.error
        http = pulse.Http(pause=0)
        calls = []
        def boom(*a, **k):
            calls.append(1)
            raise urllib.error.URLError("timed out")
        orig = pulse.urllib.request.urlopen
        pulse.urllib.request.urlopen = boom
        orig_sleep = pulse.time.sleep
        pulse.time.sleep = lambda s: None
        try:
            self.assertEqual(http.fetch("https://example.org/x"), (0, ""))
        finally:
            pulse.urllib.request.urlopen = orig
            pulse.time.sleep = orig_sleep
        self.assertEqual(len(calls), 2)


class CheckKeysTests(unittest.TestCase):
    def test_check_keys_shows_the_word_a_stem_caught(self):
        page = tg_page([(5, "2026-11-25T10:00:00+00:00", "10", "Выручка компании выросла")])
        http = FakeHttp([("https://t.me/s/", (200, page))])
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            pulse.check_keys([{"id": "ai", "telegram": {"channels": ["chan"], "queries": ["ии"]}}], WEEK, ["telegram"], http)
        self.assertIn("компании", out.getvalue())


class IndexTests(unittest.TestCase):
    def test_failed_week_is_a_gap_not_a_zero(self):
        import index
        weeks = [{"week": f"2026-W4{i}", "topics": {"t": {"bluesky": {"posts": 10}}}} for i in range(1, 4)]
        weeks.append({"week": "2026-W44", "topics": {"t": {}}})
        result = index.build(weeks)
        self.assertEqual(result["trends"]["t"]["index"], [100, 100, 100, None])

    def test_later_file_adds_a_source_without_wiping_others(self):
        import index
        with tempfile.TemporaryDirectory() as d:
            a, b = os.path.join(d, "a.json"), os.path.join(d, "b.json")
            with open(a, "w", encoding="utf-8") as f:
                json.dump({"week": WEEK, "topics": {"t": {"hn": {"stories": 3}}}}, f)
            with open(b, "w", encoding="utf-8") as f:
                json.dump({"week": WEEK, "topics": {"t": {"bluesky": {"posts": 9}}}}, f)
            merged = index.load_weeks([a, b])
        self.assertEqual(set(merged[0]["topics"]["t"]), {"hn", "bluesky"})


class EnvTests(unittest.TestCase):
    def test_env_file_skips_comments_and_empty_values_stay_empty(self):
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, ".env")
            with open(path, "w", encoding="utf-8") as f:
                f.write("# comment\nREDDIT_CLIENT_ID=abc\nREDDIT_CLIENT_SECRET=\n")
            old = {k: os.environ.pop(k, None) for k in ("REDDIT_CLIENT_ID", "REDDIT_CLIENT_SECRET")}
            try:
                env = pulse.load_env(path)
            finally:
                for k, v in old.items():
                    if v is not None:
                        os.environ[k] = v
        self.assertEqual(env["REDDIT_CLIENT_ID"], "abc")
        self.assertEqual(env["REDDIT_CLIENT_SECRET"], "")


class SourceTests(unittest.TestCase):
    def test_hn_sums_hits_points_and_comments(self):
        http = FakeHttp([("https://hn.algolia.com/", (200, {"nbHits": 3, "hits": [
            {"points": 10, "num_comments": 4}, {"points": None, "num_comments": 1}]}))])
        start, end = pulse.week_window(WEEK)
        self.assertEqual(pulse.hn_count(http, {"queries": ["layoffs"]}, start, end),
                         {"stories": 3, "points": 10, "comments": 5})
        self.assertIn("created_at_i%3E%3D", http.calls[0][0])

    def test_bluesky_prefers_hits_total(self):
        http = FakeHttp([("https://api.bsky.app/", (200, {"hitsTotal": 42, "posts": [{"likeCount": 2}], "cursor": None}))])
        start, end = pulse.week_window(WEEK)
        self.assertEqual(pulse.bluesky_count(http, {"queries": ["edtech"]}, start, end), {"posts": 42, "likes": 2})
        self.assertEqual(len(http.calls), 1, "never asks for a second page: anonymous search refuses it")

    def test_bluesky_quotes_a_phrase(self):
        http = FakeHttp([("https://api.bsky.app/", (200, {"hitsTotal": 1, "posts": []}))])
        start, end = pulse.week_window(WEEK)
        pulse.bluesky_count(http, {"queries": ["game ban", "EHR"]}, start, end)
        self.assertIn("q=%22game+ban%22", http.calls[0][0])
        self.assertIn("q=EHR&", http.calls[1][0])

    def test_telegram_counts_only_matching_posts_inside_the_week(self):
        page = tg_page([
            (10, "2026-11-25T10:00:00+00:00", "1.2K", "Студия объявила <b>увольнения</b>"),
            (9, "2026-11-24T10:00:00+00:00", "500", "Новый трейлер"),
            (8, "2026-11-20T10:00:00+00:00", "900", "Сокращения и увольнения"),
        ])
        http = FakeHttp([("https://t.me/s/", (200, page))])
        start, end = pulse.week_window(WEEK)
        self.assertEqual(pulse.telegram_count(http, {"channels": ["chan"], "queries": ["увольн"]}, start, end),
                         {"posts": 1, "views": 1200})
        self.assertEqual(len(http.calls), 1, "stops paging once a page reaches before the week")

    def test_wikipedia_sums_daily_views_and_skips_missing_articles(self):
        http = FakeHttp([
            ("https://wikimedia.org/api/rest_v1/metrics/pageviews/per-article/en.wikipedia/all-access/user/Missing",
             (404, "")),
            ("https://wikimedia.org/", (200, {"items": [{"views": 100}, {"views": 50}]})),
        ])
        start, end = pulse.week_window(WEEK)
        conf = {"articles": [{"title": "Grand Theft Auto VI"}, {"title": "Missing"}]}
        self.assertEqual(pulse.wikipedia_count(http, conf, start, end), {"views": 150})
        self.assertIn("/daily/20261123/20261129", http.calls[0][0])

    def test_reddit_counts_posts_in_window_once(self):
        listing = {"data": {"after": None, "children": [
            {"data": {"id": "a", "created_utc": IN_WEEK, "num_comments": 7}},
            {"data": {"id": "b", "created_utc": BEFORE_WEEK, "num_comments": 99}},
        ]}}
        http = FakeHttp([("https://oauth.reddit.com/", (200, listing))])
        start, end = pulse.week_window(WEEK)
        conf = {"subreddits": ["gamedev"], "queries": ["layoffs", "laid off"]}
        self.assertEqual(pulse.reddit_count(http, "token", conf, start, end), {"posts": 1, "comments": 7})


class RunTests(unittest.TestCase):
    def test_missing_reddit_keys_become_an_error_and_other_sources_still_run(self):
        http = FakeHttp([("https://hn.algolia.com/", (200, {"nbHits": 1, "hits": []}))])
        topics = [{"id": "jobs", "reddit": {"subreddits": ["gamedev"], "queries": ["layoffs"]},
                   "hn": {"queries": ["layoffs"]}}]
        result = pulse.run(topics, WEEK, ["reddit", "hn"], {}, http)
        self.assertEqual(result["topics"]["jobs"], {"hn": {"stories": 1, "points": 0, "comments": 0}})
        self.assertTrue(any(e.startswith("reddit:") for e in result["errors"]))

    def test_secrets_never_reach_the_output(self):
        token_answer = (200, {"access_token": "tok"})
        listing = (200, {"data": {"after": None, "children": []}})
        http = FakeHttp([("https://www.reddit.com/api/v1/access_token", token_answer),
                         ("https://oauth.reddit.com/", listing)])
        env = {"REDDIT_CLIENT_ID": "id-SECRET-1", "REDDIT_CLIENT_SECRET": "sec-SECRET-2"}
        topics = [{"id": "jobs", "reddit": {"subreddits": ["gamedev"], "queries": ["x"]}}]
        out = json.dumps(pulse.run(topics, WEEK, ["reddit"], env, http))
        self.assertNotIn("SECRET", out)
        self.assertNotIn("tok", out)

    def test_main_writes_the_result_file(self):
        with tempfile.TemporaryDirectory() as d:
            topics = os.path.join(d, "topics.json")
            out = os.path.join(d, "out.json")
            with open(topics, "w", encoding="utf-8") as f:
                json.dump({"topics": [{"id": "t"}]}, f)
            with contextlib.redirect_stdout(io.StringIO()):
                code = pulse.main(["--topics", topics, "--week", WEEK, "--out", out,
                                   "--env", os.path.join(d, "none.env"), "--sources", "hn"])
            self.assertEqual(code, 0)
            with open(out, encoding="utf-8") as f:
                self.assertEqual(json.load(f)["topics"], {"t": {}})


if __name__ == "__main__":
    unittest.main()
