import AppKit

/// The scroll bar of the terminal in the look of the window: a square thumb of 6 points at the very
/// edge, with no track, and nothing at all while there is nothing to scroll. The twin of ThinScrollBar
/// in Controls.xaml.
///
/// SwiftTerm makes a bar of the system, which outside a scroll view stood as a grey column from top to
/// bottom even in an empty terminal. That one stays in its place and takes the mouse, only clear; this
/// view lies over it and draws the thumb where it has it.
final class ThinScroller: NSView {
    static let thickness: CGFloat = 6

    private let bar: NSScroller

    /// Over the bar of this terminal, or nil when it has none.
    init?(over terminal: NSView) {
        guard let bar = terminal.subviews.compactMap({ $0 as? NSScroller }).first else { return nil }
        self.bar = bar
        super.init(frame: .zero)
        bar.alphaValue = 0
        translatesAutoresizingMaskIntoConstraints = false
        terminal.addSubview(self, positioned: .above, relativeTo: bar)
        NSLayoutConstraint.activate([
            leadingAnchor.constraint(equalTo: bar.leadingAnchor), trailingAnchor.constraint(equalTo: bar.trailingAnchor),
            topAnchor.constraint(equalTo: bar.topAnchor), bottomAnchor.constraint(equalTo: bar.bottomAnchor),
        ])
    }

    @available(*, unavailable)
    required init?(coder: NSCoder) {
        fatalError("not made from a file")
    }

    /// Where the thumb stands now, or nil while everything is on the screen.
    var thumb: NSRect? {
        guard bar.isEnabled, bar.knobProportion < 1 else { return nil }
        let knob = convert(bar.rect(for: .knob), from: bar)
        return NSRect(x: bounds.maxX - Self.thickness, y: knob.minY, width: Self.thickness, height: knob.height)
    }

    /// The terminal scrolled, grew or got new lines. SwiftTerm moves its bar a moment after the lines
    /// came, so the look at it waits for the next turn.
    func follow() {
        DispatchQueue.main.async { [weak self] in
            guard let self, self.thumb != self.drawn else { return }
            self.needsDisplay = true
        }
    }

    private var drawn: NSRect?

    override func draw(_ dirtyRect: NSRect) {
        drawn = thumb
        guard let drawn else { return }
        Theme.nsHairline.setFill()
        drawn.fill()
    }

    /// The mouse goes to the bar under it.
    override func hitTest(_ point: NSPoint) -> NSView? { nil }
}
