namespace Aiko.Core.Terminal;

/// What the colour of the terminal window says about the chosen environment (D-435, D-441).
public enum WindowSignal
{
    /// Nothing needs the person and nothing runs: the window has no colour.
    Quiet,
    Working,
    Stopped,
    Waiting,
}

public static class WindowSignals
{
    /// A question has to be answered now, so it goes first, then a session that stopped by itself,
    /// then work. A limit near its end does not colour the window: see NearLimit (D-537).
    public static WindowSignal Of(IEnumerable<RowState> sessions)
    {
        var states = sessions as ICollection<RowState> ?? [.. sessions];
        return states.Contains(RowState.Waiting) ? WindowSignal.Waiting
            : states.Contains(RowState.Stopped) ? WindowSignal.Stopped
            : states.Contains(RowState.Working) ? WindowSignal.Working
            : WindowSignal.Quiet;
    }

    /// The environment shown is near the end of its limit, from 90 %: its name, the frame of the
    /// terminal and the texts of the session list turn quiet violet (D-537). With the Office open
    /// no environment is shown.
    public static bool NearLimit(LimitTone tone, bool office) => !office && tone == LimitTone.Critical;
}
