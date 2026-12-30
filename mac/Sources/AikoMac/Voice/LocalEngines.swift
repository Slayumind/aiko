import AikoKit
import Foundation

/// A model that reads the speech of one recording on this Mac. Not safe to call from two threads at
/// once; call it off the main thread. The twin of ILocalRecognizer.
protocol LocalRecognizer: AnyObject {
    /// The text after more sound came. `heard` is all the sound from the press, `soFar` the text the
    /// last call gave. With `last` the mic is closed and every word of the answer is confirmed.
    func read(_ soFar: DictationText, _ heard: [Float], last: Bool) -> DictationText
}

/// The programs that run the speech models of VoiceModel.local, one for each model. The twin of
/// LocalEngines.cs.
enum LocalEngines {
    /// Whether the program of this model is there and works. The model itself is a file apart.
    static func ready(_ model: SpeechModel) -> Bool {
        model == VoiceModel.tinyAsr ? TinyRecognizer.ready : WhisperRecognizer.ready
    }

    /// A model inside Aiko lies in the app, any other in the folder of downloads.
    static func file(of model: SpeechModel) -> String {
        model.inside ? TinyNative.folder + "/" + model.fileName : Store.folders.voiceModelFile(model)
    }

    /// The size of the file of a model, nil when it is not there.
    static func bytes(of model: SpeechModel) -> Int64? {
        (try? FileManager.default.attributesOfItem(atPath: file(of: model))[.size] as? NSNumber)?.int64Value
    }

    /// Nil when the program or the model cannot be loaded. `hint` is the one of VoiceHint.
    static func open(_ model: SpeechModel, language: String, hint: String) -> LocalRecognizer? {
        guard ready(model), bytes(of: model) == model.bytes else { return nil }
        let file = file(of: model)
        return model == VoiceModel.tinyAsr
            ? TinyRecognizer.open(model: file, language: language, words: VoiceHint.keywords(hint))
            : WhisperRecognizer.open(model: file, language: language, hint: hint)
    }
}
