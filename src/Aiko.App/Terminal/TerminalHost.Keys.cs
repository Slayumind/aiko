using System.Diagnostics;
using System.IO;
using System.Windows;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The keys of the window: the core's table says what a key does (TerminalKeys), this part does it.
sealed partial class TerminalHost
{
    /// Ctrl and the key, with Shift or without (D-353). What a key does is the core's table
    /// (TerminalKeys); here it is done. False leaves the key to the program.
    private bool KeyPressed(System.Windows.Input.Key key, bool shift, bool inTerminal)
    {
        // Taking the selection clears it in the control, so it is taken once, only for C, and the
        // same text is copied. Taken for every key, Ctrl alone wiped it before C came.
        var name = KeyName(key);
        var copies = key == InputKeys.KeyOfAction(Aiko.Core.Series.InputAction.CopySelection);
        var selected = copies && (inTerminal || shift) && !SettingsOpen ? OpenTerminal()?.TakeSelectedText() : null;
        var state = new TerminalKeyState(
            SettingsOpen,
            _model.Session(_sessions)?.Kind == SessionKind.Agent,
            inTerminal,
            inTerminal && selected is not null,
            _officeScene is not null,
            FullScreen: OpenTerminal()?.FullScreen == true);

        switch (TerminalKeys.For(name, shift, state))
        {
            case TerminalKeyAction.ToggleSettings:
                if (SettingsOpen)
                {
                    CloseSettings();
                }
                else
                {
                    OpenSettings();
                }

                return true;
            case TerminalKeyAction.Compose:
                _panel.Editor.Compose();
                return true;
            case TerminalKeyAction.Paste:
                if (OpenTerminal() is { } pasteInto && _model.Session(_sessions) is { } pasted)
                {
                    _ = WriteInTurn(pasteInto, TerminalPaste.FromClipboard(ThisComputer.Folders.PicturesFolder(pasted.Id)));
                }

                return true;
            case TerminalKeyAction.Copy:
                if (selected is not null)
                {
                    CopyText(selected);
                }

                return true;
            case TerminalKeyAction.ZoomIn:
                Zoom(WindowZoom.Larger);
                return true;
            case TerminalKeyAction.ZoomOut:
                Zoom(WindowZoom.Smaller);
                return true;
            case TerminalKeyAction.ZoomReset:
                Zoom(_ => WindowZoom.Default);
                return true;
            case TerminalKeyAction.NewSession:
                PickFolderQuickly();
                return true;
            case TerminalKeyAction.Palette:
                Search();
                return true;
            case TerminalKeyAction.Find:
                return OpenTerminal()?.OpenFind() == true;
            case TerminalKeyAction.NextSession:
                GoRound(1);
                return true;
            case TerminalKeyAction.PreviousSession:
                GoRound(-1);
                return true;
            case TerminalKeyAction.Voice:
                _panel.Editor.PressVoice();
                return true;
            case TerminalKeyAction.ToggleList:
                ToggleList();
                return true;
            case TerminalKeyAction.CloseSession:
                _panel.AskClose();
                return true;
            case TerminalKeyAction.Agents:
                ToBranch(WindowBranch.Agents);
                return true;
            case TerminalKeyAction.Office:
                ToBranch(WindowBranch.Office);
                return true;
            default:
                return false;
        }
    }

    /// A key without Ctrl that the window takes before the program: F2 (D-557), unless the program needs it.
    private bool PlainKeyPressed(System.Windows.Input.Key key, bool inTerminal)
    {
        var session = _model.Session(_sessions);
        var agents = session?.Kind == SessionKind.Agent && AgentOf(session).OwnKeys.Contains(key.ToString());
        var state = new TerminalKeyState(
            SettingsOpen || _officeScene is not null, session?.Kind == SessionKind.Agent, inTerminal, false, AgentsKey: agents, FullScreen: OpenTerminal()?.FullScreen == true);
        if (TerminalKeys.Plain(key.ToString(), state) != TerminalKeyAction.Rename)
        {
            return false;
        }

        _panel.StartRename();
        return true;
    }

    /// A dictation that goes on is stopped with its key also while a question is open; a new one waits.
    private bool StopVoice(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers)
    {
        if (!_voice.Listens || InputKeys.NameOf(key, modifiers) != Aiko.Core.Series.InputMap.Key(Aiko.Core.Series.InputAction.Dictate))
        {
            return false;
        }

        _panel.Editor.PressVoice();
        return true;
    }

    /// One search for the key, its pair and the button of the title bar (D-574): in the Office it
    /// looks through everything, from a session it starts on the conversations. The button once
    /// opened the search of everything while its key opened the conversations.
    private void Search()
    {
        if (_officeScene is not null)
        {
            OpenSearch();
        }
        else
        {
            OpenConversationSearch();
        }
    }

    /// A pair of the keys line or of the input was clicked: the same as its key (D-557).
    private void KeyPairPressed(SessionKeyAction action)
    {
        switch (action)
        {
            case SessionKeyAction.ToggleList:
                ToggleList();
                break;
            case SessionKeyAction.Find:
                Search();
                break;
            case SessionKeyAction.Rename:
                _panel.StartRename();
                break;
            case SessionKeyAction.Voice:
                _panel.Editor.PressVoice();
                break;
            case SessionKeyAction.Compose:
                _panel.Editor.Compose();
                break;
            case SessionKeyAction.AskCommand:
                _panel.Editor.Begin("# ");
                break;
            case SessionKeyAction.FindInOutput:
                OpenTerminal()?.OpenFind();
                break;
        }
    }

    /// Ctrl+B: the left column folds away or comes back, on every screen of both branches (D-558,
    /// D-595). A narrow window folds it by itself, and there Ctrl+B opens it for a while.
    private void ToggleList()
    {
        if (SettingsOpen || _panel.ToggleColumnWhenNarrow())
        {
            return;
        }

        Change(_model.ToggledList());
        _officeScene?.KeysChanged();
        if (_officeScene is null)
        {
            _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    /// The name of a WPF key in the table of the core.
    private static string KeyName(System.Windows.Input.Key key) => InputKeys.WindowName(key);

    private void GoRound(int step)
    {
        var next = _model.ToNeighbour(step, _sessions, Environment()?.OfficeFolder, Environment()?.ProjectFolders);
        if (next.SessionId is not { } id || next == _model)
        {
            return;
        }

        _sessions = _sessions.Opened(id);
        Save();
        Change(next);
        _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);
    }
}
