import Testing

@testable import AikoKit

@Suite struct FrameLabelsTests {
    @Test(arguments: [
        // Both fit: the title is whole.
        (200, 300, 600, 200),
        // The second label is short: the title is cut only by what is missing.
        (500, 200, 600, 400),
        // Both are long: each has a half.
        (500, 500, 600, 300),
        // A short title stays whole beside a long label.
        (100, 700, 600, 100),
        // Alone the title has the whole room.
        (700, 0, 600, 600),
    ] as [(Double, Double, Double, Double)])
    func theTitleKeepsAtLeastHalfOfTheRoom(title: Double, aside: Double, room: Double, width: Double) {
        #expect(frameTitleWidth(title: title, aside: aside, room: room) == width)
    }
}
