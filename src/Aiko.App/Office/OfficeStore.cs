using System.IO;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Shared;

namespace Aiko.App;

/// The Office of one environment for the window. It reads through OfficeDisk and makes every change
/// through the core, so the window keeps the same rules as the agent tools. While the Office is on
/// screen it watches the folder: a change the agent made in a session shows up at once. When the
/// Office closes, the watch goes with it (Aiko is not seen by the system when nothing changes).
sealed class OfficeStore : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private JsonFolderWatcher? _watcher;

    /// The Office as it was last read, and whether that read is still the one on the disk.
    private OfficeBook? _copy;
    private bool _fresh;
    private string? _readTrouble;
    private string? _changeTrouble;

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

    /// The Office as it is now, with focus on today. Read once per change. A read that fails keeps
    /// the Office as it was last read and is tried again on the next look: an empty Office is never
    /// kept in place of one that could not be read.
    public OfficeBook Book
    {
        get
        {
            if (!_fresh)
            {
                Read();
            }

            return _copy ?? Empty;
        }
    }

    public OfficeData Office => Book.Office;

    public OfficeArchive Archive => Book.Archive;

    /// What went wrong with the files, in words for the screen, or null when all is well: a file
    /// that could not be read, a spoiled file, or the last change that was not written. A change
    /// that goes through clears what that change said.
    public string? Trouble
    {
        get
        {
            _ = Book;
            return _changeTrouble ?? _readTrouble;
        }
    }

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

    /// One change of the Office. A refusal changes nothing and is given back for the window to say.
    /// A file that is busy, has no rights or is spoiled is the refusal Busy, and Trouble says which.
    public OfficeResult Change(Func<OfficeData, OfficeResult> change) =>
        Write(book =>
        {
            var result = change(book.Office);
            return (book with { Office = result.Office }, result);
        }) ?? OfficeResult.Refused(Office, OfficeRefusal.Busy);

    /// One change that moves cards between the Office and its archive.
    public OfficeBookResult ChangeBook(Func<OfficeBook, OfficeBookResult> change) =>
        Write(book =>
        {
            var changed = change(book);
            return (changed.Book, changed);
        }) ?? new OfficeBookResult(Book, OfficeRefusal.Busy);

    public IReadOnlyList<OfficeBackup> Backups() => Guard(() => OfficeDisk.Backups(Folder)) ?? [];

    /// Brings the Office back from a copy. False when the files could not be written; Trouble says so.
    public bool Restore(OfficeBackup backup)
    {
        var done = Guard(() =>
        {
            OfficeDisk.Restore(Folder, backup, Today);
            return true;
        });
        _changeTrouble = done ? null : Strings.OfficeBusy;
        Reload();
        return done;
    }

    public void Dispose()
    {
        _watcher?.Dispose();
        _watcher = null;
    }

    private void Reload()
    {
        _fresh = false;
        Changed?.Invoke();
    }

    private static OfficeBook Empty => new(OfficeData.Empty, OfficeArchive.Empty);

    private void Read()
    {
        var book = OfficeDisk.TryRead(Folder, Today, out _readTrouble);
        if (book is null)
        {
            Log.Write("office: could not read");
            return;
        }

        _copy = book;
        _fresh = true;
    }

    /// One change under the gate of the Office (OfficeDisk.TryChange). Null when it was not made.
    private T? Write<T>(Func<OfficeBook, (OfficeBook Book, T Result)> change)
        where T : class
    {
        var result = OfficeDisk.TryChange(Folder, Today, change, out _changeTrouble);
        if (_changeTrouble is not null)
        {
            Log.Write("office: a change was not made");
        }

        Reload();
        return result;
    }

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
