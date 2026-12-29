using System.IO;
using System.Text;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The limits of the agents beside Claude Code (AIKO-716), read from the files they keep of their
/// sessions. Nothing watches the disk: the window asks to read when it opens and when a session of the
/// agent did something. Only the end of the newest files is read, off the window's thread, and only the
/// percents and the times are kept, in memory. What a record means is decided in CodexJournal.
sealed class AgentLimitsWatch(Dispatcher dispatcher)
{
    /// A limit belongs to the account, so the newest files say it all; a few of them, because a session
    /// and its subagents write side by side.
    private const int Files = 4;

    /// The records of a limit come with every answer: the last ones are in the end of the file.
    private const int Tail = 512 * 1024;

    private readonly Dictionary<string, LimitSnapshot> _known = [];
    private readonly Dictionary<string, DateTimeOffset> _ends = [];
    private readonly HashSet<string> _reading = [];
    private readonly HashSet<string> _again = [];

    /// Whether a session of an agent runs in the window of Aiko, by the environment and the agent; null while
    /// the window is closed.
    public Func<string, string, bool>? RunsHere { get; set; }

    /// Whether Claude Code works in an environment outside the window. Without it nobody can tell.
    public Func<AikoEnvironment, bool>? WorksOutside { get; set; }

    /// New numbers came. Raised on the window's thread.
    public event Action? Changed;

    /// What is known of every agent of an environment but Claude Code, whose limits come another way.
    public IEnumerable<AgentLimit> Of(AikoEnvironment environment) =>
        environment.AgentFolders
            .Where(folder => AgentCatalog.Find(folder.Key)?.Journal is not null)
            .Select(folder => new AgentLimit(folder.Key, _known.GetValueOrDefault(folder.Value) ?? LimitSnapshot.NoData(environment.Name)));

    /// Every agent of an environment with what is known of its limits and whether the person works with it
    /// now: Claude Code by its own snapshot, the agent of the environment first.
    public IReadOnlyList<AgentLimit> All(AikoEnvironment environment, LimitSnapshot? claude) =>
        [.. Of(environment).Prepend(new AgentLimit(AgentCatalog.ClaudeId, claude ?? LimitSnapshot.NoData(environment.Name)))
            .OrderByDescending(limit => limit.Agent == environment.DefaultAgent)
            .Select(limit => limit with { InUse = InUse(environment, limit.Agent) })];

    /// The hooks that tell of the sessions outside come with the persona (D-206).
    private bool InUse(AikoEnvironment environment, string agent) => AgentLimit.Works(
        agent,
        RunsHere?.Invoke(environment.Name, agent) == true,
        environment.Persona ? WorksOutside?.Invoke(environment) : null);

    /// When the last turn of a conversation ended on the limit; null when it did not, or is not known.
    public DateTimeOffset? EndOf(string conversation) => _ends.TryGetValue(conversation, out var end) ? end : null;

    /// Reads the files of the agents of this environment. A call during a reading reads once more after it.
    public void Read(AikoEnvironment environment)
    {
        foreach (var (id, account) in environment.AgentFolders)
        {
            if (AgentCatalog.Find(id)?.Journal is not { Format: CodexJournal.Format } journal)
            {
                continue;
            }

            if (!_reading.Add(account))
            {
                _again.Add(account);
                continue;
            }

            var before = _known.GetValueOrDefault(account) ?? LimitSnapshot.NoData(environment.Name);
            _ = Task.Run(() => Newest(Path.Combine(account, journal.Folder), before)).ContinueWith(
                read => dispatcher.BeginInvoke(() => Came(environment, account, read.Result.Limits, read.Result.Ends)), TaskScheduler.Default);
        }
    }

    private void Came(AikoEnvironment environment, string account, LimitSnapshot read, IReadOnlyDictionary<string, DateTimeOffset?> ends)
    {
        _reading.Remove(account);
        var changed = !_known.TryGetValue(account, out var before) || before != read;
        _known[account] = read;
        foreach (var (conversation, end) in ends)
        {
            changed |= EndOf(conversation) != end;
            if (end is { } at)
            {
                _ends[conversation] = at;
            }
            else
            {
                _ends.Remove(conversation);
            }
        }

        if (changed)
        {
            Changed?.Invoke();
        }

        if (_again.Remove(account))
        {
            Read(environment);
        }
    }

    /// The limits after the newest files, and of each of their conversations when its last turn ended
    /// on the limit.
    private static (LimitSnapshot Limits, Dictionary<string, DateTimeOffset?> Ends) Newest(string folder, LimitSnapshot before)
    {
        var known = before;
        var ends = new Dictionary<string, DateTimeOffset?>();
        try
        {
            var files = !Directory.Exists(folder) ? [] : new DirectoryInfo(folder).EnumerateFiles("*.jsonl", SearchOption.AllDirectories)
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Take(Files)
                .Reverse();
            foreach (var file in files)
            {
                var text = End(file.FullName);
                known = CodexJournal.Limits(text, known);
                if (CodexJournal.ConversationOf(file.Name) is { } conversation)
                {
                    ends[conversation] = CodexJournal.LimitEnd(text);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next thing a session does asks again.
        }

        return (known, ends);
    }

    private static string End(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        stream.Position = Math.Max(0, stream.Length - Tail);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
