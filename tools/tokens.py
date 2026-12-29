"""Writes the design values of both windows from one list.

tools/tokens.json comes from keyline, the design system of Aiko, which lives in a repository of its
own. Do not edit it by hand. Run this from the repository root when the list has changed:

    python tools/tokens.py            # write the values into both windows
    python tools/tokens.py --check    # change nothing, exit with 1 when a window is behind

It rewrites the part between the BEGIN and END marks of src/Aiko.App/Theme/Tokens.xaml and of
mac/Sources/AikoMac/Theme.swift. Everything outside the marks is written by hand: the font, the
shadow effect, the icon paths and the colours SwiftUI and AppKit build from these numbers. A value
typed in a second place would drift apart; TokensSourceTests fails when a window holds a value the
list does not. The curves of motion are not written anywhere: CubicBezier holds them in both cores,
and the same tests compare them with the list.
"""

import io
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)

XAML = os.path.join(ROOT, "src", "Aiko.App", "Theme", "Tokens.xaml")
SWIFT = os.path.join(ROOT, "mac", "Sources", "AikoMac", "Theme.swift")

# Values of keyline that no part of Aiko draws with. The break of a word: keyline keeps it for a number that
# crosses a step, and the limits have no such number in Aiko since the rings went (D-673). The cut corners of
# a small plate at the edge of the screen: Aiko has none since the island went (D-674).
LEFT_OUT = ("ShiftSmall", "GlitchFrames", "CutSmall")

BEGIN = "BEGIN tools/tokens.py: do not edit by hand"
END = "END tools/tokens.py"


def load():
    with io.open(os.path.join(HERE, "tokens.json"), encoding="utf-8") as file:
        return [token for token in json.load(file)["tokens"] if token["name"] not in LEFT_OUT]


def numeric(token):
    """The number of a token that is not a colour or a curve: pixels, a share or milliseconds."""
    return next((token[kind] for kind in ("size", "share", "time") if kind in token), None)


def camel(name):
    return name[0].lower() + name[1:]


def kebab(name):
    return re.sub(r"(?<!^)(?=[A-Z])", "-", name).lower()


def argb(value):
    match = re.fullmatch(r"#([0-9A-F]{2})([0-9A-F]{2})([0-9A-F]{2})([0-9A-F]{2})", value)
    if not match:
        raise SystemExit(f"{value}: a colour is #AARRGGBB in capitals")
    return [int(part, 16) for part in match.groups()]


def number(value):
    return str(int(value)) if float(value).is_integer() else str(value)


def xaml_block(tokens):
    lines = []
    for token in (t for t in tokens if t.get("only") != "mac"):
        if "note" in token:
            lines += ["", f"  <!-- {token['note']} -->"]
        name = token["name"]
        if "color" in token:
            lines.append(f'  <Color x:Key="{name}Color">{token["color"]}</Color>')
            if token.get("brush", True):
                lines.append(f'  <SolidColorBrush x:Key="{name}" Color="{{StaticResource {name}Color}}" />')
        elif numeric(token) is not None:
            lines.append(f'  <sys:Double x:Key="{name}">{number(numeric(token))}</sys:Double>')
    return lines


def swift_colours(tokens):
    lines = []
    for token in (t for t in tokens if "color" in t and t.get("only") != "windows"):
        if "note" in token:
            lines.append(f"        /// {token['note']}")
        alpha, red, green, blue = argb(token["color"])
        tail = "" if alpha == 0xFF else f", alpha: 0x{alpha:02X} / 255.0"
        lines.append(f"        static let {camel(token['name'])} = Rgba(0x{red:02X}, 0x{green:02X}, 0x{blue:02X}{tail})")
    return lines


def swift_sizes(tokens):
    lines = []
    for token in (t for t in tokens if numeric(t) is not None and t.get("only") != "windows"):
        if "note" in token:
            lines.append(f"    /// {token['note']}")
        value = numeric(token)
        kind = "Double" if not float(value).is_integer() else "CGFloat"
        lines.append(f"    static let {camel(token['name'])}: {kind} = {number(value)}")
    return lines


def replace(text, path, mark_open, mark_close, block, part=None):
    """The text with block between the marks; part tells two marked places of one file apart."""
    head = mark_open(BEGIN + (f" ({part})" if part else ""))
    tail = mark_close(END + (f" ({part})" if part else ""))
    start = text.find(head)
    stop = text.find(tail)
    if start < 0 or stop < start:
        raise SystemExit(f"{path}: no marks {head!r} and {tail!r}")
    indent = text[text.rfind("\n", 0, start) + 1:start]
    return text[:start + len(head)] + "\n" + "\n".join(block) + "\n" + indent + text[stop:]


def main():
    unknown = [word for word in sys.argv[1:] if word != "--check"]
    if unknown:
        raise SystemExit(f"unknown: {' '.join(unknown)}; the mockups are written by keyline now")
    tokens = load()
    check = "--check" in sys.argv

    def xaml(text):
        mark = lambda m: f"<!-- {m} -->"
        return replace(text, XAML, mark, mark, xaml_block(tokens))

    def swift(text):
        mark = lambda m: f"// {m}"
        text = replace(text, SWIFT, mark, mark, swift_colours(tokens), "colours")
        return replace(text, SWIFT, mark, mark, swift_sizes(tokens), "sizes")

    behind = []
    for path, written in ((XAML, xaml), (SWIFT, swift)):
        with io.open(path, encoding="utf-8") as file:  # universal newlines: git may write CRLF
            text = file.read()
        wanted = written(text)
        if wanted != text:
            behind.append(os.path.relpath(path, ROOT))
            if not check:
                with io.open(path, "w", encoding="utf-8", newline="") as file:
                    file.write(wanted)

    if not behind:
        print(f"tokens: {len(tokens)} values, both windows are up to date")
        return 0
    print(f"tokens: {'behind the list' if check else 'written'}: {', '.join(behind)}")
    return 1 if check else 0


if __name__ == "__main__":
    sys.exit(main())
