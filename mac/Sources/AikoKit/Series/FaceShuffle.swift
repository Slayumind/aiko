import Foundation

/// The chibi of Aiko in the first run and on the Personality page changes its face when the person
/// does something about her (D-656): another face, picked at random from six, never the same one twice
/// in a row. The rolls come in, so a test picks without chance. Rows: spec/cases/face-shuffle. The
/// twin of FaceShuffle.cs.
public enum FaceShuffle {
    /// The faces it picks from, in this order: error is not a mood for a settings page.
    public static let faces: [AikoFace] = [.fresh, .tired, .asleep, .working, .waiting, .done]

    /// How long the old face fades out before the new one comes, in seconds.
    public static let fade: TimeInterval = 0.18

    /// The next face for a roll from 0 up to 1: one of the other five, so the face always changes.
    public static func next(_ now: AikoFace, roll: Double) -> AikoFace {
        let others = faces.filter { $0 != now }
        let at = Int((min(max(roll, 0), 1) * Double(others.count)).rounded(.down))
        return others[min(at, others.count - 1)]
    }
}
