using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The review of the hooks of Aiko in an agent that asks for it (D-649). Aiko does not read the files
/// of the agent: the first hook that comes from a session says that the person let them run, and the
/// list of sessions keeps that for the folder of the account.
sealed partial class TerminalHost
{
    /// Where the review stands in each running session, and the folder and text it is about.
    private readonly Dictionary<string, HooksAsk> _hooksAsk = [];
    private readonly Dictionary<string, (string Folder, string Text)> _hooksText = [];

    /// A session starts: it asks when hooks with this text never ran in this folder.
    private void AskHooks(string id, string folder, string text)
    {
        _hooksText[id] = (folder, text);
        _hooksAsk[id] = _sessions.AsksHooks(folder, text) ? HooksAsk.Asking : HooksAsk.None;
    }

    /// A hook came, so every session of that folder has nothing left to ask.
    private void HooksRan(string id)
    {
        if (!_hooksText.TryGetValue(id, out var about))
        {
            return;
        }

        var ran = _sessions.HooksRan(about.Folder, about.Text);
        if (!ReferenceEquals(ran, _sessions))
        {
            _sessions = ran;
            Save();
        }

        foreach (var other in _hooksText.Where(one => one.Value == about).Select(one => one.Key).ToList())
        {
            _hooksAsk[other] = HooksAsk.None;
        }
    }

    /// The strip waits for the agent to draw itself: before that there is nothing to answer about.
    private void ShowHooksAsk()
    {
        var session = _model.Session(_sessions);
        var ask = session is not null && OpenTerminal() is { Drawn: true } ? _hooksAsk.GetValueOrDefault(session.Id) : HooksAsk.None;
        _panel.ShowHooks(session?.Id, ask, session is null ? "" : AgentOf(session).Name);
    }

    private void HooksAnswered(bool show)
    {
        if (_model.Session(_sessions) is not { } session)
        {
            return;
        }

        _hooksAsk[session.Id] = show ? HooksAsk.Opened : HooksAsk.Later;
        if (show && OpenTerminal() is { } terminal)
        {
            terminal.Type(HooksWords.Command);
        }

        Draw();
        FocusOpenTerminal();
    }
}
