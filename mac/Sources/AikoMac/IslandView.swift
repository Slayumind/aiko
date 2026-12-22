import AikoKit
import AppKit

/// The island itself: one ring per environment, with the letter of the environment before it and its
/// percentage after it, which slide out when the island unfolds (D-161, D-421). The twin of IslandPanel.xaml and IslandPanel.xaml.cs.
///
/// It draws what IslandLayout worked out and answers the mouse; it decides nothing. Its y grows
/// downwards, as the layout counts, so the numbers can be drawn as they are.
@MainActor
final class IslandView: NSView {
    private var cards: [CardState] = []
    private var edge = ScreenEdge.top
    private var docked = true

    /// Named in the tooltip when the daily update check found one.
    var newerVersion: String?

    /// 0 folded, 1 with the percentages fully out.
    var unfold = 0.0

    /// How many sessions wait, ended a turn, stopped and work (D-364): marks after the rings.
    var sessions = SessionCounts.none {
        didSet { needsDisplay = true }
    }

    /// What the face is doing right now, if anything.
    var iconFrame = IconFrame.rings
    var face: FacePicture?

    var onPress: ((NSPoint) -> Void)?
    var onDrag: ((NSPoint) -> Void)?
    var onRelease: (() -> Void)?
    var onEnter: (() -> Void)?
    var onLeave: (() -> Void)?

    override var isFlipped: Bool { true }

    /// Nothing here ever takes the focus.
    override var acceptsFirstResponder: Bool { false }

    /// The island answers a click even when another app is in front. Without this the first click
    /// would only bring Aiko forward, and Aiko has nothing to bring forward.
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    func show(_ cards: [CardState], edge: ScreenEdge, docked: Bool = true) {
        self.cards = cards
        self.edge = edge
        self.docked = docked

        // The numbers go in words too: a ring and a colour say nothing to a screen reader, and
        // nothing at all to somebody who cannot tell the green from the red.
        tipText = TrayText.tooltip(cards, newerVersion: newerVersion)
        setAccessibilityLabel(tipText)
        needsDisplay = true
    }

    var currentEdge: ScreenEdge { edge }

    /// The size the island asks for as it stands.
    var wanted: NSSize {
        let size = islandFrame().size
        return NSSize(width: size.width, height: size.height)
    }

    private func islandFrame() -> IslandFrame {
        IslandLayout.frame(
            labels: cards.map { words(for: $0).size },
            letters: cards.map { letter(of: $0).size },
            edge: edge,
            docked: docked,
            unfold: unfold,
            faceFit: iconFrame.face,
            sessions: marks().map { Self.number($0.count).size })
    }

    /// The signs that have a session, in the order of the core.
    private func marks() -> [SessionMark] { sessions.marks.filter { $0.count > 0 } }

    private static func number(_ count: Int) -> Words {
        Words("\(count)")
    }

    /// Whether a point of the window is on the mark of "waits", with 4 points to spare around it as
    /// on Windows: a click there opens the session that waits.
    func onWaitingMark(_ point: NSPoint) -> Bool {
        guard let wide = IslandLayout.waitingPlace(islandFrame(), marks()) else { return false }
        let local = convert(point, from: nil)
        return local.x >= wide.x && local.x <= wide.right && local.y >= wide.y && local.y <= wide.bottom
    }

    // ---- Drawing ----

    /// The one-time moves of Keyline on the island (Spice.cs on Windows): the body lands with a snap,
    /// and a percentage that reached a step of its limit breaks once.
    private let spice = Tween()
    private var snapFrame: Int?
    private var glitching: (environments: [String], frame: Int?)?

    /// The island landed on its edge.
    func snap() {
        let count = Int(Theme.snapFrames)
        spice.stop()
        glitching = nil
        spice.run(Motion.screen, nil) { [weak self] share in
            self?.snapFrame = SpiceFrames.frame(share, of: count)
            self?.needsDisplay = true
        }
    }

