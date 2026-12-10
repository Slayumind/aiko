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
    /// leave the window quiet. A limit near its end does not colour the window: see Step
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

    /// The step of violet of the environment shown, by the steps of its percent (D-537, D-608): the
    /// names of the folders, the frame of the terminal and its title. Numbers that are old or not
    /// there yet colour nothing, and with the Office open no environment is shown.
    public static LimitStep Step(LimitTone tone, int? percent, bool office) =>
        office || tone == LimitTone.Unknown ? LimitStep.Plain : BranchChips.Tone(percent);
}
