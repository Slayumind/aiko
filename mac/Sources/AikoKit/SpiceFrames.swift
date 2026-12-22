import Foundation

/// The moves of Keyline that play once, as still frames with no tween between them: the numbers of
/// Spice.cs on Windows. Each lasts MotionScreen; the frame after the last one is the thing at rest.
public enum SpiceFrames {
    /// One frame of a word that breaks: how far the word moves, where its crimson copy stands, and
    /// whether a mint copy stands on the other side. In shares of ShiftSmall.
    public struct Broken: Sendable, Equatable {
        public let word: Double
        public let copies: Double
        public let both: Bool

        /// The part of the height that is drawn, from the top.
        public let from: Double
        public let to: Double
    }

    private static let split = 0.45

    public static let glitch = [
        Broken(word: -1, copies: 1, both: true, from: 0, to: split),
        Broken(word: 2.0 / 3, copies: -2.0 / 3, both: true, from: split, to: 1),
        Broken(word: 0, copies: 1.0 / 3, both: false, from: 0, to: 1),
    ]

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
