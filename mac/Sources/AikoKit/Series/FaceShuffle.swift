import Foundation

/// The chibi of Aiko in the first run and on the Personality page changes its face when the person
/// does something about her (D-656): another mood, picked at random from twelve, never the same one
/// twice in a row. The rolls come in, so a test picks without chance. Rows: spec/cases/face-shuffle.
/// The twin of FaceShuffle.cs.
public enum FaceShuffle {
    /// The moods it picks from, in this order. They have no sign: a drop or a question mark is news
    /// about the work, and a settings page has none (D-669).
    public static let moods: [AikoMood] = [
        .neutral, .happy, .joy, .proud, .encouraging, .relaxed,
        .surprised, .admiration, .curious, .playful, .thinking, .confident,
    ]

    /// How long the old face fades out before the new one comes, in seconds.
    public static let fade: TimeInterval = 0.18

    /// The next face for a roll from 0 up to 1: one of the others, so the face always changes.
    public static func next(_ now: AikoMood, roll: Double) -> AikoMood {
        let others = moods.filter { $0 != now }
        let at = Int((min(max(roll, 0), 1) * Double(others.count)).rounded(.down))
        return others[min(at, others.count - 1)]
    }
}
