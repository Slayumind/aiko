using System.Diagnostics;
using System.Globalization;

namespace Aiko.App;

/// What one recording took from the computer, as one line of the log: the engine, the length of the
/// sound, the wait for the text after the second press, the processor time and the memory. Numbers
/// only: what a person said never goes there (PRIVACY.md).
sealed class VoiceMeter(string engine)
{
    private readonly TimeSpan _processor = Now(process => process.TotalProcessorTime);
    private readonly long _memory = Now(process => process.PrivateMemorySize64);
    private readonly Stopwatch _wait = new();
    private long _most;

    /// The mic is closed: from here the person waits for the text.
    public void Finishing() => _wait.Start();

    /// Called while the model is loaded: the most memory seen is the one in the line.
    public void Look() => _most = Math.Max(_most, Now(process => process.PrivateMemorySize64) - _memory);

    public string Line(int samples)
    {
        var processor = Now(process => process.TotalProcessorTime) - _processor;
        return string.Create(CultureInfo.InvariantCulture,
            $"voice input: {engine}, {samples / 16000.0:0.0} s of sound, text {_wait.Elapsed.TotalSeconds:0.00} s after the end, "
            + $"processor {processor.TotalSeconds:0.0} s, memory {Math.Max(0, _most) / (1024 * 1024)} MB");
    }

    private static T Now<T>(Func<Process, T> value)
    {
        using var process = Process.GetCurrentProcess();
        return value(process);
    }
}
