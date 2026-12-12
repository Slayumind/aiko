import AikoKit
import SwiftUI

/// The glitches of the names of the environment shown as its limit runs out (D-614): the names of
/// the folders and sessions in the list and the title over the terminal. The core says what breaks
/// (LimitGlitch); this draws it. The clock runs only while a step of the limit is reached, motion is
/// on, a name is on the screen and the window is not away, so a window nobody sees and a calm one do
/// nothing. The twin of LimitGlitches.cs.
@MainActor
final class LimitGlitches {
    /// One name on the screen and what is broken in it now. Each name watches only its own.
    final class Entry: ObservableObject {
        fileprivate(set) var text = ""
        /// The name of the session chosen never keeps a broken letter.
        fileprivate(set) var whole = false
        @Published fileprivate(set) var glitch: Glitch?
        @Published fileprivate(set) var kept: [Int: Character] = [:]
    }

    private var entries: [Entry] = []
    private var clock: Timer?
    private var step = LimitStep.plain
    private var keptStale = true
    private var random = SystemRandomNumberGenerator()

    /// Whether the window is on screen: away or minimized, the clock stands.
    var inView = false {
        didSet { if inView != oldValue { run() } }
    }

    /// For the checks: whether the clock runs.
    var runsForCheck: Bool { clock != nil }

    /// The step of the environment shown.
    func set(_ step: LimitStep) {
        guard step != self.step else { return }
        self.step = step
        keptStale = true
        run()
    }

    fileprivate func join(_ entry: Entry, _ text: String, whole: Bool) {
        entry.text = text
        entry.whole = whole
        if !entries.contains(where: { $0 === entry }) {
            entries.append(entry)
        }
        keptStale = true
        run()
    }

    fileprivate func leave(_ entry: Entry) {
        entries.removeAll { $0 === entry }
        keptStale = true
        run()
    }

    private func run() {
        let on = LimitGlitch.every(step) != nil && !Motion.reduceMotion && inView && !entries.isEmpty
        if on, clock == nil {
            let timer = Timer(timeInterval: Double(LimitGlitch.tick) / 1000, repeats: true) { [weak self] _ in
                MainActor.assumeIsolated { self?.tick() }
            }
            clock = timer
            RunLoop.main.add(timer, forMode: .common)
        } else if !on, let timer = clock {
            timer.invalidate()
            clock = nil
        }
        if !on {
            for entry in entries where !entry.kept.isEmpty || entry.glitch != nil {
                entry.kept = [:]
                entry.glitch = nil
            }
        }
    }

    private func tick() {
        let texts = entries.map(\.text)
        if keptStale {
            keptStale = false
            let whole = Set(entries.indices.filter { entries[$0].whole })
            var kept: [Int: [Int: Character]] = [:]
            for (text, letter) in LimitGlitch.keptLetters(step, texts, whole: whole, &random) {
                kept[text, default: [:]][letter] = LimitGlitch.noise(1, &random).first
            }
            for (at, entry) in entries.enumerated() where entry.kept != kept[at] ?? [:] {
                entry.kept = kept[at] ?? [:]
            }
        }

        // The letters that stay broken tremble now and then.
        for entry in entries where !entry.kept.isEmpty && Int.random(in: 0..<4, using: &random) == 0 {
            entry.kept = entry.kept.mapValues { _ in LimitGlitch.noise(1, &random).first ?? "#" }
        }

        if let glitch = LimitGlitch.next(step, texts, &random) {
            let entry = entries[glitch.text]
            entry.glitch = glitch
            DispatchQueue.main.asyncAfter(deadline: .now() + Double(glitch.milliseconds) / 1000) { [weak entry] in
                MainActor.assumeIsolated { entry?.glitch = nil }
            }
        }
    }
}

/// A name that may break while it is on the screen.
struct GlitchName: View {
    let text: String
    let size: CGFloat
    let tone: Color
    var weight = Font.Weight.regular
    var whole = false
    let glitches: LimitGlitches

    @StateObject private var entry = LimitGlitches.Entry()

    var body: some View {
        words
            .font(Theme.mono(size, weight: weight))
            .foregroundStyle(Lit(tone))
            .lineLimit(1)
            .truncationMode(.tail)
            .overlay(alignment: .leading) { slices }
            .onAppear { glitches.join(entry, text, whole: whole) }
            .onChange(of: text) { _, text in glitches.join(entry, text, whole: whole) }
            .onChange(of: whole) { _, whole in glitches.join(entry, text, whole: whole) }
            .onDisappear { glitches.leave(entry) }
    }

    /// The text with its broken letters and the glitch of this moment, if any.
    private var words: Text {
        guard entry.glitch != nil || !entry.kept.isEmpty else { return Text(text) }
        let noise = Array(entry.glitch?.noise ?? "")
        var made = Text("")
        for (at, letter) in text.enumerated() {
            if let broken = entry.kept[at] {
                made = made + Text(String(broken))
            } else if let glitch = entry.glitch, at >= glitch.from, at < glitch.from + glitch.length {
                switch glitch.kind {
                case .swap: made = made + Text(String(at - glitch.from < noise.count ? noise[at - glitch.from] : letter))
                case .flicker: made = made + Text(String(letter)).foregroundColor(tone.opacity(at % 2 == 0 ? 0 : 0.25))
                case .slice: made = made + Text(String(letter)).foregroundColor(.clear)
                }
            } else {
                made = made + Text(String(letter))
            }
        }
        return made
    }

    /// Letters moved aside, each with a violet and a yellow copy at its edges. The type is
    /// monospaced, so the place of a letter is its number.
    @ViewBuilder private var slices: some View {
        if let glitch = entry.glitch, glitch.kind == .slice {
            let letters = Array(text)
            let advance = Theme.monoFont(size).maximumAdvancement.width
            ZStack(alignment: .leading) {
                ForEach(glitch.from..<min(glitch.from + glitch.length, letters.count), id: \.self) { at in
                    let shift: CGFloat = (letters[at].unicodeScalars.first?.value ?? 0) % 2 == 0 ? 3 : -3
                    let left = CGFloat(at) * advance + shift
                    Text(String(letters[at])).foregroundStyle(Theme.deckViolet).opacity(0.8).offset(x: left - 2)
                    Text(String(letters[at])).foregroundStyle(Theme.limitNear).opacity(0.8).offset(x: left + 2)
                    Text(String(letters[at])).foregroundStyle(tone).offset(x: left)
                }
            }
            .font(Theme.mono(size, weight: weight))
            .fixedSize()
            .allowsHitTesting(false)
        }
    }
}
