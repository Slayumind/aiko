using System.IO;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// The Office of one environment for the window. It reads through OfficeDisk and makes every change
/// through the core, so the window keeps the same rules as the agent tools. While the Office is on
/// screen it watches the folder: a change the agent made in a session shows up at once. When the
/// Office closes, the watch goes with it (Aiko is not seen by the system when nothing changes).
sealed class OfficeStore : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private JsonFolderWatcher? _watcher;
    private OfficeBook? _copy;

    public OfficeStore(AikoEnvironment environment, Dispatcher dispatcher)
    {
        Environment = environment;
        Folder = environment.OfficeFolder ?? throw new ArgumentException("The environment has no Office folder.", nameof(environment));
        _dispatcher = dispatcher;
    }

    public AikoEnvironment Environment { get; }

    public string Folder { get; }

    /// The Office or its archive changed, by the window or by an agent. Raised on the window thread.
    public event Action? Changed;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public static DateTimeOffset Now => DateTimeOffset.Now;

    /// The Office as it is now, with focus on today. Read once per change.
    public OfficeBook Book => _copy ??= Read();

    public OfficeData Office => Book.Office;

    public OfficeArchive Archive => Book.Archive;

    /// Starts the watch of the folder. Call it when the Office comes on screen.
    public void Watch()
    {
        if (_watcher is not null)
        {
            return;
        }

        Directory.CreateDirectory(Folder);
        _watcher = new JsonFolderWatcher(Folder);
        _watcher.Written += (_, _) => _dispatcher.BeginInvoke(Reload);
        _watcher.Removed += _ => _dispatcher.BeginInvoke(Reload);
        _watcher.Start();
    }

    /// One change of the Office. A refusal changes nothing and is given back for the window to say;
    /// a file that is busy or has no rights is the refusal Busy.
    public OfficeResult Change(Func<OfficeData, OfficeResult> change)
    {
        var result = Guard(() => OfficeDisk.Change(Folder, Today, change));
        Reload();
        return result ?? OfficeResult.Refused(Office, OfficeRefusal.Busy);
    }

    /// One change that moves cards between the Office and its archive.
    public OfficeBookResult ChangeBook(Func<OfficeBook, OfficeBookResult> change)
    {
        var result = Guard(() => OfficeDisk.Change(Folder, Today, book =>
        {
            var changed = change(book);
            return (changed.Book, changed);
        }));
        Reload();
        return result ?? new OfficeBookResult(Book, OfficeRefusal.Busy);
    }

    public IReadOnlyList<OfficeBackup> Backups() => Guard(() => OfficeDisk.Backups(Folder)) ?? [];

    public void Restore(OfficeBackup backup)
    {
        Guard(() =>
        {
            OfficeDisk.Restore(Folder, backup, Today);
            return true;
        });
        Reload();
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
    }

    private void Reload()
    {
        _copy = null;
        Changed?.Invoke();
    }

    private OfficeBook Read() => Guard(() => OfficeDisk.Read(Folder, Today)) ?? new OfficeBook(OfficeData.Empty, OfficeArchive.Empty);

    /// A file that is busy or has no rights leaves the Office as it was, with a line in the log.
    private static T? Guard<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write($"office: {e.GetType().Name}");
            return default;
        }
    }
}
