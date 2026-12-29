/// How wide the title in the top line of a frame may be when a second label stands at the right end.
/// Both are whole while they fit. Then the second label is whole as long as the title keeps half of
/// the room; past that each is cut in its half. The twin of TitledFrame.MeasureLabels on Windows.
public func frameTitleWidth(title: Double, aside: Double, room: Double) -> Double {
    title + aside <= room ? title : max(room - aside, min(title, room / 2))
}
