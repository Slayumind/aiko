namespace Aiko.Core.Terminal;

/// The files each session read or changed since Aiko started, from the events of its hook. Voice
/// input tells their names to the recogniser (VoiceHint). Kept in memory only.
public sealed class SessionFiles
{
    /// The hint holds about twenty names; the older ones would never reach it.
    private const int Kept = 60;

    private readonly Dictionary<string, List<FileTouch>> _touches = [];

    public void Add(string session, TerminalEvent happened)
    {
        if (FileTouch.From(happened) is not { } touch)
        {
            return;
        }

        if (!_touches.TryGetValue(session, out var known))
        {
            _touches[session] = known = [];
        }

        known.Add(touch);
        if (known.Count > Kept)
        {
            known.RemoveAt(0);
        }
    }

    /// The newest first, each once.
    public IReadOnlyList<string> Of(string session) => _touches.TryGetValue(session, out var known) ? VoiceHint.Files(known) : [];

    public void Forget(string session) => _touches.Remove(session);
}
