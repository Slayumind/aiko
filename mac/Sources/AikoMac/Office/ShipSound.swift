import AikoKit
import AppKit

/// The sound of a release or a goal that ships (D-630): a note for the divisions of its bar, climbing
/// with the fill, and the reward. It is mixed into one sound before it plays, so the notes keep their
/// time. The switch of the sounds in the settings turns it off. The twin of ShipSound.cs.
@MainActor
enum ShipSound {
    /// A check ships releases of its own and plays nothing.
    static var silent = false

    /// Kept while it plays: a sound nobody holds stops.
    private static var playing: NSSound?

    static func play(_ moment: FillMoment) {
        guard !silent, Store.settings().notifySound, let folder = Bundle.main.resourcePath else { return }
        let wave = moment.sound { try? Data(contentsOf: URL(fileURLWithPath: (folder as NSString).appendingPathComponent($0))) }
        playing = wave.flatMap { NSSound(data: $0) }
        playing?.play()
    }
}
