using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using Aiko.Core.Series;

namespace Aiko.App;

/// The sounds of the signs (D-375, D-584): one per colour, Aiko's own, so they are not taken for
/// mail or a chat, and one family: two notes of a koto in the same register. Green, free: E then
/// B; yellow, asks you: B then E pressed up; red, stopped: B twice. The sound is chosen by the
/// colour of the sign, so a new sign of a colour has its sound with no new code. The files are
/// quiet themselves; the player has no volume. They play only while the system takes notices: not
/// while "Do not disturb", a presentation or a full-screen app is on. The files are made by
/// tools/make-soft-sounds.py in the workspace.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class NoticeSound
{
    private static readonly Dictionary<SignTone, byte[]> Waves = [];

    public static void Play(StateSign sign)
    {
        if (!SystemAcceptsNotices() || Aiko.Core.Terminal.Notices.FileOf(StateSigns.Tone(sign)) is not { } file)
        {
            return;
        }

        try
        {
            var tone = StateSigns.Tone(sign);
            if (!Waves.TryGetValue(tone, out var wave))
            {
                Waves[tone] = wave = Read(file);
            }

            // A new player each time: one that still plays would be cut off by the next sound.
            new SoundPlayer(new MemoryStream(wave)).Play();
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            Log.Write($"notice sound: {e.GetType().Name}");
        }
    }

    private static byte[] Read(string file)
    {
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Aiko.App;component/Assets/Sounds/" + file, UriKind.Absolute))
            ?? throw new IOException("the sound is not in the app");
        using var stream = resource.Stream;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// Whether the system takes notices now (SHQueryUserNotificationState).
    private static bool SystemAcceptsNotices() =>
        SHQueryUserNotificationState(out var state) != 0 || state == AcceptsNotifications;

    private const int AcceptsNotifications = 5;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
}
