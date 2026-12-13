using System.IO;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Guard;

namespace Aiko.App;

/// The questions of the guard that wait for the owner (D-594): one file per question, written by the
/// hook in the bridge and taken away by it when the answer came or the time ran out. A session may
/// wait on several at once (its subagents); the window shows the oldest and answers by a file beside
/// it. No timers here: the file system says when a question came or went.
sealed class GuardAsks : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly JsonFolderWatcher _watcher;
    private readonly Dictionary<string, List<GuardAsk>> _asks = new(StringComparer.Ordinal);

    public GuardAsks(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _watcher = new JsonFolderWatcher(ThisComputer.Folders.PermissionsFolder);

        // A window that starts has new sessions: what was allowed for the old ones asks again (D-598),
        // and a question whose hook was stopped goes.
        ForgetLeftovers();
        foreach (var (name, text) in _watcher.AtStart)
        {
            Take(name, text);
        }

        _watcher.Written += (name, text) => _dispatcher.BeginInvoke(() =>
        {
            if (Take(name, text))
            {
                Changed?.Invoke();
            }
        });
        _watcher.Removed += name => _dispatcher.BeginInvoke(() =>
        {
            if (GuardAsk.OfAskFile(name) is { } file && Drop(file.Session, file.Id))
            {
                Changed?.Invoke();
            }
        });
        _watcher.Start();
    }

    /// A question came or went. Raised on the window's thread.
    public event Action? Changed;

    /// The oldest question a session waits on, or null.
    public GuardAsk? Of(string session) => _asks.GetValueOrDefault(session)?.MinBy(ask => ask.AskedAt);

    /// The owner's answer: the hook reads it and lets the command run once, or refuses it. For the
    /// session (Ctrl+Y, D-598) the kind of the command is written for the session first, so the
    /// next command of that kind runs without a question.
    public void Answer(string session, bool allow, bool forSession = false)
    {
        if (Of(session) is not { } ask || GuardAsk.AnswerFile(session, ask.Id) is not { } file)
        {
            return;
        }

        try
        {
            if (allow && forSession && GuardAsk.AllowFile(session) is { } allowFile)
            {
                var path = Path.Combine(_watcher.Folder, allowFile);
                var allowed = GuardAllowance.FromJson(File.Exists(path) ? JsonFolderWatcher.ReadText(path) : null);
                AtomicFile.Replace(path, allowed.With(ask.Kind).ToJson());
            }

            AtomicFile.Replace(Path.Combine(_watcher.Folder, file), new GuardAnswer(ask.Id, allow, DateTimeOffset.Now.ToUnixTimeMilliseconds(), allow && forSession).ToJson());
            Drop(session, ask.Id);
            Changed?.Invoke();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The question stays: the owner can answer again, and without an answer it expires.
        }
    }

    /// A session closed: what was allowed for it goes with it (D-598).
    public void Forget(string session)
    {
        if (GuardAsk.AllowFile(session) is { } file)
        {
            Delete(Path.Combine(_watcher.Folder, file));
        }
    }

    private void ForgetLeftovers()
    {
        if (!Directory.Exists(_watcher.Folder))
        {
            return;
        }

        var now = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        foreach (var file in Directory.GetFiles(_watcher.Folder, "*.json"))
        {
            if (GuardAsk.IsLeftover(Path.GetFileName(file), JsonFolderWatcher.ReadText(file), now))
            {
                Delete(file);
            }
        }
    }

    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A file that stays allows only for a session id that is not given again.
        }
    }

    public void Dispose() => _watcher.Dispose();

    private bool Take(string name, string text)
    {
        if (GuardAsk.OfAskFile(name) is not { } file || GuardAsk.FromJson(text) is not { } ask || ask.Id != file.Id
            || ask.Expired(DateTimeOffset.Now.ToUnixTimeMilliseconds()))
        {
            return false;
        }

        var waiting = _asks.TryGetValue(file.Session, out var list) ? list : _asks[file.Session] = [];
        waiting.RemoveAll(other => other.Id == ask.Id);
        waiting.Add(ask);
        return true;
    }

    private bool Drop(string session, string id)
    {
        if (!_asks.TryGetValue(session, out var waiting) || waiting.RemoveAll(ask => ask.Id == id) == 0)
        {
            return false;
        }

        if (waiting.Count == 0)
        {
            _asks.Remove(session);
        }

        return true;
    }

    /// The branch of the repository the folder is in, read from its HEAD; null outside one.
    public static string? BranchOf(string folder)
    {
        try
        {
            for (var dir = new DirectoryInfo(folder); dir is not null; dir = dir.Parent)
            {
                var git = Path.Combine(dir.FullName, ".git");
                if (Directory.Exists(git))
                {
                    return GuardWords.Branch(JsonFolderWatcher.ReadText(Path.Combine(git, "HEAD")));
                }

                // A worktree: .git is a file that names the folder of its HEAD.
                if (File.Exists(git) && JsonFolderWatcher.ReadText(git) is { } link && link.StartsWith("gitdir:", StringComparison.Ordinal))
                {
                    return GuardWords.Branch(JsonFolderWatcher.ReadText(Path.Combine(Path.GetFullPath(link[7..].Trim(), dir.FullName), "HEAD")));
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        {
            return null;
        }

        return null;
    }
}
