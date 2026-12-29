import AikoKit
import AppKit

/// Turns the shapes of FaceArt into AppKit drawing (D-211, D-669). Vector all the way, so one face
/// serves an 18 point island, the icons and a picture in a window.
///
/// The twin of Faces/FaceDrawing.cs on Windows. WPF reads the path data itself; here the core reads
/// it (SvgPath) and this only draws.
enum FacePaint {
    /// A face on its way to another one, fitted into a box, in a context whose y grows downwards, as the art
    /// itself does. The head stays whole; the features and the signs of the old face go as the new ones
    /// come. picture: what to draw for a face, so an icon can have its own square and its own detail.
    static func draw(_ blend: FaceBlend, in box: NSRect, _ picture: (AikoFace) -> FacePicture) {
        let next = picture(blend.to)
        fit(next.frame, in: box) {
            paint(next.head)
            if !blend.isWhole {
                features(of: picture(blend.from), 1 - blend.share)
            }
            features(of: next, blend.share)
        }
    }

    /// A face that does not move, or one part of it.
    static func draw(_ picture: FacePicture, in box: NSRect, head: Bool = true, features: Bool = true) {
        fit(picture.frame, in: box) {
            if head { paint(picture.head) }
            if features { self.features(of: picture, 1) }
        }
    }

    /// Turns the page over around the middle of the box, for a context whose y grows upwards, such as the
    /// picture the menu bar is handed.
    static func upwards(in box: NSRect, _ draw: () -> Void) {
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        let flip = NSAffineTransform()
        flip.translateX(by: 0, yBy: box.midY * 2)
        flip.scaleX(by: 1, yBy: -1)
        flip.concat()
        draw()
    }

    /// The square of the drawing put into the box, and nothing outside it.
    private static func fit(_ frame: FaceFrame, in box: NSRect, _ shapes: () -> Void) {
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        NSBezierPath(rect: box).addClip()

        let fit = NSAffineTransform()
        fit.translateX(by: box.minX, yBy: box.minY)
        fit.scaleX(by: box.width / frame.size, yBy: box.height / frame.size)
        fit.translateX(by: -frame.left, yBy: -frame.top)
        fit.concat()
        shapes()
    }

    /// The features as one picture that is this much there. Shape by shape, the black line under a sign
    /// would shine through it on the way.
    private static func features(of picture: FacePicture, _ share: Double) {
        guard share > 0, let context = NSGraphicsContext.current?.cgContext else { return }
        guard share < 1 else {
            picture.features.forEach(paint)
            return
        }
        context.saveGState()
        context.setAlpha(share)
        context.beginTransparencyLayer(auxiliaryInfo: nil)
        picture.features.forEach(paint)
        context.endTransparencyLayer()
        context.restoreGState()
    }

    private static func paint(_ shape: FaceShape) {
        let path = NSBezierPath()
        path.windingRule = .nonZero
        add(SvgPath.steps(shape.data), to: path)

        if let fill = shape.fill, let colour = colour(fill) {
            colour.setFill()
            path.fill()
        }

        if let stroke = shape.stroke, let colour = colour(stroke) {
            path.lineWidth = shape.width
            path.lineCapStyle = .round
            path.lineJoinStyle = .round
            colour.setStroke()
            path.stroke()
        }
    }

    private static func add(_ steps: [PathStep], to path: NSBezierPath) {
        for step in steps {
            switch step {
            case .move(let to):
                path.move(to: NSPoint(x: to.x, y: to.y))
            case .line(let to):
                // A line before any move would throw; the art never does it, but a file might.
                if path.isEmpty {
                    path.move(to: NSPoint(x: to.x, y: to.y))
                } else {
                    path.line(to: NSPoint(x: to.x, y: to.y))
                }
            case .curve(let one, let two, let to):
                if path.isEmpty {
                    path.move(to: NSPoint(x: one.x, y: one.y))
                }
                path.curve(
                    to: NSPoint(x: to.x, y: to.y),
                    controlPoint1: NSPoint(x: one.x, y: one.y),
                    controlPoint2: NSPoint(x: two.x, y: two.y))
            case .close:
                if !path.isEmpty {
                    path.close()
                }
            }
        }
    }

    /// The colours of the faces are written as #rrggbb, the way the design system wrote them.
    private static func colour(_ hex: String) -> NSColor? {
        var text = hex
        if text.hasPrefix("#") {
            text.removeFirst()
        }

        guard text.count == 6, let value = Int(text, radix: 16) else {
            return nil
        }

        return NSColor(
            srgbRed: CGFloat((value >> 16) & 0xFF) / 255,
            green: CGFloat((value >> 8) & 0xFF) / 255,
            blue: CGFloat(value & 0xFF) / 255,
            alpha: 1)
    }
}
