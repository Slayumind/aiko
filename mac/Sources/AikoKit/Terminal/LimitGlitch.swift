import Foundation

/// The kind of a glitch in a text (D-614), the twin of LimitGlitch.cs.
public enum GlitchKind: CaseIterable, Sendable {
    case swap, slice, flicker
}

/// One glitch: which text, from which letter, how many, what kind, and for how long.
public struct Glitch: Equatable, Sendable {
    public let text: Int
    public let from: Int
    public let length: Int
    public let kind: GlitchKind
    public let milliseconds: Int
    public let noise: String
}

/// The glitches of the names of the environment shown as its limit runs out (D-614): rare from
/// 75 %, often from 90 %, and at 100 % also two letters that stay broken. The twin of
/// LimitGlitch.cs; cases in spec/cases/limit-glitch.
public enum LimitGlitch {
    /// One tick of the clock of the glitches, in milliseconds.
    public static let tick = 200

    /// The letters a swap puts in place of the text.
    public static let noiseLetters = Array("░▒▓█▚▞ｱｲｳｴｵｶｷｸｹｺ#%&@")

    /// How often a text of the environment breaks, in milliseconds on average; nil: never.
    public static func every(_ step: LimitStep) -> Int? {
        switch step {
        case .near: return 20_000
        case .close: return 4_000
        case .reached: return 2_000
        case .plain: return nil
        }
    }

    /// How many letters stay broken all the time.
    public static func kept(_ step: LimitStep) -> Int { step == .reached ? 2 : 0 }

    /// What breaks on this tick among these texts, or nil. A glitch never starts on a space.
    public static func next<R: RandomNumberGenerator>(_ step: LimitStep, _ texts: [String], _ random: inout R) -> Glitch? {
        guard let every = every(step), !texts.isEmpty,
              Double.random(in: 0..<1, using: &random) < Double(tick) / Double(every) else { return nil }
        let text = Int.random(in: 0..<texts.count, using: &random)
        let letters = Array(texts[text])
        guard let from = letter(letters, &random) else { return nil }
        let kind = GlitchKind.allCases.randomElement(using: &random)!
        let length = min(kind == .swap ? 3 : 2, letters.count - from)
        let milliseconds = kind == .slice ? 90 : kind == .flicker ? 150 : 120
        return Glitch(text: text, from: from, length: length, kind: kind, milliseconds: milliseconds, noise: noise(length, &random))
    }

    /// The letters that stay broken at 100 %, never in a text kept whole.
    public static func keptLetters<R: RandomNumberGenerator>(
        _ step: LimitStep, _ texts: [String], whole: Set<Int>, _ random: inout R
    ) -> [(text: Int, letter: Int)] {
        var open = texts.indices.filter { !whole.contains($0) && !texts[$0].trimmingCharacters(in: .whitespaces).isEmpty }
        var result: [(text: Int, letter: Int)] = []
        while result.count < kept(step), !open.isEmpty {
            let text = open.remove(at: Int.random(in: 0..<open.count, using: &random))
            if let letter = letter(Array(texts[text]), &random) {
                result.append((text, letter))
            }
        }
        return result
    }

    /// Noise letters for a swap.
    public static func noise<R: RandomNumberGenerator>(_ length: Int, _ random: inout R) -> String {
        String((0..<length).map { _ in noiseLetters.randomElement(using: &random)! })
    }

    private static func letter<R: RandomNumberGenerator>(_ letters: [Character], _ random: inout R) -> Int? {
        let open = letters.indices.filter { !letters[$0].isWhitespace }
        return open.randomElement(using: &random)
    }
}
