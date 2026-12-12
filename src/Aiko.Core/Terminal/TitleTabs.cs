namespace Aiko.Core.Terminal;

/// How much of a tab of the title bar fits (D-535).
public enum TitleTabForm
{
    /// The whole name of an environment; the sections of the Office in words.
    Full,

    /// The part of the name before " · "; the sections as icons.
    Short,

    /// The first letters of the words of the name; the sections as icons.
    Letters,
}

/// The sections of the Office in the title bar (D-549): the plan of the days and months, the
/// register of decks, the dashboard of what was done.
public enum TitleSection
{
    Plan,
    Decks,
    Dashboard,
}

/// The tabs of the title bar: the environments, a line, the sections of the Office. They shrink
/// with the window; the limit and the counts of sessions never do. Rows: spec/cases/title-tabs.
public static class TitleTabs
{
    /// From this width the names are whole and the sections are words.
    public const double FullFrom = 1000;

    /// From this width an environment shows the first part of its name.
    public const double ShortFrom = 600;

    private const string PartMark = " · ";

    /// The sections in the order of the row, each with the icon of the set it shows.
    public static IReadOnlyList<(TitleSection Section, string Icon)> Sections { get; } =
    [
        (TitleSection.Plan, "play"),
        (TitleSection.Decks, "cards-blank"),
        (TitleSection.Dashboard, "poll-vertical"),
    ];

    public static TitleTabForm FormFor(double width) =>
        width >= FullFrom ? TitleTabForm.Full : width >= ShortFrom ? TitleTabForm.Short : TitleTabForm.Letters;

    /// The sections of the Office show their words only in the widest form.
    public static bool SectionWords(TitleTabForm form) => form == TitleTabForm.Full;

    /// What the tab of an environment shows of its name. The whole name stays in the tip.
    public static string Label(string name, TitleTabForm form) => form switch
    {
        TitleTabForm.Full => name,
        TitleTabForm.Short => FirstPart(name),
        _ => EnvironmentInitial.Letters(name),
    };

    private static string FirstPart(string name)
    {
        var mark = name.IndexOf(PartMark, StringComparison.Ordinal);
        return (mark < 0 ? name : name[..mark]).Trim();
    }
}
