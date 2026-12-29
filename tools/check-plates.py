"""Measures the plates of chosen items on pictures of the window: python tools/check-plates.py <picture>...

The rule (D-628): a plate fills its place up to the edge of the window or the line beside it. A gap of
1 to 16 points between a plate and that edge fails the check. Pictures are .ppm (read with no library,
so it runs on the Mac too) or .png (needs Pillow). "name@2x.ppm" has two pixels in a point.
"""
import json
import os
import re
import sys


def token(name):
    """A colour of the theme as (red, green, blue), read from tools/tokens.json beside this file: the
    check sees the plates in the colour the window draws them, whatever the theme."""
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "tokens.json"), encoding="utf-8") as file:
        colour = next(item["color"] for item in json.load(file)["tokens"] if item.get("name") == name)
    return tuple(int(colour[at:at + 2], 16) for at in (3, 5, 7))  # #AARRGGBB


RAISED = token("Raised")
TOLERANCE = 2
LEAST_SIDE = 22  # points: a chip of 18 is a label, not a chosen place
WIDEST_GAP = 16  # points: further away it is another part of the window

# Pictures with a Raised rectangle that is no chosen item: there a plate that touches nothing is left out.
NOT_CHOSEN = {"settings-personality": "the bubble of the person in the sample talk"}


# Pictures with no plate to measure: there a frame marks what is chosen, or a row lower than LEAST_SIDE.
NO_PLATE = {
    "office-plan": "the branch and the lens in a frame",
    "office-dashboard": "the branch and the lens in a frame",
    "office-plan-card": "the row of a card, one line of text high",
}


def read(path):
    if path.endswith(".ppm"):
        with open(path, "rb") as file:
            data = file.read()
        head = re.match(rb"P6\s+(\d+)\s+(\d+)\s+255\s", data)
        return int(head[1]), int(head[2]), data[head.end():]
    from PIL import Image
    image = Image.open(path).convert("RGB")
    return image.width, image.height, image.tobytes()


def is_raised(colour):
    return all(abs(value - want) <= TOLERANCE for value, want in zip(colour, RAISED))


def raised(width, height, pixels):
    """A byte for each pixel: 1 where it has the Raised colour."""
    planes = [pixels[at::3].translate(bytes(1 if abs(value - RAISED[at]) <= TOLERANCE else 0 for value in range(256))) for at in range(3)]
    size = width * height
    both = int.from_bytes(planes[0], "big") & int.from_bytes(planes[1], "big") & int.from_bytes(planes[2], "big")
    return both.to_bytes(size, "big")


def find(width, height, mask, least):
    """Rectangles of the mask: a whole top side, then down while both ends have the colour."""
    found = []
    run = re.compile(b"\x01{%d,}" % least)
    for y in range(height):
        row = mask[y * width:(y + 1) * width]
        for match in run.finditer(row):
            left, right = match.span()
            if y and mask[(y - 1) * width + left:(y - 1) * width + right].count(1) > (right - left) // 2:
                continue  # not the top side
            bottom = y
            while bottom < height and mask[bottom * width + left] and mask[bottom * width + right - 1]:
                bottom += 1
            if bottom - y >= least:
                found.append((left, y, right, bottom))
    return found


def faults(width, height, pixels, plate, widest, name):
    """The gaps that break the rule. A row from side to side in a list may have room above and below."""
    found = list(gaps(width, height, pixels, plate, widest))
    across = {side for side, _, _ in found} & {"left", "right"}
    left, top, right, bottom = plate
    if not across and (left == 0 or right == width or right - left > 4 * (bottom - top)):
        return []
    if name.split("@")[0].removesuffix(".png") in NOT_CHOSEN and len(found) > 1:
        return []
    return found


def gaps(width, height, pixels, plate, widest):
    left, top, right, bottom = plate

    def colour(x, y):
        at = (y * width + x) * 3
        return pixels[at:at + 3]

    sides = {
        "left": (left, lambda step: [colour(left - step, y) for y in range(top, bottom)]),
        "right": (width - right, lambda step: [colour(right - 1 + step, y) for y in range(top, bottom)]),
        "top": (top, lambda step: [colour(x, top - step) for x in range(left, right)]),
        "bottom": (height - bottom, lambda step: [colour(x, bottom - 1 + step) for x in range(left, right)]),
    }
    for side, (room, line) in sides.items():
        if room == 0:
            continue
        beside = line(1)
        if len(set(beside)) > 1 or is_raised(beside[0]):
            continue  # text or another plate stands right beside it
        if sum(beside[0]) > sum(RAISED) + 3 * TOLERANCE:
            continue  # a line or a frame, lighter than the plate, touches it: no gap of the ground
        for step in range(2, widest + 2):
            if step > room:
                yield side, step - 1, "the edge of the window"
                break
            now = line(step)
            if len(set(now)) == 1 and now[0] != beside[0]:
                after = line(step + 3) if step + 3 <= room else beside
                if after[0] != now[0]:  # thin: a line and not the ground of another part
                    yield side, step - 1, "a line"
                break


def main(paths):
    bad = seen = 0
    for path in paths:
        name = os.path.basename(path)
        scale = 2 if "@2x" in name else 1
        width, height, pixels = read(path)
        mask = raised(width, height, pixels)
        here = find(width, height, mask, LEAST_SIDE * scale)
        seen += len(here)
        for plate in here:
            for side, gap, what in faults(width, height, pixels, plate, WIDEST_GAP * scale, name):
                bad += 1
                print(f"FAIL {name}: plate {tuple(value // scale for value in plate)} stops {gap / scale:g} "
                      f"before {what} at the {side}")
        if not here and name.split("@")[0].removesuffix(".png") not in NO_PLATE:
            # Every picture of the gate shows a chosen item: one with no plate means the check is blind.
            bad += 1
            print(f"FAIL {name}: no plate on the picture")
    print(f"plates: {seen} on {len(paths)} pictures, {bad} gaps")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
