import Foundation
import Testing

@testable import AikoKit

/// The moment a release ships: when each division lights up and sounds, and the one sound mixed from
/// the notes and the reward (D-630). The twin of FillMomentTests in Aiko.Core.Tests.
struct FillMomentTests {
    @Test
    func everyMomentCaseStepsAndSoundsTheSameWay() {
        let cases = SpecCases.json("fill-moment")
        let usual = cases["usual"]?.doubleValue ?? 0
        let rows = cases["moments"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let count = Int(row["count"]?.int64Value ?? -1)
            let moment = FillMoment(count: count, usualStepMs: usual)
            #expect(abs(moment.stepMs - (row["step"]?.doubleValue ?? -1)) < 0.001, "\(count)")
            #expect(moment.notes.map { "\($0.division):\($0.note)" } == (row["notes"]?.arrayValue ?? []).compactMap(\.stringValue), "\(count)")
            #expect(abs(moment.rewardAtMs - (row["reward"]?.doubleValue ?? -1)) < 0.001, "\(count)")
            for at in row["lit"]?.arrayValue ?? [] {
                let pair = at.arrayValue ?? []
                #expect(moment.litAt(pair[0].doubleValue ?? 0) == Int(pair[1].int64Value ?? -1), "\(count)")
            }
        }
    }

    @Test
    func soundsAreAddedAtTheirTimeAndNeverWrapAround() throws {
        let loud = Self.wave([20000, 20000])
        let mixed = try #require(WaveMix.of([(0, loud), (1000.0 / 44100, loud)]))

        // Two frames each, the second one frame later: 20000, 40000 held at the top, 20000.
        #expect(Self.left(mixed) == [20000, Int16.max, 20000])
        #expect(WaveMix.of([]) == nil)
        #expect(WaveMix.of([(0, Data([1, 2, 3]))]) == nil)
    }

    @Test
    func theWholeMomentIsMixedFromTheFilesOfTheApp() throws {
        let sounds = SkillPluginTests.repository().appendingPathComponent("src/Aiko.App/Assets/Sounds")
        let read = { (file: String) in try? Data(contentsOf: sounds.appendingPathComponent(file)) }
        let moment = FillMoment(count: 20, usualStepMs: 160)

        let mixed = try #require(moment.sound(read))
        let reward = try #require(read(FillMoment.rewardFile))
        #expect(Self.left(mixed).count == Int((moment.rewardAtMs * 44.1).rounded()) + Self.left(reward).count)
        #expect((1...FillMoment.highestNote).allSatisfy { read(FillMoment.noteFile($0)) != nil })
        #expect(moment.sound { _ in nil } == nil)
    }

    private static func wave(_ left: [Int16]) -> Data {
        var data = Data()
        func put(_ value: Int, _ bytes: Int) { for index in 0..<bytes { data.append(UInt8(truncatingIfNeeded: value >> (8 * index))) } }
        data.append(contentsOf: "RIFF".utf8); put(36 + left.count * 4, 4)
        data.append(contentsOf: "WAVEfmt ".utf8); put(16, 4); put(1, 2); put(2, 2); put(44100, 4); put(176400, 4); put(4, 2); put(16, 2)
        data.append(contentsOf: "data".utf8); put(left.count * 4, 4)
        for value in left { put(Int(value), 2); put(Int(value), 2) }
        return data
    }

    private static func left(_ wave: Data) -> [Int16] {
        let bytes = [UInt8](wave)
        return stride(from: 44, to: bytes.count, by: 4).map { Int16(bitPattern: UInt16(bytes[$0]) | UInt16(bytes[$0 + 1]) << 8) }
    }
}
