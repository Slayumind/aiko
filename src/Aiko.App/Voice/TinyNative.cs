using System.IO;
using System.Runtime.InteropServices;

namespace Aiko.App;

/// The functions of aiko_tinyasr.dll, the face of tinyasr made for Aiko (native/tinyasr). The library
/// catches its own failures and returns them as an answer, so none of them can close the window.
static unsafe class TinyNative
{
    /// The version of the functions this class was written for.
    private const int Version = 1;

    /// The library and its model of silence ship in a folder of their own next to Aiko.App.exe;
    /// tools/fetch-tinyasr.ps1 puts them there.
    public static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "tinyasr");

    private static readonly Lazy<Functions?> Loaded = new(Load);

    /// Null when the library is not there, does not load or is of another version.
    public static Functions? Library => Loaded.Value;

    /// The addresses are taken by hand and not with DllImport: the one resolver an assembly may have
    /// belongs to whisper (WhisperNative).
    public sealed class Functions(IntPtr library)
    {
        public readonly delegate* unmanaged<int> Version = (delegate* unmanaged<int>)NativeLibrary.GetExport(library, "aiko_speech_version");
        public readonly delegate* unmanaged<byte*, byte*, byte*, byte*, IntPtr> Open = (delegate* unmanaged<byte*, byte*, byte*, byte*, IntPtr>)NativeLibrary.GetExport(library, "aiko_speech_open");
        public readonly delegate* unmanaged<IntPtr, float*, nuint, int> Push = (delegate* unmanaged<IntPtr, float*, nuint, int>)NativeLibrary.GetExport(library, "aiko_speech_push");
        public readonly delegate* unmanaged<IntPtr, int> Finish = (delegate* unmanaged<IntPtr, int>)NativeLibrary.GetExport(library, "aiko_speech_finish");
        public readonly delegate* unmanaged<IntPtr, int, nuint*, byte*> Text = (delegate* unmanaged<IntPtr, int, nuint*, byte*>)NativeLibrary.GetExport(library, "aiko_speech_text");
        public readonly delegate* unmanaged<IntPtr, void> Close = (delegate* unmanaged<IntPtr, void>)NativeLibrary.GetExport(library, "aiko_speech_close");
    }

    private static Functions? Load()
    {
        var file = Path.Combine(Folder, "aiko_tinyasr.dll");
        if (!File.Exists(file))
        {
            return null;
        }

        try
        {
            var functions = new Functions(NativeLibrary.Load(file));
            return functions.Version() == Version ? functions : null;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            Log.Write($"tinyasr did not load: {exception.GetType().Name}");
            return null;
        }
    }
}
