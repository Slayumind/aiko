import AikoKit
import Foundation

/// tinyasr on this Mac. Unlike whisper it listens as the sound comes: a call gives it only the new
/// sound, and the model itself says which words are done and which may still change. The twin of
/// TinyRecognizer.cs.
final class TinyRecognizer: LocalRecognizer {
    private let library: TinyNative
    private let speech: OpaquePointer
    private var pushed = 0
    private var failed = false

    private init(library: TinyNative, speech: OpaquePointer) {
        self.library = library
        self.speech = speech
    }

    deinit {
        library.close(speech)
    }

    /// Tells speech from silence; ships with the library.
    private static let silenceModel = TinyNative.folder + "/silero_vad.onnx"

    static var ready: Bool { TinyNative.library != nil && FileManager.default.fileExists(atPath: silenceModel) }

    /// Nil when the model is broken or does not know the language. `words` are what the recogniser leans
    /// towards.
    static func open(model: String, language: String, words: [String]) -> TinyRecognizer? {
        guard let library = TinyNative.library,
              let speech = library.open(model, silenceModel, language, words.joined(separator: "\n")) else { return nil }
        return TinyRecognizer(library: library, speech: speech)
    }

    /// After a failure of the model the words heard before it stay.
    func read(_ soFar: DictationText, _ heard: [Float], last: Bool) -> DictationText {
        check(heard[pushed...].withUnsafeBufferPointer { library.push(speech, $0.baseAddress, $0.count) })
        pushed = heard.count
        if last {
            check(library.finish(speech))
        }

        let done = text(reading: false)
        let reading = text(reading: true)
        return last ? .phrases(done: "\(done) \(reading)", reading: "") : .phrases(done: done, reading: reading)
    }

    private func text(reading: Bool) -> String {
        var length = 0
        guard let text = library.text(speech, reading ? 1 : 0, &length) else { return "" }
        return String(decoding: UnsafeBufferPointer(start: text, count: length), as: UTF8.self)
    }

    private func check(_ answer: Int32) {
        if answer != 0 && !failed {
            failed = true
            Log.write("voice input: tinyasr failed in the middle of a recording")
        }
    }
}
