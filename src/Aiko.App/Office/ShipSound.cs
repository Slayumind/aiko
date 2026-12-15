using System.IO;
using Aiko.Core.Office;

namespace Aiko.App;

/// The sound of a release or a goal that ships (D-630): a note for the divisions of its bar, climbing
/// with the fill, and the reward. It is mixed into one sound before it plays, so the notes keep their
/// time. The person has just held the key, so "Do not disturb" does not matter here; the switch of
/// the sounds in the settings does.
static class ShipSound
{
    /// A check ships releases of its own and plays nothing (Aiko.Checks sets it).
    internal static bool Silent { get; set; }

    public static void Play(FillMoment moment)
    {
        if (Silent || !SettingsStore.Load().NotifySound)
        {
            return;
        }

        try
        {
            if (moment.Sound(NoticeSound.Read) is { } wave)
            {
                NoticeSound.Start(wave);
            }
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            Log.Write($"ship sound: {e.GetType().Name}");
        }
    }
}
