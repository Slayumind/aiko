using Aiko.Core.Terminal;

namespace Aiko.App;

/// The colours of the steps of a limit (D-597, D-608) in one place: the percent on the chip of an
/// environment and over its decks, and the names of the folders, the title and the frame of the
/// terminal of the environment shown. Each climbs from its quiet colour to the full violet.
static class LimitSteps
{
    /// The percent: light, stronger and full violet.
    public static string Token(LimitStep step) => step switch
    {
        LimitStep.Strong => "LimitStrong",
        LimitStep.Soft => "LimitSoft",
        LimitStep.Light => "LimitMuted",
        _ => "Ink",
    };

    /// The name of a folder in the list; each violet is one hover step below the next.
    public static string FolderColour(LimitStep step) => step switch
    {
        LimitStep.Strong => "LimitSoftColor",
        LimitStep.Soft => "LimitMutedColor",
        LimitStep.Light => "LimitQuietColor",
        _ => "QuietTextColor",
    };

    /// The title of the session over the terminal.
    public static string NameColour(LimitStep step) => step switch
    {
        LimitStep.Strong => "LimitStrongColor",
        LimitStep.Soft => "LimitSoftColor",
        _ => "InkColor",
    };

    /// The frame of the terminal.
    public static string LineColour(LimitStep step) => step switch
    {
        LimitStep.Strong => "LimitLineColor",
        LimitStep.Soft => "LimitLineSoftColor",
        LimitStep.Light => "LimitLineFaintColor",
        _ => "HairlineColor",
    };
}
