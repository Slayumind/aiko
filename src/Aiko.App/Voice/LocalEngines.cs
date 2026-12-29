using System.IO;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// A model that reads the speech of one recording on this computer. Not safe to call from two
/// threads at once; call it off the window's thread.
interface ILocalRecognizer : IDisposable
{
    /// The text after more sound came. heard is all the sound from the press, soFar the text the
    /// last call gave. With last the mic is closed and every word of the answer is confirmed.
    DictationText Read(DictationText soFar, float[] heard, bool last);
}

/// The programs that run the speech models of VoiceModel.Local, one for each model.
static class LocalEngines
{
    /// Whether the program of this model is there and works. The model itself is a download apart.
    public static bool Ready(SpeechModel model) => model == VoiceModel.TinyAsr ? TinyRecognizer.Ready : WhisperRecognizer.Ready;

    /// Null when the program or the model cannot be loaded. hint is the one of VoiceHint.
    public static ILocalRecognizer? Open(SpeechModel model, string language, string hint) =>
        Open(model, ThisComputer.Folders.VoiceModelFile(model), language, hint);

    /// The same with the file of the model in another place, for a check.
    internal static ILocalRecognizer? Open(SpeechModel model, string file, string language, string hint)
    {
        if (!Ready(model) || !File.Exists(file))
        {
            return null;
        }

        return model == VoiceModel.TinyAsr
            ? TinyRecognizer.Open(file, language, VoiceHint.Keywords(hint))
            : WhisperRecognizer.Open(file, language, hint);
    }
}
