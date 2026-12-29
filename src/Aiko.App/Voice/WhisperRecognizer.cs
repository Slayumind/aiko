using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// whisper small on this computer (D-314). Loaded on the press (0.4 s, inside the time the mic
/// takes to wake up) and freed when the recording is over: the model holds about 870 MB.
///
/// It keeps nothing between calls: every pass reads the whole recording again.
sealed unsafe class WhisperRecognizer : ILocalRecognizer
{
    private readonly IntPtr _context;
    private readonly IntPtr _language;
    private readonly IntPtr _hint;
    private readonly int _hintTokens;
    private readonly IntPtr _vadModel;
    private readonly string _hintText;

    private WhisperRecognizer(IntPtr context, string language, string hint, string vadModel)
    {
        _context = context;
        _language = Marshal.StringToCoTaskMemUTF8(language);
        _hintText = hint;
        _hint = hint.Length > 0 ? Marshal.StringToCoTaskMemUTF8(hint) : IntPtr.Zero;
        _hintTokens = hint.Length > 0 ? WhisperNative.whisper_token_count(context, _hint) : 0;
        _vadModel = Marshal.StringToCoTaskMemUTF8(vadModel);
    }

    /// The VAD model ships with the app; without it silence turns into "[Музыка]".
    private static string VadModel => Path.Combine(WhisperNative.Folder, "ggml-silero-v5.1.2.bin");

    public static bool Ready => WhisperNative.Ready && File.Exists(VadModel);

    /// Null when the model cannot be loaded.
    public static WhisperRecognizer? Open(string model, string language, string hint)
    {
        WhisperNative.whisper_log_set(&WhisperNative.Quiet, null);
        var parameters = WhisperNative.DefaultContextParams();
        parameters.use_gpu = 0;
        var path = Marshal.StringToCoTaskMemUTF8(model);
        var context = WhisperNative.whisper_init_from_file_with_params(path, parameters);
        Marshal.FreeCoTaskMem(path);
        return context == IntPtr.Zero ? null : new WhisperRecognizer(context, language, hint, VadModel);
    }

    /// Takes about 2 s for a phrase on a laptop processor.
    ///
    /// whisper may give the hint back over noise as well, alone or in the middle of speech; the echo
    /// is cut out. Every pass reads the whole recording again, so only the last one is logged.
    public DictationText Read(DictationText soFar, float[] heard, bool last)
    {
        var result = VoiceHint.WithoutEcho(Pass(heard), _hintText);
        if (!last)
        {
            return soFar.Pass(result.Text);
        }

        VoiceEchoLog.Write("Whisper", result);
        return soFar.Final(result.Text);
    }

    /// What every pass asks of whisper, whatever the language and the words of the hint.
    ///
    /// whisper reads half a minute at a time. Two of its defaults hurt a longer recording:
    /// - Without timestamps it jumps to the next half minute and loses the words in between.
    /// - It gives the words it has read to the next half minute, and one wrong phrase came back thirteen
    ///   times. So every half minute gets the hint alone: the hint is carried, and the room for text
    ///   (n_max_text_ctx) holds its tokens and the one mark whisper puts before them.
    internal static WhisperNative.FullParams Settings(int hintTokens)
    {
        var parameters = WhisperNative.DefaultParams();
        parameters.n_threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
        parameters.no_timestamps = 0;
        parameters.carry_initial_prompt = 1;
        parameters.n_max_text_ctx = hintTokens + 1;
        parameters.print_progress = 0;
        parameters.print_realtime = 0;
        parameters.print_timestamps = 0;
        parameters.vad = 1;
        return parameters;
    }

    private string Pass(float[] samples)
    {
        var parameters = Settings(_hintTokens);
        parameters.language = _language;
        parameters.initial_prompt = _hint;
        parameters.vad_model_path = _vadModel;

        int result;
        fixed (float* sound = samples)
        {
            result = WhisperNative.whisper_full(_context, parameters, sound, samples.Length);
        }

        if (result != 0)
        {
            return "";
        }

        var text = new StringBuilder();
        var segments = WhisperNative.whisper_full_n_segments(_context);
        for (var i = 0; i < segments; i++)
        {
            text.Append(Marshal.PtrToStringUTF8(WhisperNative.whisper_full_get_segment_text(_context, i)));
        }

        return text.ToString().Trim();
    }

    public void Dispose()
    {
        WhisperNative.whisper_free(_context);
        Marshal.FreeCoTaskMem(_language);
        Marshal.FreeCoTaskMem(_hint);
        Marshal.FreeCoTaskMem(_vadModel);
    }
}
