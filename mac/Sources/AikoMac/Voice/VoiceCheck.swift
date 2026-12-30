@preconcurrency import AVFoundation
import AikoKit
import AppKit

/// --try-voice: voice input from the key to the words in the field, with a recording in place of
/// the microphone, named by the argument after --try-voice. The model is the default one; with
/// AIKO_TRY_MODEL=whisper-small it is Whisper, which must already be on the disk. A
/// command line is started in a temporary folder, nothing is saved, and the words heard never go to
/// the log: the lines say only what happened.
@MainActor
enum VoiceCheck {
    static func run(_ host: TerminalHost, wav: String?) {
        guard let wav, let sound = FileSound.read(wav) else {
            Log.write("self test: voice SKIP: --try-voice names no file that reads")
            NSApp.terminate(nil)
            return
        }
        Recording.source = { FileSound(sound) }

        let folder = (NSTemporaryDirectory() as NSString).appendingPathComponent("aiko-try-voice")
        try? FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        host.show()
        let id = host.startForCheck(in: folder, kind: .shell)
        var settings = Store.settings()
        settings.voiceInput = true
        settings.voiceEngine = .local
        let model = VoiceModel.chosen(ProcessInfo.processInfo.environment["AIKO_TRY_MODEL"])
        settings.voiceLocalModel = model.id
        host.voice?.use(settings)
        let editor = host.editor

        Task { @MainActor in
            check("the model is on the disk and starts", LocalEngines.bytes(of: model) == model.bytes && LocalEngines.ready(model), model.id)
            check("the mic button stands in the editor", !editor.mic.isHidden && editor.mic.frame.width > 10)
            try? await Task.sleep(for: .seconds(1))

            editor.setText("", caret: 0)
            _ = host.pressForCheck(49, shift: true)
            check("Cmd+Shift+Space starts a recording", editor.dictating && editor.mic.recording)
            let listening = await until(3) { editor.voiceWord.textColor == Theme.nsDestructive }
            check("the first sound turns warming into listening, with the wave", listening && !editor.wave.isHidden,
                  editor.voiceWord.stringValue)

            // While the recording plays, the words come into the field before the end (D-354).
            let playing = Double(sound.count) / Microphone.rate
            let early = await until(playing + 0.5) { !editor.text.string.isEmpty }
            check("words show in the field while the person speaks", early)
            try? await Task.sleep(for: .seconds(max(0, playing - 0.5)))

            _ = host.pressForCheck(49, shift: true)
            let ended = await until(15) { !editor.dictating }
            let words = editor.text.string.split(separator: " ").count
            check("the second press ends it and the words stay in the field", ended && words >= 4, "\(words) words")
            check("the field is editable again and the line under it is back",
                  editor.text.isEditable && !editor.hint.isHidden && editor.voiceLine.isHidden)

            editor.setText("kept", caret: 4)
            _ = host.pressForCheck(49, shift: true)
            try? await Task.sleep(for: .seconds(1.5))
            _ = editor.press(53, [])
            let cancelled = await until(3) { !editor.dictating }
            check("Esc drops the recording and keeps what was typed", cancelled && editor.text.string == "kept",
                  editor.text.string)
            check("no line above the field", editor.noticeBar.isHidden)
            await longRecording(beside: wav, model)

            if let id { host.closeSession(id) }
            host.closeForCheck()
            try? await Task.sleep(for: .milliseconds(500))
            NSApp.terminate(nil)
        }
    }

    /// whisper reads half a minute at a time, and a wrong setting loses half of the words of a longer
    /// recording or repeats a phrase of it many times. The phrases beside the given one are read one by
    /// one and then as one recording, in two orders: the whole must have about the words of its parts.
    private static func longRecording(beside wav: String, _ model: SpeechModel) async {
        let folder = (wav as NSString).deletingLastPathComponent
        let names = ((try? FileManager.default.contentsOfDirectory(atPath: folder)) ?? []).filter { $0.hasSuffix(".wav") }.sorted()
        let parts = names.compactMap { FileSound.read((folder as NSString).appendingPathComponent($0)) }
        let gap = [Float](repeating: 0, count: Int(Microphone.rate / 2))
        let wholes = [Array(parts.joined(separator: gap)), Array(parts.reversed().joined(separator: gap))]
        guard Double(wholes[0].count) / Microphone.rate > 45 else {
            Log.write("self test: voice SKIP the long recording: the phrases beside it are under 45 s")
            return
        }
        let counted = await Task.detached { () -> (parts: Int, wholes: [Int])? in
            // tinyasr listens to one recording, so each sound gets a recogniser of its own.
            func words(_ sound: [Float]) -> Int? {
                LocalEngines.open(model, language: "ru", hint: "Aiko, in-progress, TalkInput.cs.")?
                    .read(.empty, sound, last: true).text.split(separator: " ").count
            }
            let heard = parts.compactMap(words)
            guard heard.count == parts.count else { return nil }
            return (heard.reduce(0, +), wholes.compactMap(words))
        }.value
        guard let counted else { return check("a long recording keeps its words", false, "the model did not load") }
        check("a long recording keeps its words, each once",
              counted.wholes.allSatisfy { $0 * 100 >= counted.parts * 85 && $0 * 100 <= counted.parts * 115 },
              "\(counted.wholes) of \(counted.parts) words")
    }

