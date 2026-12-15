import Foundation

/// Puts short sounds into one, each at its time. It knows the one format the sounds of Aiko have: WAV,
/// 16 bit, stereo, 44.1 kHz (tools/make-retro-sounds.py writes them). The twin of WaveMix.cs.
public enum WaveMix {
    private static let rate = 44100
    private static let frameBytes = 4
    private static let headerBytes = 44

    /// Nil for no sounds, and when one of them has another format.
    public static func of(_ parts: [(atMs: Double, wave: Data)]) -> Data? {
        var sounds: [(start: Int, samples: [Int16])] = []
        for part in parts {
            guard let samples = samples([UInt8](part.wave)) else { return nil }
            sounds.append((Int((part.atMs * Double(rate) / 1000).rounded(.toNearestOrEven)) * 2, samples))
        }
        guard let length = sounds.map({ $0.start + $0.samples.count }).max() else { return nil }
        var sum = [Int32](repeating: 0, count: length)
        for sound in sounds {
            for (index, sample) in sound.samples.enumerated() { sum[sound.start + index] += Int32(sample) }
        }
        return write(sum)
    }

    private static func samples(_ bytes: [UInt8]) -> [Int16]? {
        func int16(_ at: Int) -> Int { Int(bytes[at]) | Int(bytes[at + 1]) << 8 }
        func int32(_ at: Int) -> Int { int16(at) | int16(at + 2) << 16 }
        guard bytes.count >= headerBytes, bytes.starts(with: Array("RIFF".utf8)), Array(bytes[8..<16]) == Array("WAVEfmt ".utf8),
              int16(22) == 2, int32(24) == rate, int16(34) == 16, Array(bytes[36..<40]) == Array("data".utf8) else { return nil }
        let length = min(int32(40), bytes.count - headerBytes) / frameBytes * frameBytes
        return stride(from: headerBytes, to: headerBytes + length, by: 2).map { Int16(truncatingIfNeeded: int16($0)) }
    }

    private static func write(_ samples: [Int32]) -> Data {
        var wave = Data()
        func put(_ value: Int, _ bytes: Int) {
            for index in 0..<bytes { wave.append(UInt8(truncatingIfNeeded: value >> (8 * index))) }
        }
        wave.append(contentsOf: "RIFF".utf8)
        put(headerBytes + samples.count * 2 - 8, 4)
        wave.append(contentsOf: "WAVEfmt ".utf8)
        put(16, 4)
        put(1, 2)
        put(2, 2)
        put(rate, 4)
        put(rate * frameBytes, 4)
        put(frameBytes, 2)
        put(16, 2)
        wave.append(contentsOf: "data".utf8)
        put(samples.count * 2, 4)
        for sample in samples { put(Int(min(max(sample, Int32(Int16.min)), Int32(Int16.max))), 2) }
        return wave
    }
}
