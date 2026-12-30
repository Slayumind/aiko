import Foundation

/// A model that reads speech on this computer. `id` is what the settings keep, `title` what the page
/// shows. `url` is our own release on GitHub, whose hosts are already allowed; nil for a model that is
/// inside Aiko. The size and the hash are checked when a download ends (D-316), and for a model inside
/// Aiko when Aiko is built (native/tinyasr/release.sha256).
public struct SpeechModel: Sendable, Equatable {
    public let id: String
    public let title: String
    public let fileName: String
    public let url: String?
    public let bytes: Int64
    public let sha256: String

    public init(id: String, title: String, fileName: String, url: String?, bytes: Int64, sha256: String) {
        self.id = id
        self.title = title
        self.fileName = fileName
        self.url = url
        self.bytes = bytes
        self.sha256 = sha256
    }

    /// Comes with Aiko: nothing to download and nothing to remove.
    public var inside: Bool { url == nil }
}

/// The speech models of voice input and the person's own OpenAI key: where a model comes from,
/// when each engine is ready, and how a key is shown (D-313, D-314, D-316).
public enum VoiceModel {
    private static let releases = "https://github.com/Slayumind/aiko/releases/download/"

    /// The file of whisper.cpp on Hugging Face.
    public static let whisper = SpeechModel(
        id: "whisper-small", title: "Whisper small", fileName: "ggml-small.bin",
        url: releases + "voice-model-1/ggml-small.bin",
        bytes: 487_601_967, sha256: "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b")

    /// The model of Telegram for English, Russian and Ukrainian, unpacked.
    public static let tinyAsr = SpeechModel(
        id: "tinyasr", title: "tinyasr", fileName: "tinyasr-en-ru-uk.tzf",
        url: nil,
        bytes: 38_257_705, sha256: "78ab8bfdf294829dcc804ec9403283bb9ce4e69483ea59812c49ea5934b7ee69")

    /// The models a person can choose from, the default one first.
    public static let local = [tinyAsr, whisper]

    /// The model of someone who never chose one.
    public static let `default` = tinyAsr

    /// The model a setting names. A word this version does not know is the default model: the
    /// setting is a word and not an enum, because an unknown word of an enum resets the whole file.
    public static func chosen(_ setting: String?) -> SpeechModel { local.first { $0.id == setting } ?? `default` }

    /// The OpenAI model of D-641: in noise it misses half as many words as the one before it.
    public static let cloudModel = "gpt-transcribe"

    /// The languages OpenAI may hear. Both at once: a sentence stays in the language it was said.
    public static let cloudLanguages = ["ru", "en"]

    /// Whole megabytes, as the settings page writes them: 465.
    public static func megabytes(_ bytes: Int64) -> Int64 { max(0, bytes) / (1024 * 1024) }

    /// modelBytes is the size of the file of the chosen model on disk, nil when there is none. A
    /// file of another size is a download that stopped half way.
    public static func readiness(_ engine: VoiceEngine, model: SpeechModel, modelBytes: Int64?, keyStored: Bool) -> VoiceReadiness {
        switch engine {
        case .openAI: return keyStored ? .ready : .needsKey
        case .local: return modelBytes == model.bytes ? .ready : .needsModel
        }
    }

    /// An OpenAI key as people paste it: "sk-" and then letters, digits, "-" and "_". Spaces
    /// around it are trimmed; nil when it is not a key at all.
    public static func cleanKey(_ pasted: String?) -> String? {
        guard let key = pasted?.trimmingCharacters(in: .whitespacesAndNewlines),
              key.count >= 20, key.count <= 400, key.hasPrefix("sk-") else { return nil }
        let allowed = key.unicodeScalars.allSatisfy {
            ($0.isASCII && (CharacterSet.alphanumerics.contains($0))) || $0 == "-" || $0 == "_"
        }
        return allowed ? key : nil
    }

    /// A stored key is never shown whole: its kind and its last four characters, enough to tell
    /// two keys apart. "sk-proj-…" keeps "sk-proj-", any other keeps "sk-".
    public static func maskKey(_ key: String) -> String {
        let start = key.hasPrefix("sk-proj-") ? "sk-proj-" : "sk-"
        return key.count < start.count + 8 ? start + dots : start + dots + String(key.suffix(4))
    }

    private static let dots = "••••••••••"
}
