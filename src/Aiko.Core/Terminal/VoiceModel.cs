namespace Aiko.Core.Terminal;

/// A model that reads speech on this computer. Id is what the settings keep, Title what the page
/// shows. Url is our own release on GitHub, whose hosts are already allowed; null for a model that is
/// inside Aiko. The size and the hash are checked when a download ends (D-316), and for a model inside
/// Aiko when Aiko is built (native/tinyasr/release.sha256).
public sealed record SpeechModel(string Id, string Title, string FileName, string? Url, long Bytes, string Sha256)
{
    /// Comes with Aiko: nothing to download and nothing to remove.
    public bool Inside => Url is null;
}

/// The speech models of voice input and the person's own OpenAI key: where a model comes from,
/// when each engine is ready, and how a key is shown (D-313, D-314, D-316).
public static class VoiceModel
{
    private const string Releases = "https://github.com/Slayumind/aiko/releases/download/";

    /// The file of whisper.cpp on Hugging Face.
    public static readonly SpeechModel Whisper = new(
        "whisper-small", "Whisper small", "ggml-small.bin", Releases + "voice-model-1/ggml-small.bin",
        487_601_967, "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b");

    /// The model of Telegram for English, Russian and Ukrainian, unpacked.
    public static readonly SpeechModel TinyAsr = new(
        "tinyasr", "tinyasr", "tinyasr-en-ru-uk.tzf", Url: null,
        38_257_705, "78ab8bfdf294829dcc804ec9403283bb9ce4e69483ea59812c49ea5934b7ee69");

    /// The models a person can choose from, the default one first.
    public static readonly IReadOnlyList<SpeechModel> Local = [TinyAsr, Whisper];

    /// The model of someone who never chose one.
    public static SpeechModel Default => Local[0];

    /// The model a setting names. A word this version does not know is the default model: the
    /// setting is a word and not an enum, because an unknown word of an enum resets the whole file.
    public static SpeechModel Chosen(string? setting) => Local.FirstOrDefault(model => model.Id == setting) ?? Default;

    /// The OpenAI model of D-641: in noise it misses half as many words as the one before it.
    public const string CloudModel = "gpt-transcribe";

    /// The languages OpenAI may hear. Both at once: a sentence stays in the language it was said.
    public static readonly IReadOnlyList<string> CloudLanguages = ["ru", "en"];

    /// Whole megabytes, as the settings page writes them: 465.
    public static long Megabytes(long bytes) => Math.Max(0, bytes) / (1024 * 1024);

    /// modelBytes is the size of the file of the chosen model on disk, null when there is none. A
    /// file of another size is a download that stopped half way.
    public static VoiceReadiness Readiness(VoiceEngine engine, SpeechModel model, long? modelBytes, bool keyStored) => engine switch
    {
        VoiceEngine.OpenAI => keyStored ? VoiceReadiness.Ready : VoiceReadiness.NeedsKey,
        _ => modelBytes == model.Bytes ? VoiceReadiness.Ready : VoiceReadiness.NeedsModel,
    };

    /// An OpenAI key as people paste it: "sk-" and then letters, digits, "-" and "_". Spaces
    /// around it are trimmed; null when it is not a key at all.
    public static string? CleanKey(string? pasted)
    {
        var key = pasted?.Trim();
        if (key is null || key.Length < 20 || key.Length > 400 || !key.StartsWith("sk-", StringComparison.Ordinal))
        {
            return null;
        }

        return key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? key : null;
    }

    /// A stored key is never shown whole: its kind and its last four characters, enough to tell
    /// two keys apart. "sk-proj-…" keeps "sk-proj-", any other keeps "sk-".
    public static string MaskKey(string key)
    {
        var start = key.StartsWith("sk-proj-", StringComparison.Ordinal) ? "sk-proj-" : "sk-";
        return key.Length < start.Length + 8 ? start + Dots : start + Dots + key[^4..];
    }

    private const string Dots = "••••••••••";
}