    /// The percentages of these environments break once.
    func glitch(_ environments: [String]) {
        guard !environments.isEmpty else { return }
        let count = Int(Theme.glitchFrames)
        spice.stop()
        snapFrame = nil
        spice.run(Motion.screen, nil) { [weak self] share in
            self?.glitching = (environments, SpiceFrames.frame(share, of: count))
            self?.needsDisplay = true
        }
    }

    /// Ends a move that still plays, before the island is taken in hand or put away.
    func endSpice() {
        spice.stop()
        snapFrame = nil
        glitching = nil
        needsDisplay = true
    }

    override func draw(_ dirtyRect: NSRect) {
        let frame = islandFrame()
        let body = NSRect(origin: .zero, size: bounds.size)

        // While it lands the whole island is shifted, on a plate of Ink.
        let shifted = SpiceFrames.isShifted(snapFrame, of: Int(Theme.snapFrames))
        if shifted {
            let move = NSAffineTransform()
            move.translateX(by: -Theme.shift, yBy: 0)
            move.concat()
        }

        (shifted ? Theme.nsInk : Theme.nsBackground).setFill()
        body.fill()

        // No shadow and no room around it, unlike the card: the island is pressed against the edge
        // of the screen, and has no line on that side.
        let line = frame.border
        Theme.nsHairline.setFill()
        NSRect(x: 0, y: 0, width: line.left, height: body.height).fill()
        NSRect(x: body.width - line.right, y: 0, width: line.right, height: body.height).fill()
        NSRect(x: 0, y: 0, width: body.width, height: line.top).fill()
        NSRect(x: 0, y: body.height - line.bottom, width: body.width, height: line.bottom).fill()

        drawRings(frame)
        drawMarks(frame)
        drawFace(frame)
    }

    /// The signs of the list of sessions, alone, each with its number (D-571, D-584).
    private func drawMarks(_ frame: IslandFrame) {
        let alpha = CGFloat(frame.marksOpacity)
        guard alpha > 0 else { return }
        for (spot, mark) in zip(frame.marks, marks()) {
            let field = NSRect(x: spot.sign.x, y: spot.sign.y, width: spot.sign.width, height: spot.sign.height)
            SignPaint.draw(mark.sign, in: field, alpha: alpha)
            Self.number(mark.count).draw(at: NSPoint(x: spot.number.x, y: spot.number.y), opacity: alpha)
        }
    }

    private func drawRings(_ frame: IslandFrame) {
        guard iconFrame.ringOpacity > 0 else { return }

        let alpha = CGFloat(iconFrame.ringOpacity)
        let ring = RingArt.islandRing(IslandLayout.ringSize)

        for (index, spot) in frame.spots.enumerated() {
            let row = index < cards.count ? cards[index].iconRow : nil
            let centre = NSPoint(x: spot.ring.centreX, y: spot.ring.centreY)

            upwards(around: centre.y) {
                RingPaint.draw(
                    centre: centre,
                    radius: ring.radius,
                    thickness: ring.thickness,
                    percent: row?.percent,
                    tone: row?.tone ?? .unknown,
                    alpha: alpha)
            }

            drawWords(spot, index, alpha)
        }
    }

    /// The letter before the ring and the percentage after it.
    private func drawWords(_ spot: IslandRingSpot, _ index: Int, _ alpha: CGFloat) {
        guard index < cards.count else { return }
        let opacity = CGFloat(IslandLayout.wordsOpacity(unfold)) * alpha
        guard opacity > 0 else { return }
        draw(letter(of: cards[index]), at: spot.letter, in: spot.letterClip, opacity)

        let text = words(for: cards[index])
        if let glitching, let frame = glitching.frame, glitching.environments.contains(cards[index].environment) {
            drawBroken(text, SpiceFrames.glitch[min(frame, SpiceFrames.glitch.count - 1)], spot, opacity)
        } else {
            draw(text, at: spot.words, in: spot.clip, opacity)
        }
    }

