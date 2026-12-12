"""Turn weekly counts from pulse.py into a discussion index per topic.

Usage:
    python -I index.py <pulse_file> [<pulse_file> ...] --out pulse-index.json

Each pulse file is the output of pulse.py, one week or {"weeks": [...]}. Files merge by week,
topic and source; a later file wins for the sources it has. The output:

    {"weeks": ["2026-W41", ...],
     "trends": {"<topic id>": {"index": [100, 120, None, ...], "sources": {"hn": [..], ...}}}}

Index of a source in a week = count / median of that source over all weeks x 100.
The topic's index = median of its source indexes. A week where a source failed is a gap (None),
not a zero: a zero would draw a false drop. A source with a median below MIN_BASE posts
a week is noise and is left out. The main count per source is posts or stories or views.
"""
import json
import statistics
import sys
from pathlib import Path

MAIN = {"reddit": "posts", "hn": "stories", "bluesky": "posts", "telegram": "posts", "wikipedia": "views"}
MIN_BASE = {"reddit": 3, "hn": 2, "bluesky": 3, "telegram": 2, "wikipedia": 50}


def load_weeks(files):
    """Merge by week, topic and source: a later file adds or replaces single sources, so a
    re-run of one source (for example after it failed) does not wipe the others."""
    weeks = {}
    for f in files:
        doc = json.loads(Path(f).read_text(encoding="utf-8"))
        for w in doc.get("weeks", [doc]):
            cur = weeks.setdefault(w["week"], {"week": w["week"], "topics": {}})
            for tid, row in w["topics"].items():
                cur["topics"].setdefault(tid, {}).update(row)
    return [weeks[k] for k in sorted(weeks)]


def build(weeks):
    ids = sorted({t for w in weeks for t in w["topics"]})
    out = {"weeks": [w["week"] for w in weeks], "trends": {}}
    for tid in ids:
        sources, idx = {}, []
        for src, field in MAIN.items():
            # None = the source failed that week (see errors); it is a gap, not a zero.
            series = [w["topics"].get(tid, {}).get(src, {}).get(field) for w in weeks]
            known = [v for v in series if v is not None]
            if not known:
                continue
            base = statistics.median(known)
            if base < MIN_BASE[src]:
                continue
            sources[src] = [None if v is None else round(100 * v / base) for v in series]
        for i in range(len(weeks)):
            row = [s[i] for s in sources.values() if s[i] is not None]
            idx.append(round(statistics.median(row)) if row else None)
        out["trends"][tid] = {"index": idx, "sources": sources}
    return out


def main(argv):
    if "--out" not in argv:
        raise SystemExit("usage: index.py <pulse_file> [...] --out <file>")
    i = argv.index("--out")
    out_path, files = Path(argv[i + 1]), argv[:i] + argv[i + 2:]
    result = build(load_weeks(files))
    out_path.write_text(json.dumps(result, ensure_ascii=False, indent=1), encoding="utf-8")
    alive = sum(1 for t in result["trends"].values() if t["sources"])
    print(f"{len(result['weeks'])} weeks, {alive} of {len(result['trends'])} topics with a usable signal -> {out_path}")


if __name__ == "__main__":
    main(sys.argv[1:])
