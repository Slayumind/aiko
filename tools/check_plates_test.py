"""Tests of check-plates.py on pictures made here: python tools/check_plates_test.py

A plate is drawn in the Raised colour of tools/tokens.json, so the check and its test read the same
value: a new theme cannot blind the check again.
"""
import importlib.util
import os
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC = importlib.util.spec_from_file_location("check_plates", os.path.join(HERE, "check-plates.py"))
plates = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(plates)

BACKGROUND = plates.token("Background")
RAISED = plates.token("Raised")
INK = plates.token("Ink")


def picture(folder, name, width, height, rects):
    """A .ppm of the ground with filled rectangles (left, top, right, bottom, colour)."""
    pixels = bytearray(bytes(BACKGROUND) * (width * height))
    for left, top, right, bottom, colour in rects:
        for y in range(top, bottom):
            for x in range(left, right):
                at = (y * width + x) * 3
                pixels[at:at + 3] = bytes(colour)
    path = os.path.join(folder, name)
    with open(path, "wb") as file:
        file.write(b"P6 %d %d 255 " % (width, height) + bytes(pixels))
    return path


class CheckPlatesTest(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.mkdtemp()

    def test_a_plate_to_the_edge_passes(self):
        # A row of a list chosen from the left edge of the window to the line of the column.
        path = picture(self.folder, "row.ppm", 300, 120, [(0, 40, 200, 66, RAISED), (200, 0, 201, 120, INK)])
        self.assertEqual(0, plates.main([path]))

    def test_a_plate_that_touches_a_wide_frame_passes(self):
        # A chosen row of a palette inside its frame of two pixels, on a ground that is not quite even.
        rects = [(30, 0, 32, 120, INK), (32, 40, 260, 66, RAISED), (260, 0, 262, 120, INK), (0, 0, 30, 60, (10, 6, 13))]
        path = picture(self.folder, "frame.ppm", 300, 120, rects)
        self.assertEqual(0, plates.main([path]))

    def test_a_gap_of_ground_before_a_light_line_fails(self):
        # The line is lighter than the plate, as every line of the window is: the rule that a lighter
        # neighbour touches the plate must not hide a gap of the ground before it.
        path = picture(self.folder, "gap.ppm", 300, 120, [(0, 40, 194, 66, RAISED), (200, 0, 201, 120, INK)])
        self.assertEqual(1, plates.main([path]))

    def test_a_picture_with_no_plate_fails_beside_one_that_has_it(self):
        good = picture(self.folder, "row.ppm", 300, 120, [(0, 40, 200, 66, RAISED), (200, 0, 201, 120, INK)])
        empty = picture(self.folder, "empty.ppm", 300, 120, [])
        self.assertEqual(1, plates.main([good, empty]))

    def test_the_raised_colour_comes_from_the_tokens(self):
        self.assertEqual((0x1D, 0x1D, 0x1D), RAISED)


if __name__ == "__main__":
    unittest.main()
