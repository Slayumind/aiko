using Aiko.Core.Series;

namespace Aiko.Core.Terminal;

/// When a change of a session plays a sound, and which one (D-375, D-409, D-584). A sound is a class
/// of its own: each colour of the signs has one, and a session plays the sound of the sign it comes
/// to when that sign wants the person: ? asks you (yellow), ~ free (green), / stopped (red). Work
/// plays nothing, and a turn the person has seen is no news. Rows: spec/cases/notices.
public static class Notices
{
    /// The sign whose sound a change plays, or null for none. before is null for a terminal seen
    /// for the first time. sound: the setting of the sound. inFocus: the terminal window is on
    /// screen and has the keyboard. open: the change is in the session open in it, which the person
    /// already sees.
    public static StateSign? SoundOf(TerminalActivity? before, TerminalActivity now, bool sound, bool inFocus, bool open)
    {
        if (!sound || now is not (TerminalActivity.Waiting or TerminalActivity.Done or TerminalActivity.Exited) || before == now || (inFocus && open))
        {
            return null;
        }

        return StateSigns.OfSession(now);
    }

    /// The file of the sound of a colour, in Assets/Sounds of the app; a quiet sign has none. A sign
    /// plays the sound of its colour, so a new sign of a colour has its sound with no new code.
    public static string? FileOf(SignTone tone) => tone switch
    {
        SignTone.Positive => "free.wav",
        SignTone.Caution => "asks.wav",
        SignTone.Critical => "stopped.wav",
        _ => null,
    };

    /// Many sessions changed at once: one sound plays, the one of the most important sign.
    public static StateSign? Loudest(IEnumerable<StateSign?> signs) =>
        StateSigns.MostImportant(signs.OfType<StateSign>());
}
