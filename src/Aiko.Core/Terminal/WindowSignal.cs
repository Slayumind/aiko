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
    /// The most important state of the sessions in the one order of the signs (D-584): a session
    /// that stopped by itself first, then a question, then work. A turn ended and asleep sessions
    /// leave the window quiet. A limit near its end does not colour the window: see NearLimit
    /// (D-537).
    public static WindowSignal Of(IEnumerable<RowState> sessions) =>
        Series.StateSigns.MostImportant(sessions.Where(state => state is RowState.Stopped or RowState.Waiting or RowState.Working)
            .Select(state => Series.StateSigns.Of(state)!.Value)) switch
        {
            Series.StateSign.Stopped => WindowSignal.Stopped,
            Series.StateSign.AsksYou => WindowSignal.Waiting,
            Series.StateSign.Working => WindowSignal.Working,
            _ => WindowSignal.Quiet,
        };

    /// The environment shown is near the end of its limit, from 90 %: its name, the frame of the
    /// terminal and the texts of the session list turn quiet violet (D-537). With the Office open
    /// no environment is shown.
    public static bool NearLimit(LimitTone tone, bool office) => !office && tone == LimitTone.Critical;
}
