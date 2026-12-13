import Foundation

/// The moment the divisions of a bar light up one by one, and how it sounds when a release ships
/// (D-591, D-630). Few divisions go at the usual step; many go faster, so the bar is full in three
/// seconds at most. The note climbs with the fill, whatever the count, and the reward comes one step
/// after the last division. Rows: spec/cases/fill-moment. The twin of FillMoment.cs.
public struct FillMoment: Sendable, Equatable {
    public static let longestMs = 3000.0

    /// Two notes closer than this are heard as a buzz.
    public static let closestNotesMs = 90.0

    public static let highestNote = 8

    public static let rewardFile = "reward.wav"

    public let count: Int
    public let usualStepMs: Double

    public init(count: Int, usualStepMs: Double) {
        self.count = count
        self.usualStepMs = usualStepMs
    }

    /// The moment without motion: the bar is full at once, and only the reward sounds.
    public static func still(_ usualStepMs: Double) -> FillMoment { FillMoment(count: 0, usualStepMs: usualStepMs) }

    /// The file of a note, 1 to 8, in the resources of the app.
    public static func noteFile(_ note: Int) -> String { "step\(note).wav" }

    public var stepMs: Double { count > 0 ? min(usualStepMs, Self.longestMs / Double(count)) : usualStepMs }

    /// The reward alone when there is nothing to fill.
    public var rewardAtMs: Double { count > 0 ? Double(count + 1) * stepMs : 0 }

    /// The divisions that sound, from 1, each with its note.
    public var notes: [(division: Int, note: Int)] {
        guard count > 0 else { return [] }
        var notes: [(division: Int, note: Int)] = []
        var last = 0
        for division in 1...count {
            if last > 0, Double(division - last) * stepMs < Self.closestNotesMs { continue }
            last = division
            notes.append((division, count == 1 ? Self.highestNote : 1 + (division - 1) * (Self.highestNote - 1) / (count - 1)))
        }
        return notes
    }

    /// How many divisions are lit so many ms after the start: the first one after one step.
    public func litAt(_ elapsedMs: Double) -> Int { min(max(Int((elapsedMs / stepMs).rounded(.down)), 0), count) }

    /// The whole moment as one sound, so the notes keep their time and none cuts another off. read
    /// gives a file of the app. Nil when a file is missing or is not a sound the mix knows.
    public func sound(_ read: (String) -> Data?) -> Data? {
        var files: [Int: Data] = [:]
        var parts: [(atMs: Double, wave: Data)] = []
        for (division, note) in notes {
            guard let wave = files[note] ?? read(Self.noteFile(note)) else { return nil }
            files[note] = wave
            parts.append((Double(division) * stepMs, wave))
        }
        guard let reward = read(Self.rewardFile) else { return nil }
        return WaveMix.of(parts + [(rewardAtMs, reward)])
    }
}
