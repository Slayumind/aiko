using Aiko.Core.Terminal;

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

/// The face to draw now. IsMoment: an event brought it, and it goes after TrayMood.ShowFor; otherwise it
/// is the face at rest.
public readonly record struct FaceNow(AikoFace Face, bool IsMoment);

/// A face on the icon and when it came.
public sealed record FaceMoment(AikoFace Face, DateTimeOffset Since);

/// Which face Aiko has at rest (D-673), and which one an event brings and for how long (D-199, D-211).
/// An event is a moment, not a state: its face stays for two seconds, then she rests again. No timer
/// runs while nothing happens.
public static class TrayMood
{
    public static readonly TimeSpan ShowFor = TimeSpan.FromSeconds(2);

    public const int TiredAt = 90;
    public const int AsleepAt = 100;

    private static readonly TimeSpan LookAgainWithin = TimeSpan.FromMinutes(10);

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

    /// The face while nothing happens (D-673). fullest: the limit of each environment closest to its end, of
    /// the agents in use (LimitBadge.Nearest, D-675); she is tired as soon as one of them takes a colour,
    /// yellow at 75 %. rooms: as in Room, of every agent; with no agent left to work she sleeps. Without a
    /// persona anywhere she is calm. Rows: spec/cases/tray-mood, "rest".
    public static AikoFace Rest(IReadOnlyList<int?> fullest, IReadOnlyList<int?> rooms, bool persona) =>
        !persona ? AikoFace.Fresh
        : Room(rooms) >= AsleepAt ? AikoFace.Asleep
        : BranchChips.Tone(fullest.Max()) != LimitStep.Plain ? AikoFace.Tired
        : AikoFace.Fresh;

    /// How long Aiko waits before she looks at the limits again by herself: a limit turns over with nobody
    /// at work, and no new number comes to say it. The face and the percent on the button both follow, so it
    /// does not ask for a persona. nextReset: LimitSnapshot.NextReset; null is never. A second after it, and
    /// never longer than ten minutes: a computer that slept did not count the time. Rows:
    /// spec/cases/tray-mood, "lookAgain".
    public static TimeSpan? LookAgainIn(DateTimeOffset? nextReset, DateTimeOffset now) =>
        nextReset is not { } at ? null
        : TimeSpan.FromSeconds(Math.Min((at - now).TotalSeconds + 1, LookAgainWithin.TotalSeconds));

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
