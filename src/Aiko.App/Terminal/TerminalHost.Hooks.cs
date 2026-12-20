using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The review of the hooks of Aiko in an agent that asks for it (D-649). Aiko does not read the files
/// of the agent: the agent says itself whether the person let them run (AgentHooks), and so does the
/// first hook that comes from a session. The list of sessions keeps that for the folder of the account.
sealed partial class TerminalHost
{
    /// The hooks stay quiet this long after the last key before the agent is asked again.
    private static readonly TimeSpan AfterKeys = TimeSpan.FromSeconds(1);

    /// Where the review stands in each running session, and the folder and text it is about.
    private readonly Dictionary<string, HooksAsk> _hooksAsk = [];
    private readonly Dictionary<string, (string Folder, string Text)> _hooksText = [];

    /// How to ask the agent of a session, and the number of the last question.
    private readonly Dictionary<string, Func<Task<bool>>> _hooksTrusted = [];
    private readonly Dictionary<string, int> _hooksAsked = [];

    /// A session starts. With hooks that never ran in this folder the agent is asked first, so a
    /// person who let them run sees no strip.
    private void AskHooks(string id, string folder, string text, Func<Task<bool>> trusted)
    {
        _hooksText[id] = (folder, text);
        _hooksTrusted[id] = trusted;
        _hooksAsk[id] = HooksAsk.None;
        if (_sessions.AsksHooks(folder, text))
        {
            _ = CheckHooks(id, TimeSpan.Zero, orAsk: true);
        }
    }

    /// The person may have let the hooks run in the agent just now: the strip goes without a message.
    private void HooksMayBeTrusted(string id)
    {
        if (_hooksAsk.GetValueOrDefault(id) is HooksAsk.Asking or HooksAsk.Opened)
        {
            _ = CheckHooks(id, AfterKeys, orAsk: false);
        }
    }

    private async Task CheckHooks(string id, TimeSpan wait, bool orAsk)
    {
        var number = _hooksAsked[id] = _hooksAsked.GetValueOrDefault(id) + 1;
        await Task.Delay(wait);
        if (_hooksAsked[id] != number || !_hooksTrusted.TryGetValue(id, out var trusted))
        {
            return;
        }

        var about = _hooksText[id];
        var yes = await trusted();
        if (_quitting || !_terminals.ContainsKey(id) || _hooksText[id] != about || !_sessions.AsksHooks(about.Folder, about.Text))
        {
            return;
        }

        if (yes)
        {
            HooksRan(id);
        }
        else if (orAsk)
        {
            _hooksAsk[id] = HooksAsk.Asking;
        }
        else
        {
            return;
        }

        Draw();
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
