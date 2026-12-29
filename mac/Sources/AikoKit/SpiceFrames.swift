import Foundation

/// The moves of Keyline that play once, as still frames with no tween between them: the numbers of
/// Spice.cs on Windows. Each lasts MotionScreen; the frame after the last one is the thing at rest.
public enum SpiceFrames {
    /// The open share of a mass from its left edge in each frame of cut (fx.css: 0, 42, 84 %).
    public static let cut = [0, 0.42, 0.84]

    /// The part of a head that is set at this share of the time: a letter more in every frame, and the
    /// whole head at the end.
    public static func typed(_ text: String, _ share: Double) -> String {
        share >= 1 ? text : String(text.prefix(max(1, Int((Double(text.count) * max(share, 0)).rounded(.up)))))
    }

    /// The frame at this share of the time, or nil when the move is over.
    public static func frame(_ share: Double, of count: Int) -> Int? {
        share < 1 && count > 0 ? min(count - 1, Int(share * Double(count))) : nil
    }

    /// A thing that lands is shifted in every frame but the last one.
    public static func isShifted(_ frame: Int?, of count: Int) -> Bool {
        frame.map { $0 < count - 1 } ?? false
    }
}