    /// One frame of a percentage that breaks: a band of the word, moved, with a copy of Pulse on one
    /// side and of Positive on the other (Spice.Glitch on Windows).
    private func drawBroken(_ words: Words, _ move: SpiceFrames.Broken, _ spot: IslandRingSpot, _ opacity: CGFloat) {
        let band = Box(
            spot.clip.x, spot.words.y + (spot.words.height * move.from),
            spot.clip.width, spot.words.height * (move.to - move.from))
        let small = Double(Theme.shiftSmall)

        func copy(_ words: Words, _ offset: Double) {
            let x = spot.words.x + (offset * small).rounded()
            draw(words, at: Box(x, spot.words.y, spot.words.width, spot.words.height), in: band, opacity)
        }

        copy(words, move.word)
        copy(Words(words.text, Theme.nsPulse), move.word + move.copies)
        if move.both {
            copy(Words(words.text, Theme.nsPositive), move.word - move.copies)
        }
    }

    /// The words keep their own size and are cut off, so they slide into view instead of being
    /// squeezed (UnfoldPanel.cs).
    private func draw(_ words: Words, at place: Box, in clip: Box, _ opacity: CGFloat) {
        guard clip.width > 0, clip.height > 0 else { return }
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        NSBezierPath(rect: NSRect(x: clip.x, y: clip.y, width: clip.width, height: clip.height)).setClip()
        words.draw(at: NSPoint(x: place.x, y: place.y), opacity: opacity)
    }

    private func drawFace(_ frame: IslandFrame) {
        guard let face, iconFrame.showsFace else { return }

        let box = NSRect(x: frame.face.x, y: frame.face.y, width: frame.face.width, height: frame.face.height)
        FacePaint.draw(face, in: box, alpha: CGFloat(iconFrame.face))
    }

    /// Draws something that counts y upwards into this view, which counts it downwards.
    private func upwards(around y: CGFloat, _ draw: () -> Void) {
        NSGraphicsContext.saveGraphicsState()
        let flip = NSAffineTransform()
        flip.translateX(by: 0, yBy: y * 2)
        flip.scaleX(by: 1, yBy: -1)
        flip.concat()
        draw()
        NSGraphicsContext.restoreGraphicsState()
    }

    /// No numbers yet: the place stays empty, and the tip says it in words.
    private func words(for card: CardState) -> Words {
        Words(card.iconRow.map { "\($0.percent)%" } ?? "")
    }

    private func letter(of card: CardState) -> Words {
        Words(EnvironmentInitial.of(card.environment), Theme.nsMuted)
    }

    /// Some words of the island, measured and drawn with the same font.
    struct Words {
        let text: String
        private let tone: NSColor
        private let attributes: [NSAttributedString.Key: Any]

        init(_ text: String, _ tone: NSColor = Theme.nsInk) {
            self.text = text
            self.tone = tone
            attributes = [
                .font: Theme.monoFont(Theme.textTiny),
                .foregroundColor: tone,
            ]
        }

        var size: Extent {
            let measured = (text as NSString).size(withAttributes: attributes)
            return Extent(ceil(measured.width), ceil(measured.height))
        }

        func draw(at point: NSPoint, opacity: CGFloat) {
            var faded = attributes
            faded[.foregroundColor] = tone.withAlphaComponent(opacity)
            (text as NSString).draw(at: point, withAttributes: faded)
        }
    }

    // ---- The mouse ----

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        for area in trackingAreas {
            removeTrackingArea(area)
        }

        addTrackingArea(NSTrackingArea(
            rect: .zero,
            options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect],
            owner: self,
            userInfo: nil))
    }

    /// The words of the numbers, shown in the tip of Aiko, as on the island of Windows.
    private var tipText = ""

    override func mouseEntered(with event: NSEvent) {
        Tips.hover(tipText, owner: ObjectIdentifier(self))
        onEnter?()
    }

    override func mouseExited(with event: NSEvent) {
        Tips.leave(owner: ObjectIdentifier(self))
        onLeave?()
    }

    override func mouseDown(with event: NSEvent) {
        Tips.leave(owner: ObjectIdentifier(self))
        onPress?(NSEvent.mouseLocation)
    }

    override func mouseDragged(with event: NSEvent) {
        onDrag?(NSEvent.mouseLocation)
    }

    override func mouseUp(with event: NSEvent) {
        onRelease?()
    }
}