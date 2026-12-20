using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// Turns session and limit changes into a face for two seconds (D-199, D-211). What face and for how
/// long is decided in Aiko.Core.TrayMood; this class only listens and keeps the one short timer.
///
/// With the persona off everywhere nothing is watched at all, and the timer only runs while a face
/// is showing.
sealed class TrayMoodPlayer : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private int? _room;

    private ActivityWatcher? _activity;
    private HashSet<string> _talking = new(StringComparer.OrdinalIgnoreCase);
    private FaceMoment? _showing;

    public TrayMoodPlayer(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        // The face needs a moment to arrive; the two seconds count from when it is there.
        _timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher) { Interval = TrayMood.ShowFor + TrayFaceMotion.Arrival };
        _timer.Tick += (_, _) => Hide();
    }

    /// The face to draw, or null for the rings. Raised on the dispatcher thread.
    public event Action<AikoFace?>? FaceChanged;

    /// Called at startup and after every settings change.
    public void Follow(EnvironmentSettings environments)
    {
        _talking = environments.Environments
            .Where(e => e.Persona)
            .SelectMany(e => e.ConfigDirectories.Select(SnapshotName.For).Append(e.Name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (TrayMood.HasFace(environments) && _activity is null)
        {
            _activity = new ActivityWatcher();
            _activity.Changed += OnActivity;
        }
        else if (!TrayMood.HasFace(environments) && _activity is not null)
        {
            _activity.Changed -= OnActivity;
            _activity.Dispose();
            _activity = null;
            _room = null;
            Hide();
        }
    }

    /// Called with the limits of the agents of every environment, whenever a number changes. Aiko gets
    /// tired only when no environment where she talks has an agent with room left.
    public void OnLimits(IEnumerable<(string Environment, IReadOnlyList<AgentLimit> Agents)> environments)
    {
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
            Show(face);
        }
    }

    private void OnActivity(ActivityRecord? before, ActivityRecord after) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_talking.Contains(after.Environment) && TrayMood.ForActivity(before, after, DateTimeOffset.Now) is { } face)
            {
                Show(face);
            }
        });

    private void Show(AikoFace face)
    {
        var now = DateTimeOffset.Now;
        var next = TrayMood.Next(_showing, face, now);
        if (next == _showing)
        {
            return;
        }

        var changed = next.Face != _showing?.Face;
        _showing = next;

        // Restarted, so a new face gets its full two seconds.
        _timer.Stop();
        _timer.Start();

        if (changed)
        {
            Log.Write($"face: {face}");
            FaceChanged?.Invoke(face);
        }
    }

    private void Hide()
    {
        _timer.Stop();
        if (_showing is null)
        {
            return;
        }

        _showing = null;
        FaceChanged?.Invoke(null);
    }

    public void Dispose()
    {
        _timer.Stop();
        if (_activity is not null)
        {
            _activity.Changed -= OnActivity;
            _activity.Dispose();
        }
    }
}
