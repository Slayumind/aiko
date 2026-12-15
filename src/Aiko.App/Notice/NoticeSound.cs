using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using Aiko.Core.Series;

namespace Aiko.App;

/// The sounds of the signs (D-375, D-584): one per colour, Aiko's own, so they are not taken for
/// mail or a chat, and one family: the lead of an arcade machine (D-630). Green, free: three notes up
/// to rest; yellow, asks you: two notes that slide up and stay open; red, stopped: a low note twice. The sound is chosen by the
/// colour of the sign, so a new sign of a colour has its sound with no new code. The files are
/// quiet themselves; the player has no volume. They play only while the system takes notices: not
/// while "Do not disturb", a presentation or a full-screen app is on. The files are made by
/// tools/make-retro-sounds.py in the workspace.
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

            Start(wave);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            Log.Write($"notice sound: {e.GetType().Name}");
        }
    }

    /// Plays a sound without waiting for its end. A sound that still plays stops: Windows has one
    /// voice for them.
    internal static void Start(byte[] wave) => new SoundPlayer(new MemoryStream(wave)).Play();

    /// A file of Assets/Sounds.
    internal static byte[] Read(string file)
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
