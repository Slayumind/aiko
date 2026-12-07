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
        var selected = name == "C" && (inTerminal || shift) && !SettingsOpen ? OpenTerminal()?.TakeSelectedText() : null;
        var state = new TerminalKeyState(
            SettingsOpen,
            _model.Session(_sessions)?.Kind == SessionKind.Claude,
            inTerminal,
            inTerminal && selected is not null);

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
            case TerminalKeyAction.NewSessionQuickly:
                // On a deck the folder is known: the session starts there at once (D-565).
                if (_officeScene?.StartDeckSessionHere() != true)
                {
                    PickFolderQuickly();
                }

                return true;
            case TerminalKeyAction.Palette:
                // One key for the search (D-574): in the Office it looks through everything, from
                // a session it starts on the conversations.
                if (_officeScene is not null)
                {
                    OpenSearch();
                }
                else
                {
                    OpenConversationSearch();
                }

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
            default:
                return false;
        }
    }

    /// A key without Ctrl that the window takes before the program: F2 (D-557).
    private bool PlainKeyPressed(System.Windows.Input.Key key, bool inTerminal)
    {
        var state = new TerminalKeyState(SettingsOpen || _officeScene is not null, _model.Session(_sessions)?.Kind == SessionKind.Claude, inTerminal, false);
        if (TerminalKeys.Plain(key.ToString(), state) != TerminalKeyAction.Rename)
        {
            return false;
        }

        _panel.StartRename();
        return true;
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
                OpenConversationSearch();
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

    /// Ctrl+B: the list folds away or comes back. A narrow window has no column for the list, so
    /// there Ctrl+B opens it under the tab of its environment, or closes it. On a screen of the
    /// Office it folds the panel on the right of the screen (D-560).
    private void ToggleList()
    {
        if (_officeScene is { } scene)
        {
            scene.TogglePanel();
            return;
        }

        if (SettingsOpen || _panel.ToggleListUnderTab())
        {
            return;
        }

        Change(_model.ToggledList());
        _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);
    }

    /// The name of a WPF key in the table of the core.
    private static string KeyName(System.Windows.Input.Key key) => key switch
    {
        System.Windows.Input.Key.OemComma => "Comma",
        System.Windows.Input.Key.OemPlus or System.Windows.Input.Key.Add => "Plus",
        System.Windows.Input.Key.OemMinus or System.Windows.Input.Key.Subtract => "Minus",
        System.Windows.Input.Key.D0 or System.Windows.Input.Key.NumPad0 => "0",
        _ => key.ToString(),
    };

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
