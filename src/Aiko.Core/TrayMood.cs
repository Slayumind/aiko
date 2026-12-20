namespace Aiko.Core;

/// Aiko's faces, the same seven in every style (D-199, D-215).
public enum AikoFace
{
    Fresh,
    Tired,
    Asleep,
    Working,
    Waiting,
    Done,
    Error,
}

/// A face on the icon and when it came.
public sealed record FaceMoment(AikoFace Face, DateTimeOffset Since);

/// Which face an event brings and how long it stays (D-199, D-211). The face is a moment, not a
/// state: it replaces the rings for two seconds after an event and goes. Nothing is shown and no
/// timer runs while nothing happens.
public static class TrayMood
{
    public static readonly TimeSpan ShowFor = TimeSpan.FromSeconds(2);

    public const int TiredAt = 90;
    public const int AsleepAt = 100;

    /// A file seen for the first time with an older event in it is history, for example a session
    /// file read when Aiko starts. History brings no face.
    public static readonly TimeSpan NewEventWithin = TimeSpan.FromSeconds(30);

    /// The face for a change in one session's file. Null when the activity did not change: a new
    /// tool call in a working session is not a new moment.
    public static AikoFace? ForActivity(ActivityRecord? before, ActivityRecord after, DateTimeOffset now)
    {
        if (before?.Activity == after.Activity || now - after.At > NewEventWithin)
        {
            return null;
        }

        return after.Activity switch
        {
            SessionActivity.Working => AikoFace.Working,
            SessionActivity.Waiting => AikoFace.Waiting,
            SessionActivity.Done => AikoFace.Done,
            SessionActivity.Error => AikoFace.Error,
            SessionActivity.OutOfLimit => AikoFace.Asleep,
            _ => null,
        };
    }

    /// The face for a limit crossing a line. Null for the first number Aiko sees: that is where the
    /// limit already was, not a change.
    public static AikoFace? ForLimit(int? before, int? after)
    {
        if (before is not { } was || after is not { } now)
        {
            return null;
        }

        if (was < AsleepAt && now >= AsleepAt)
        {
            return AikoFace.Asleep;
        }

        if (was < TiredAt && now >= TiredAt)
        {
            return AikoFace.Tired;
        }

        // The window turned over: rested again.
        return was >= TiredAt && now < TiredAt ? AikoFace.Fresh : null;
    }

    /// How full the freest environment is, by the room of each (LimitBadge.Room): Aiko is tired only
    /// when no environment has room left (D-623). An environment without numbers counts as one with
    /// room; null when nothing is known anywhere. Rows: spec/cases/agent-limits, "room".
    public static int? Room(IReadOnlyList<int?> rooms) =>
        rooms.Any(room => room is not null) ? rooms.Min(room => room ?? 0) : null;

    /// What is on the icon after an event. A face that asks for the person, or says something went
    /// wrong, is not pushed away by a calmer one that comes a moment later.
    public static FaceMoment Next(FaceMoment? showing, AikoFace incoming, DateTimeOffset now) =>
        showing is null || IsOver(showing, now) || Importance(incoming) >= Importance(showing.Face)
            ? new FaceMoment(incoming, now)
            : showing;

    public static bool IsOver(FaceMoment moment, DateTimeOffset now) => now - moment.Since >= ShowFor;

    /// Faces come only from environments where the persona is on (D-199).
    public static bool HasFace(EnvironmentSettings environments) => environments.Environments.Any(e => e.Persona);

    /// The one order of the faces for the tray and the Agents chip (D-584, D-595): stopped, asks,
    /// free, then the limit, asleep before tired, then working, then fresh.
    public static int Importance(AikoFace face) => face switch
    {
        AikoFace.Error => 6,
        AikoFace.Waiting => 5,
        AikoFace.Done => 4,
        AikoFace.Asleep => 3,
        AikoFace.Tired => 2,
        AikoFace.Working => 1,
        _ => 0,
    };
}
