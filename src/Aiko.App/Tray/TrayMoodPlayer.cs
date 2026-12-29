using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The face Aiko has now: the one at rest, which follows the limits (D-673), and for two seconds after an
/// event the one of the event (D-199, D-211). Which face and for how long is decided in
/// Aiko.Core.TrayMood; this class only listens and keeps two short timers: one runs while the face of an
/// event stays, the other only while a limit that is shown somewhere is still to turn over.
///
/// With the persona off everywhere no session is watched, and she is calm.
sealed class TrayMoodPlayer : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _look;
    private int? _room;

    private ActivityWatcher? _activity;
    private HashSet<string> _talking = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<(string Environment, IReadOnlyList<AgentLimit> Agents)> _limits = [];
    private AikoFace _rest = AikoFace.Fresh;
    private FaceMoment? _showing;

    public TrayMoodPlayer(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        // The face needs a moment to arrive; the two seconds count from when it is there.
        _timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher) { Interval = TrayMood.ShowFor + Motion.Screen.TimeSpan };
        _timer.Tick += (_, _) => EndMoment();
        _look = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
        _look.Tick += (_, _) => LimitsDue?.Invoke();
    }

    /// The face to draw changed. Raised on the dispatcher thread.
    public event Action<FaceNow>? FaceChanged;

    /// The limits are to be shown again with no new number to say so: one may have turned over, or a session
    /// of Claude Code outside the window came or went.
    public event Action? LimitsDue;

    /// Whether Claude Code works in this environment outside the window of Aiko (D-675).
    public bool WorksOutside(AikoEnvironment environment) =>
        _activity?.AnyOutside(Names(environment).ToHashSet(StringComparer.OrdinalIgnoreCase)) == true;

    /// The names of an environment in the files of its sessions.
    private static IEnumerable<string> Names(AikoEnvironment environment) =>
        environment.ConfigDirectories.Select(SnapshotName.For).Append(environment.Name);

    private FaceNow Now => _showing is { } moment ? new FaceNow(moment.Face, IsMoment: true) : new FaceNow(_rest, IsMoment: false);

    /// Called at startup and after every settings change.
    public void Follow(EnvironmentSettings environments)
    {
        _talking = environments.Environments
            .Where(e => e.Persona)
            .SelectMany(Names)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (TrayMood.HasFace(environments) && _activity is null)
        {
            _activity = new ActivityWatcher();
            _activity.Changed += OnActivity;
            _activity.OutsideEnded += OnOutsideEnded;
        }
        else if (!TrayMood.HasFace(environments) && _activity is not null)
        {
            StopWatching(_activity);
            _activity = null;
            _room = null;
            EndMoment();
        }

        Rest();
    }

    /// Called with the limits of the agents of every environment, whenever a number changes. A limit brings
    /// a face of its own only when no environment where she talks has an agent with room left.
    public void OnLimits(IReadOnlyList<(string Environment, IReadOnlyList<AgentLimit> Agents)> environments)
    {
        _limits = environments;
        Rest();
        if (_activity is null)
        {
            return;
        }

        var now = DateTimeOffset.Now;
        var room = TrayMood.Room([.. environments.Where(one => _talking.Contains(one.Environment)).Select(one => LimitBadge.Room(one.Agents, now))]);
        var before = _room;
        _room = room;
        if (TrayMood.ForLimit(before, room) is { } face)
        {
            // Rested again is how she is now: another limit may still keep her tired.
            Show(face == AikoFace.Fresh ? _rest : face);
        }
    }

    /// The face at rest, by the limits known last.
    private void Rest()
    {
        var now = DateTimeOffset.Now;
        Tell(() => _rest = TrayMood.Rest(
            [.. _limits.Select(one => LimitBadge.Nearest(one.Agents, now)?.Percent)],
            [.. _limits.Select(one => LimitBadge.Room(one.Agents, now))],
            persona: _activity is not null));

        _look.Stop();
        var reset = _limits.SelectMany(one => one.Agents).Select(agent => agent.Snapshot.NextReset(now)).Min();
        if (TrayMood.LookAgainIn(reset, now) is { } wait)
        {
            _look.Interval = wait;
            _look.Start();
        }
    }

    private void OnActivity(ActivityRecord? before, ActivityRecord after) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_talking.Contains(after.Environment) && TrayMood.ForActivity(before, after, DateTimeOffset.Now) is { } face)
            {
                Show(face);
            }

            if (after.Outside && before?.Outside != true)
            {
                LimitsDue?.Invoke();
            }
        });

    private void OnOutsideEnded() => _dispatcher.BeginInvoke(() => LimitsDue?.Invoke());

    private void StopWatching(ActivityWatcher activity)
    {
        activity.Changed -= OnActivity;
        activity.OutsideEnded -= OnOutsideEnded;
        activity.Dispose();
    }

    private void Show(AikoFace face)
    {
        var next = TrayMood.Next(_showing, face, DateTimeOffset.Now);
        if (next == _showing)
        {
            return;
        }

        // Restarted, so a new face gets its full two seconds.
        _timer.Stop();
        _timer.Start();
        Tell(() => _showing = next);
    }

    private void EndMoment()
    {
        _timer.Stop();
        Tell(() => _showing = null);
    }

    private void Tell(Action change)
    {
        var before = Now;
        change();
        if (Now != before)
        {
            Log.Write($"face: {Now.Face}{(Now.IsMoment ? "" : ", at rest")}");
            FaceChanged?.Invoke(Now);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _look.Stop();
        if (_activity is not null)
        {
            StopWatching(_activity);
        }
    }
}
