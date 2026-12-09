using System.Globalization;
using Aiko.Core.Series;

namespace Aiko.Core.Terminal;

/// The two branches of the window (D-595): conversations with agents, and the Office.
public enum WindowBranch
{
    Agents,
    Office,
}

/// The sign and number on a chip of the column: the most important state in its colour and how
/// many agents wait for the person, `/ 6` or `? 1`; `* 2` when they only work.
public sealed record ChipMark(StateSign Sign, int Count);

/// What a chip of the left column shows (D-595): the face of the Agents chip, the sign and number
/// on the chip of another branch or environment, the full row in its tip and the limit from 70 %.
/// Rows: spec/cases/branch-chips.
public static class BranchChips
{
    /// The face of the Agents chip, from all agents of both environments in the order of D-584:
    /// stopped, asks, free, then the limit of the fullest environment, then working, then nobody.
    /// Null without a persona in any environment (D-199): the chip shows square-terminal instead.
    public static AikoFace? Face(SessionCounts agents, int? limit, bool persona)
    {
        if (!persona)
        {
            return null;
        }

        AikoFace?[] faces =
        [
            agents.Stopped > 0 ? AikoFace.Error : null,
            agents.Waiting > 0 ? AikoFace.Waiting : null,
            agents.Done > 0 ? AikoFace.Done : null,
            limit >= TrayMood.AsleepAt ? AikoFace.Asleep : limit >= TrayMood.TiredAt ? AikoFace.Tired : null,
            agents.Working > 0 ? AikoFace.Working : null,
        ];
        return faces.OfType<AikoFace>().DefaultIfEmpty(AikoFace.Fresh).MaxBy(TrayMood.Importance);
    }

    /// The icon of the Agents chip without a persona.
    public const string NoFaceIcon = "square-terminal";

    /// The icon of the Office chip.
    public const string OfficeIcon = "cards-blank";

    /// The mark of the Agents chip, always (D-597), and of the chip of an environment not chosen
    /// (D-600): one sign and one number, the rule of the tray (D-584), the colour of the most
    /// important state and the number of all who wait. Agents that only work show `*` and their
    /// number, so the count on «Агенты» can be found on the chip of its environment; nobody shows
    /// nothing.
    public static ChipMark? Mark(SessionCounts agents) =>
        Waiting(agents) ?? (agents.Working > 0 ? new ChipMark(StateSign.Working, agents.Working) : null);

    /// The mark of those who wait for the person: stopped, asking or free.
    private static ChipMark? Waiting(SessionCounts agents)
    {
        var badge = agents.Badge;
        return badge.Kind switch
        {
            BadgeKind.Stopped => new ChipMark(StateSign.Stopped, badge.Count),
            BadgeKind.Waiting => new ChipMark(StateSign.AsksYou, badge.Count),
            BadgeKind.Done => new ChipMark(StateSign.YourTurn, badge.Count),
            _ => null,
        };
    }

    /// The full row for the tip: «остановилась 1 · спрашивают 2 · свободны 3 · работает 1», the
    /// most important first, zeros left out. Empty when nobody is there.
    public static string Row(SessionCounts agents) =>
        string.Join(" · ", agents.Marks.Where(mark => mark.Count > 0).Select(mark => Word(mark.Sign, mark.Count)));

    /// The percent comes on the chip of an environment from here: half the limit is spent (D-597).
    public const int PercentFrom = 50;

    /// From here the percent is a soft violet.
    public const int SoftFrom = 75;

    /// The limit on the chip of an environment: from 50 % (D-597), «82%»; null below.
    public static string? Percent(int? percent) =>
        percent >= PercentFrom ? percent.Value.ToString(CultureInfo.InvariantCulture) + "%" : null;

    /// The colour of the percent (D-597): white from 50 %, a soft violet from 75 %, full violet from
    /// 90 %, the line where the face gets tired and the folders and the frame of the environment
    /// turn violet too.
    public static PercentTone Tone(int? percent) =>
        percent >= TrayMood.TiredAt ? PercentTone.Strong : percent >= SoftFrom ? PercentTone.Soft : PercentTone.Plain;

    /// What fits on a chip of this width: the mark stays longer than the percent (D-595).
    public static (bool Mark, bool Percent) Fit(double room, double name, double mark, double percent)
    {
        var both = name + mark + percent;
        return both <= room ? (mark > 0, percent > 0) : (mark > 0 && name + mark <= room, false);
    }

    /// The widths of the chips of a pair as shares of the room: equal while each content fits in an
    /// equal share, as the mockup has them; otherwise each takes room by what it holds, so the sign
    /// of «Агенты» stays next to a short «Офис» (D-597).
    public static IReadOnlyList<double> Shares(double room, IReadOnlyList<double> needs)
    {
        var equal = needs.Count == 0 ? 0 : room / needs.Count;
        return needs.All(need => need <= equal) ? [.. needs.Select(_ => 1.0)] : [.. needs.Select(need => need / needs.Sum())];
    }

    /// The words after Aiko in the title bar: the branch, and the environment when the column is
    /// folded and the agents branch shows one.
    public static string Where(WindowBranch branch, bool folded, string environment) =>
        branch == WindowBranch.Office ? Strings.Office
        : folded && environment.Length > 0 ? Strings.BranchAgents + " · " + environment
        : Strings.BranchAgents;

    private static string Word(StateSign sign, int count)
    {
        var one = count == 1;
        var format = sign switch
        {
            StateSign.Stopped => one ? Strings.ChipStoppedOne : Strings.ChipStoppedMany,
            StateSign.AsksYou => one ? Strings.ChipAsksOne : Strings.ChipAsksMany,
            StateSign.YourTurn => one ? Strings.ChipFreeOne : Strings.ChipFreeMany,
            _ => one ? Strings.ChipWorkingOne : Strings.ChipWorkingMany,
        };
        return string.Format(CultureInfo.CurrentCulture, format, count);
    }
}

/// The colour of the limit on the chip of an environment: Ink, LimitSoft or LimitStrong.
public enum PercentTone
{
    Plain,
    Soft,
    Strong,
}