    private static func check(_ what: String, _ ok: Bool, _ seen: String = "") {
        Log.write("self test: voice \(ok ? "ok" : "FAIL") \(what)\(seen.isEmpty ? "" : " [\(seen)]")")
    }

    private static func until(_ seconds: Double, _ done: @MainActor () -> Bool) async -> Bool {
        let end = Date().addingTimeInterval(seconds)
        while Date() < end {
            if done() { return true }
            try? await Task.sleep(for: .milliseconds(100))
        }
        return done()
    }
}

/// A recording played as if it came from the microphone: a tenth of a second at a time, in real
/// time, then silence.
final class FileSound: SoundSource, @unchecked Sendable {
    private let sound: [Float]
    private let lock = NSLock()
    private var played = 0
    private var loudness = 0.0
    private var heard = false
    private var timer: DispatchSourceTimer?

    var firstSound: (@Sendable () -> Void)?
    var lost: (@Sendable () -> Void)?

    init(_ sound: [Float]) {
        self.sound = sound
    }

    var level: Double { lock.withLock { loudness } }

    func start() -> Bool {
        let timer = DispatchSource.makeTimerSource(queue: .global(qos: .userInitiated))
        timer.schedule(deadline: .now() + 0.1, repeating: 0.1)
        timer.setEventHandler { [weak self] in self?.tick() }
        self.timer = timer
        timer.resume()
        return true
    }

    func heardSoFar() -> [Float] {
        lock.withLock { Array(sound.prefix(played)) }
    }

    func stop() {
        timer?.cancel()
        timer = nil
    }

    private func tick() {
        let step = Int(Microphone.rate / 10)
        let first = lock.withLock { () -> Bool in
            let piece = sound[min(played, sound.count)..<min(played + step, sound.count)]
            played += step
            let energy = piece.reduce(0.0) { $0 + Double($1) * Double($1) }
            loudness = piece.isEmpty ? 0 : min(1, (energy / Double(piece.count)).squareRoot() * 8)
            if !heard, piece.contains(where: { abs($0) > 2.0 / 32768 }) {
                heard = true
                return true
            }
            return false
        }
        if first { firstSound?() }
    }

    /// A WAV file as 16 kHz mono samples.
    static func read(_ path: String) -> [Float]? {
        guard let file = try? AVAudioFile(forReading: URL(fileURLWithPath: path)),
              let target = AVAudioFormat(commonFormat: .pcmFormatFloat32, sampleRate: Microphone.rate, channels: 1, interleaved: false),
              let source = AVAudioPCMBuffer(pcmFormat: file.processingFormat, frameCapacity: AVAudioFrameCount(file.length)),
              (try? file.read(into: source)) != nil,
              let converter = AVAudioConverter(from: file.processingFormat, to: target) else { return nil }
        let capacity = AVAudioFrameCount(Double(file.length) * Microphone.rate / file.processingFormat.sampleRate) + 1024
        guard let out = AVAudioPCMBuffer(pcmFormat: target, frameCapacity: capacity) else { return nil }
        let given = Given()
        var error: NSError?
        converter.convert(to: out, error: &error) { _, status in
            if given.done {
                status.pointee = .endOfStream
                return nil
            }
            given.done = true
            status.pointee = .haveData
            return source
        }
        guard error == nil, let channel = out.floatChannelData?[0] else { return nil }
        return Array(UnsafeBufferPointer(start: channel, count: Int(out.frameLength)))
    }

    private final class Given: @unchecked Sendable {
        var done = false
    }
}
