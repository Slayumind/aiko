using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// tinyasr on this computer. Unlike whisper it listens as the sound comes: a call gives it only the
/// new sound, and the model itself says which words are done and which may still change.
sealed unsafe class TinyRecognizer : ILocalRecognizer
{
    private readonly TinyNative.Functions _library;
    private readonly IntPtr _speech;
    private int _pushed;
    private bool _failed;

    private TinyRecognizer(TinyNative.Functions library, IntPtr speech)
    {
        _library = library;
        _speech = speech;
    }

    /// Tells speech from silence; ships with the library.
    private static string SilenceModel => Path.Combine(TinyNative.Folder, "silero_vad.onnx");

    public static bool Ready => TinyNative.Library is not null && File.Exists(SilenceModel);

    /// Null when the model is broken or does not know the language. words are what the recogniser
    /// leans towards.
    public static TinyRecognizer? Open(string model, string language, IReadOnlyList<string> words)
    {
        if (TinyNative.Library is not { } library)
        {
            return null;
        }

        fixed (byte* file = Zero(model), silence = Zero(SilenceModel), heard = Zero(language), list = Zero(string.Join('\n', words)))
        {
            var speech = library.Open(file, silence, heard, list);
            return speech == IntPtr.Zero ? null : new TinyRecognizer(library, speech);
        }
    }

    /// After a failure of the model the words heard before it stay.
    public DictationText Read(DictationText soFar, float[] heard, bool last)
    {
        fixed (float* sound = heard)
        {
            Check(_library.Push(_speech, sound + _pushed, (nuint)(heard.Length - _pushed)));
        }

        _pushed = heard.Length;
        if (last)
        {
            Check(_library.Finish(_speech));
        }

        var done = Text(reading: false);
        var reading = Text(reading: true);
        return last ? DictationText.Phrases($"{done} {reading}", "") : DictationText.Phrases(done, reading);
    }

    public void Dispose() => _library.Close(_speech);

    private string Text(bool reading)
    {
        nuint length;
        var text = _library.Text(_speech, reading ? 1 : 0, &length);
        return text is null ? "" : Encoding.UTF8.GetString(text, (int)length);
    }

    private void Check(int answer)
    {
        if (answer != 0 && !_failed)
        {
            _failed = true;
            Log.Write("voice input: tinyasr failed in the middle of a recording");
        }
    }

    private static byte[] Zero(string text) => Encoding.UTF8.GetBytes(text + '\0');
}
