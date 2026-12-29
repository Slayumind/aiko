import Testing

@testable import AikoKit

@Suite struct ScrollMoreTests {
    /// A line stands on an edge only while something is hidden past it; a pixel of slack is not more.
    @Test(arguments: [
        (0, 300, 300, false, false),
        (0, 300, 600, false, true),
        (150, 300, 600, true, true),
        (300, 300, 600, true, false),
        (0.5, 300, 300.5, false, false),
    ] as [(Double, Double, Double, Bool, Bool)])
    func anEdgeShowsWhileSomethingIsHiddenPastIt(offset: Double, viewport: Double, extent: Double, start: Bool, end: Bool) {
        let more = scrollMore(offset: offset, viewport: viewport, extent: extent)
        #expect(more.start == start)
        #expect(more.end == end)
    }
}
