"""Builds the design values of both windows and of the mockups from one list.

Run it from the repository root after editing tools/tokens.json:

    python tools/tokens.py [--css path/to/mockups.html ...]

It rewrites the part between the BEGIN and END marks of src/Aiko.App/Theme/Tokens.xaml and of
mac/Sources/AikoMac/Theme.swift, and of every HTML file given with --css: the :root block of a
mockup page and its design system section, a frame for each group of values. Everything outside the marks is written by hand: the font, the shadow effect, the
icon paths and the colours SwiftUI and AppKit build from these numbers. A value typed in a second
place would drift apart; TokensSourceTests fails when a window holds a value the list does not.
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

BEGIN = "BEGIN tools/tokens.py: do not edit by hand"
END = "END tools/tokens.py"


def load():
    with io.open(os.path.join(HERE, "tokens.json"), encoding="utf-8") as file:
        return json.load(file)["tokens"]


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
        else:
            lines.append(f'  <sys:Double x:Key="{name}">{number(token["size"])}</sys:Double>')
    return lines


def swift_colours(tokens):
    lines = []
    for token in (t for t in tokens if "color" in t):
        if "note" in token:
            lines.append(f"        /// {token['note']}")
        alpha, red, green, blue = argb(token["color"])
        tail = "" if alpha == 0xFF else f", alpha: 0x{alpha:02X} / 255.0"
        lines.append(f"        static let {camel(token['name'])} = Rgba(0x{red:02X}, 0x{green:02X}, 0x{blue:02X}{tail})")
    return lines


def swift_sizes(tokens):
    lines = []
    for token in (t for t in tokens if "size" in t):
        if "note" in token:
            lines.append(f"    /// {token['note']}")
        value = token["size"]
        kind = "Double" if not float(value).is_integer() else "CGFloat"
        lines.append(f"    static let {camel(token['name'])}: {kind} = {number(value)}")
    return lines


def css_block(tokens):
    lines = []
    for token in tokens:
        name = kebab(token["name"])
        if "color" in token:
            alpha, red, green, blue = argb(token["color"])
            value = f"#{red:02x}{green:02x}{blue:02x}" if alpha == 0xFF else f"rgba({red}, {green}, {blue}, {round(alpha / 255, 3)})"
        else:
            value = number(token["size"]) if unitless(token["name"]) else f"{number(token['size'])}px"
        lines.append(f"    --{name}: {value};")
    return lines


def unitless(name):
    """A share or an opacity has no unit in CSS: OffOpacity 0.45, LineShare 1.45. Every other size is
    pixels."""
    return name.endswith(("Opacity", "Share"))


def html_escape(text):
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def system_block(tokens):
    """The design system page of the mockups: every value with its name, number and note."""
    lines = []
    group = []

    def flush():
        if not group:
            return
        note = group[0].get("note", "")
        lines.append('    <div class="frame ds-group">')
        if note:
            lines.append(f'      <p class="note">{html_escape(note)}</p>')
        lines.append('      <div class="ds-row">')
        for token in group:
            name = token["name"]
            if "color" in token:
                sample = f'<span class="ds-swatch" style="background: var(--{kebab(name)})"></span>'
                value = token["color"]
            else:
                sample = '<span class="ds-size"></span>'
                value = number(token["size"])
            only = " · mac" if token.get("only") == "mac" else ""
            lines.append(f'        <div class="ds-item">{sample}<span class="ds-name">{name}</span><span class="ds-value">{value}{only}</span></div>')
        lines.append("      </div>")
        lines.append("    </div>")
        group.clear()

    for token in tokens:
        if "note" in token:
            flush()
        group.append(token)
    flush()
    return lines


def replace(path, mark_open, mark_close, block, part=None):
    """Puts block between the marks; part tells two marked places of one file apart."""
    with io.open(path, encoding="utf-8") as file:
        text = file.read()
    head = mark_open(BEGIN + (f" ({part})" if part else ""))
    tail = mark_close(END + (f" ({part})" if part else ""))
    start = text.find(head)
    stop = text.find(tail)
    if start < 0 or stop < start:
        raise SystemExit(f"{path}: no marks {head!r} and {tail!r}")
    indent = text[text.rfind("\n", 0, start) + 1:start]
    text = text[:start + len(head)] + "\n" + "\n".join(block) + "\n" + indent + text[stop:]
    with io.open(path, "w", encoding="utf-8", newline="") as file:
        file.write(text)


def main():
    tokens = load()
    replace(XAML, lambda m: f"<!-- {m} -->", lambda m: f"<!-- {m} -->", xaml_block(tokens))
    replace(SWIFT, lambda m: f"// {m}", lambda m: f"// {m}", swift_colours(tokens), "colours")
    replace(SWIFT, lambda m: f"// {m}", lambda m: f"// {m}", swift_sizes(tokens), "sizes")
    pages = sys.argv[sys.argv.index("--css") + 1:] if "--css" in sys.argv else []
    for page in pages:
        replace(page, lambda m: f"/* {m} */", lambda m: f"/* {m} */", css_block(tokens))
        replace(page, lambda m: f"<!-- {m} -->", lambda m: f"<!-- {m} -->", system_block(tokens), "design system")
    print(f"tokens: {len(tokens)} values written to Tokens.xaml, Theme.swift and {len(pages)} page(s)")


if __name__ == "__main__":
    main()
