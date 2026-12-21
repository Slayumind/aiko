import AikoKit
import AppKit

/// The icon in the menu bar: a ring for the chosen environment and a dot for the other one. Both
/// take their colour from the same thresholds as the card. After a session event the rings give
/// way to a face for two seconds (D-211).
///
/// The twin of RingIcon.cs on Windows. The numbers are in RingArt and the arc in RingPaint, so the
/// two systems cannot drift apart; what is left here is putting the picture together.
enum StatusIcon {
    /// ring: the environment the icon shows. dot: the other one, or nil with a single environment.
    /// Both nil means Claude Code has not reported yet, and the ring is dashed.
    /// frame: where the icon is between the rings and a face. Without one, only the rings.
    /// plate: the dark plate of the app icon under it all, for the Dock (D-617). White is seen on it
    /// on any Dock; the menu bar icon has no plate.
    static func image(
        size: CGFloat,
        ring: CardRow?,
        dot: CardRow?,
        frame: IconFrame = .rings,
        face: FacePicture? = nil,
        badge: SessionBadge = .none,
        plate: Bool = false
    ) -> NSImage {
        let image = NSImage(size: NSSize(width: size, height: size), flipped: false) { _ in
            // In the menu bar the corner is too tight for a chip: while somebody waits the number
            // takes the whole icon and the rings wait (Keyline, the count chip). The Dock keeps its
            // picture and gets the chip in its corner.
            if !plate, badge.fillsIcon {
                BadgePaint.fill(size, badge)
                return true
            }

            // Drawing happens on a 16 unit grid and is scaled to the real size, so the icon keeps
            // the same proportions whatever the menu bar asks for. With a plate the grid is the plate.
            let side = plate ? size * RingArt.plateShare : size
            let scale = side / RingArt.grid
            let centre = NSPoint(x: size / 2, y: size / 2)

            // The rings and the face keep one unit away from the sign of the sessions, so it never
            // melts into the arc under it (BadgeDrawing.CutUnder on Windows).
            NSGraphicsContext.saveGraphicsState()
            BadgePaint.cutUnder(size, badge)?.addClip()
            if plate {
                drawPlate(centre, side)
            }

            if frame.ringOpacity > 0 {
                drawRings(centre, scale, ring, dot, frame, plate: plate)
            }

            if let face, frame.showsFace {
                // On the plate the face takes the whole place of the rings, inside its edge.
                drawFace(face, plate ? side * (1 - (2 * RingArt.plateFaceInset)) : side, centre, frame)
            }
            NSGraphicsContext.restoreGraphicsState()

            BadgePaint.draw(size, badge)
            return true
        }

        // The colours say what the state is, so the menu bar must not repaint the icon in its own
        // black or white.
        image.isTemplate = false
        return image
    }

    private static func drawPlate(_ centre: NSPoint, _ side: CGFloat) {
        let corner = side * RingArt.plateCorner
        Theme.nsColour(RingArt.plate).setFill()
        NSBezierPath(roundedRect: square(centre, side), xRadius: corner, yRadius: corner).fill()
    }

    private static func drawRings(
        _ centre: NSPoint, _ scale: CGFloat, _ ring: CardRow?, _ dot: CardRow?, _ frame: IconFrame, plate: Bool
    ) {
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }

        scaled(around: centre, by: frame.ringScale)

        let radius = (plate ? RingArt.plateRingRadius : RingArt.ringRadius) * scale
        let thickness = (plate ? RingArt.plateRingThickness : RingArt.ringThickness) * scale
        let alpha = CGFloat(frame.ringOpacity)

        // The arc grows back from zero when the rings return.
        let percent = ring.map { Int((Double($0.percent) * frame.ringSweep).rounded()) }
        RingPaint.draw(
            centre: centre,
            radius: radius,
            thickness: thickness,
            percent: percent,
            tone: ring?.tone ?? .unknown,
            alpha: alpha,
            onDark: plate,
            full: ring?.percent)

        if ring != nil, let dot {
            Theme.nsColour(RingArt.limitColour(for: dot.tone, percent: dot.percent, onDark: plate)).withAlphaComponent(alpha).setFill()
            let dotRadius = (plate ? RingArt.plateDotRadius : RingArt.dotRadius) * scale
            NSBezierPath(ovalIn: square(centre, dotRadius * 2)).fill()
        }
    }

    private static func drawFace(
        _ face: FacePicture, _ side: CGFloat, _ centre: NSPoint, _ frame: IconFrame
    ) {
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }

        scaled(around: centre, by: frame.faceScale)
        FacePaint.drawUpwards(
            face,
            in: square(centre, side),
            alpha: CGFloat(frame.faceOpacity))
    }

    private static func square(_ centre: NSPoint, _ side: CGFloat) -> NSRect {
        NSRect(x: centre.x - (side / 2), y: centre.y - (side / 2), width: side, height: side)
    }

    private static func scaled(around centre: NSPoint, by scale: Double) {
        let transform = NSAffineTransform()
        transform.translateX(by: centre.x, yBy: centre.y)
        transform.scaleX(by: scale, yBy: scale)
        transform.translateX(by: -centre.x, yBy: -centre.y)
        transform.concat()
    }
}
