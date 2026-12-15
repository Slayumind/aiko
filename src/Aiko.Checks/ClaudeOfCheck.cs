namespace Aiko.Checks;

/// How a check runs the real Claude Code.
static class ClaudeOfCheck
{
    /// The cheap model in the mode that asks. The settings of the person stay out: their plugins call
    /// the installed bridge, and it would write the session of the check into the real files of Aiko.
    public static readonly string[] Arguments = ["--model", "haiku", "--permission-mode", "default", "--setting-sources", "project"];
}
