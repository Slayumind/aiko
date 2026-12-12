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

    /// The texts of the files when the last change failed, by file name: the watch hears the
    /// window's own half write too, and only a write by someone else clears what the change said.
    private Dictionary<string, string?>? _failedWith;

    /// Someone else wrote the files after a change failed: the next clean read clears what it said.
    private bool _writtenSince;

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
    /// the Office as it was last read, and is tried again after the next change or the next write
    /// the watch hears, not on every look: an empty Office is never kept in place of one that
    /// could not be read.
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
    /// that goes through clears what that change said, and so does a clean read after someone else
    /// wrote the files.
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
        _watcher.Written += (name, text) => _dispatcher.BeginInvoke(() => Heard(name, text));
        _watcher.Removed += name => _dispatcher.BeginInvoke(() => Heard(name, null));
        _watcher.Start();
        KeepTexts();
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
        RememberFailure();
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

    /// The watch heard a file. A text other than the one the failed change left is a write by
    /// someone else (an agent, or the person in another window).
    internal void Heard(string name, string? text)
    {
        // The watch hears the own write too, and a file saved again with the same text: the
        // screens were drawn anew for nothing, and a row under the mouse blinked.
        if (text is not null && _texts.TryGetValue(name, out var seen) && seen == text)
        {
            return;
        }

        _texts[name] = text;
        if (_changeTrouble is not null && !(_failedWith?.TryGetValue(name, out var left) == true && left == text))
        {
            _writtenSince = true;
        }

        Reload();
    }

    /// Keeps the texts of the files as the failed change left them, or forgets them after a
    /// change that went through.
    private void RememberFailure()
    {
        _writtenSince = false;
        _failedWith = _changeTrouble is null ? null : new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            [OfficeFile.OfficeName] = JsonFolderWatcher.ReadText(OfficeFolders.OfficePath(ThisComputer.Platform, Folder)),
            [OfficeFile.ArchiveName] = JsonFolderWatcher.ReadText(OfficeFolders.ArchivePath(ThisComputer.Platform, Folder)),
        };
    }

    /// The texts of the files as the Office last saw them, to know a write that changes nothing.
    private readonly Dictionary<string, string?> _texts = new(StringComparer.OrdinalIgnoreCase);

    private void KeepTexts()
    {
        _texts[OfficeFile.OfficeName] = JsonFolderWatcher.ReadText(OfficeFolders.OfficePath(ThisComputer.Platform, Folder));
        _texts[OfficeFile.ArchiveName] = JsonFolderWatcher.ReadText(OfficeFolders.ArchivePath(ThisComputer.Platform, Folder));
    }

    private static OfficeBook Empty => new(OfficeData.Empty, OfficeArchive.Empty);

    private void Read()
    {
        // A failed read is fresh too: the next change or write the watch hears reads again.
        var book = OfficeDisk.TryRead(Folder, Today, out _readTrouble);
        _fresh = true;
        if (book is null)
        {
            Log.Write("office: could not read");
            return;
        }

        _copy = book;
        if (_writtenSince && _readTrouble is null)
        {
            _changeTrouble = null;
            _failedWith = null;
            _writtenSince = false;
        }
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

        RememberFailure();
        KeepTexts();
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
