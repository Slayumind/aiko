using Aiko.Core.Terminal;

namespace Aiko.App;

/// The colours of the steps of a limit (D-597, D-608, D-613) in one place: the percent on the chip
/// of an environment and over its decks, and the names of the folders, the title and the frame of
/// the terminal of the environment shown. They speak as Claude Code does: yellow from 75 %, orange
/// from 90 %, red at 100 %.
static class LimitSteps
{
    /// The percent.
    public static string Token(LimitStep step) => step switch
    {
        LimitStep.Reached => "Destructive",
        LimitStep.Close => "Caution",
        LimitStep.Near => "LimitNear",
        _ => "Ink",
    };

    /// The name of a folder in the list; under the mouse it climbs to the colour of its step (Hover.Step).
    public static string FolderColour(LimitStep step) => step switch
    {
        LimitStep.Reached => "LimitEndMutedColor",
        LimitStep.Close => "LimitCloseMutedColor",
        LimitStep.Near => "LimitNearMutedColor",
        _ => "QuietTextColor",
    };

    /// The title of the session over the terminal.
    public static string NameColour(LimitStep step) => Token(step) + "Color";

    /// The frame of the terminal.
    public static string LineColour(LimitStep step) => step switch
    {
        LimitStep.Reached => "LimitLineEndColor",
        LimitStep.Close => "LimitLineCloseColor",
        LimitStep.Near => "LimitLineNearColor",
        _ => "HairlineColor",
    };
}
