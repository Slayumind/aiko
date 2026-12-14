using System.Collections.Concurrent;
using System.Windows.Threading;

namespace Aiko.App;

/// What is read from folders on a thread of its own, kept by its key while the window lives. A
/// reading older than FreshFor is given once more while a new one is made, so what changes in the
/// folders meanwhile comes in too.
sealed class FolderCache<T>(Func<string, T> read)
    where T : class
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromSeconds(30);

    private sealed record Reading(Lazy<Task<T>> Value, DateTime Made);

    private readonly ConcurrentDictionary<string, Reading> _readings = new(StringComparer.OrdinalIgnoreCase);

    /// The reading if it is ready, or null; ready is called on the window's thread once it is.
    public T? Get(string key, Action ready)
    {
        var reading = _readings.GetOrAdd(key, Start);
        var task = reading.Value.Value;
        if (task.IsCompletedSuccessfully)
        {
            if (DateTime.UtcNow - reading.Made > FreshFor)
            {
                var fresh = Start(key);
                if (_readings.TryUpdate(key, fresh, reading))
                {
                    _ = fresh.Value.Value;
                }
            }

            return task.Result;
        }

        var window = Dispatcher.CurrentDispatcher;
        // A reading that failed calls nobody: ready asks again, and would go round for ever.
        task.ContinueWith(_ => window.BeginInvoke(ready), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        return null;
    }

    private Reading Start(string key) => new(new Lazy<Task<T>>(() => Task.Run(() => read(key))), DateTime.UtcNow);
}
