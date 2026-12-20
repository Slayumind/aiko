namespace Aiko.Core.Terminal;

/// Where the review of the hooks of Aiko stands in one session (D-649).
public enum HooksAsk
{
    /// Nothing to ask: the agent asks nothing, or its hooks have run.
    None,

    /// The person has not answered yet.
    Asking,

    /// The command of the list is in the line of the agent; the person goes on there.
    Opened,

    /// Put off: the agent answers without the rules of Aiko.
    Later,
}

/// The words of the strip over the input. {0} is the name of the agent.
public static class HooksWords
{
    /// What the person would type to see the list of hooks. Enter is theirs to press.
    public const string Command = "/hooks";

    public static string Title(HooksAsk ask) => ask switch
    {
        HooksAsk.Opened => Strings.HooksOpenedTitle,
        HooksAsk.Later => Strings.HooksLaterTitle,
        _ => Strings.HooksAskTitle,
    };

    public static string Text(HooksAsk ask) => ask switch
    {
        HooksAsk.Opened => Strings.HooksOpenedText,
        HooksAsk.Later => Strings.HooksLaterText,
        _ => Strings.HooksAskText,
    };
}
