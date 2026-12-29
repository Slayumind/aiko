using System.Diagnostics;
using System.IO;
using System.Windows;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The terminal behind its window (D-292, D-293, D-349): the sessions of the file, a real terminal
/// for each session that was opened, and what is chosen. Every event of the panel ends in a new view.
///
/// The terminals live while Aiko runs (D-351). Closing the window only hides it while a program
/// still runs in it, so the agents work on and their screens stay as they were; with nothing running
/// the window really closes. After a restart of Aiko a session of Claude Code comes back with
/// --resume, and a shell opens again in the same folder.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
sealed partial class TerminalHost
{
    private EnvironmentSettings _settings;
    private readonly Func<string, LimitSnapshot?> _limitsOf;
    private readonly TerminalPanel _panel = new();
    private readonly PaneMemory _panes;
    private readonly TerminalWindow _window;
    private readonly Dictionary<string, TerminalSurface> _terminals = [];

    /// Sessions of Claude Code whose program ended by itself (D-351): the row says "stopped" and
    /// Enter starts it again with --resume.
    private readonly Dictionary<string, long> _exited = [];

    /// The first message of a session that has not started yet, by its id: "plan the day" from the
    /// Office. It goes to Claude Code once, at the first start.
    private readonly Dictionary<string, string> _firstPrompts = [];

    /// The new sessions that start in the plan mode of Claude Code: a card or a release opened from
    /// the Office (D-564).
    private readonly HashSet<string> _planning = [];

    /// Sessions whose terminal did not start, with why and the code Windows gave (D-421).
    private readonly Dictionary<string, (StartProblem Problem, int Code)> _problems = [];

    // What each running session of Claude Code does (D-352): its title, its last hook event, and
    // when the person last looked at it and typed into it, in milliseconds.
    private readonly TerminalEvents _events;
    private readonly AgentLimitsWatch _agentLimits;

    /// The questions of the guard before a command that cannot be undone (D-594).
    private readonly GuardAsks _guard;
    private readonly Dictionary<string, ClaudeTitle> _titles = [];
    private readonly Dictionary<string, TerminalEvent> _lastEvents = [];

    /// The files each session worked with, for the hint of voice input (D-313).
    private readonly SessionFiles _files = new();
    private readonly Dictionary<string, long> _seenAt = [];
    private readonly Dictionary<string, long> _answeredAt = [];

    /// What each terminal did at the last drawing, to see what changed since (D-409).
    private readonly Dictionary<string, TerminalActivity> _activities = [];

    private WindowKeys? _keys;
    private VoiceDictation _voice = null!;

    // The conversations of the environments, for the palette; read when it opens.
    private readonly ConversationShelf _shelf = new();
    private IReadOnlyList<Conversation> _conversations = [];

    private TerminalSessions _sessions;
    private TerminalWindowModel _model;
    private bool _quitting;

    /// A step that stops every session waits for the person's answer: why, and what runs after a yes.
    private (StopReason Reason, Action Step)? _stopping;

    /// The page of the settings that was open when the question came. A no opens it again.
    private string? _settingsBeforeAsking;

    /// limitsOf gives the latest limits of an environment by its name. A check keeps nothing:
    /// terminal.json is not written.
    public TerminalHost(EnvironmentSettings settings, TerminalSessions sessions, Func<string, LimitSnapshot?> limitsOf, bool keepsNothing = false, AgentLimitsWatch? agentLimits = null)
    {
        _keepsNothing = keepsNothing;
        _settings = settings;
        _sessions = sessions;
        _limitsOf = limitsOf;
        _model = TerminalWindowModel.Opened(sessions, [.. settings.Environments.Select(environment => environment.Name)]);

        // The widths of the side panels go to terminal.json as the line is let go (D-560).
        _panes = new PaneMemory(pane => _sessions.PaneWidth(pane), (pane, width) =>
        {
            _sessions = _sessions.WithPane(pane, width);
            Save();
        });
        _panel.Panes = _panes;
        _panel.ListFoldAsked += () =>
        {
            if (!_model.ListFolded)
            {
                Change(_model.ToggledList());
            }
        };

        _window = new TerminalWindow(_panel, WindowPlace.Fit(sessions.Window, WorkAreas.All()));
        Button = new TaskbarButton(_window);
        _window.MayClose = MayCloseWindow;
        // The shell keeps the limits of the agents for the tray too; a check makes its own.
        _agentLimits = agentLimits ?? new AgentLimitsWatch(_window.Dispatcher);
        _agentLimits.Changed += LimitsChanged;
        _agentLimits.RunsHere = (environment, agent) => AgentsInUse().Contains((environment, agent));
        _window.Closed += (_, _) =>
        {
            _agentLimits.Changed -= LimitsChanged;
            _agentLimits.RunsHere = null;
        };
        foreach (var environment in settings.Environments)
        {
            _agentLimits.Read(environment);
        }

        _events = new TerminalEvents(_window.Dispatcher);
        _events.Changed += EventCame;
        _events.Changed += _files.Add;
        _guard = new GuardAsks(_window.Dispatcher);
        _guard.Changed += () => Draw();
        _panel.GuardAnswered += reply =>
        {
            if (_model.Session(_sessions) is { } open)
            {
                _guard.Answer(open.Id, reply != GuardReply.Refuse, forSession: reply == GuardReply.Session);
            }
        };
        _window.SourceInitialized += (_, _) =>
        {
            _keys = new WindowKeys(new System.Windows.Interop.WindowInteropHelper(_window).Handle, KeyPressed);
            // A click in the terminal selects there, and the keys come back to the editor.
            _keys.ClickedInside += () =>
            {
                // In a session of Claude Code the keys stay with the terminal (D-370).
                if (_panel.Editor.Wanted)
                {
                    _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);
                }
            };
            _keys.Dropped += Dropped;
            _keys.PlainKey = PlainKeyPressed;

            // The question of the guard answers to Y and N wherever the keyboard is (D-594).
            _keys.QuestionKey = (key, control) => _panel.GuardKey(key, control) || _panel.HooksKey(key, control);
            _keys.Asks = () => OpenQuestion.Holds(_window);
            _keys.StopKey = StopVoice;
            _keys.TerminalTab = shift =>
            {
                // Tab takes the grey hint of Claude Code, Shift+Tab changes its mode.
                if (OpenTerminal() is not { } terminal)
                {
                    return false;
                }

                terminal.Type(shift ? "\u001b[Z" : "\t");
                return true;
            };
        };
        UseZoom(SettingsStore.Load().WindowZoom);
        _window.Activated += (_, _) =>
        {
            var now = SettingsStore.Load();
            _voice.Use(now);

            // The settings may have changed since the window was last in focus.
            UseZoom(now.WindowZoom);

            // Back in focus, the open session is seen: its "done" goes, as the person looks at it.
            Draw();
        };
        _window.Closing += (_, e) =>
        {
            if (!e.Cancel)
            {
                _sessions = _sessions.Placed(_window.Place);
                Save();
            }
        };
        _window.IsVisibleChanged += (_, _) => OnTaskbarChanged?.Invoke(_window.IsVisible);
        _window.Closed += (_, _) =>
        {
            OnTaskbarChanged?.Invoke(false);
            foreach (var terminal in _terminals.Values)
            {
                terminal.Close();
            }

            _events.Dispose();
            _guard.Dispose();
            _keys?.Dispose();
            _voice.Close();
            StopOfficeLine();

            // The watch of the Office folder goes with the window, as when the Office closes.
            _officeScene?.Leave();
            _officeScene = null;
            Closed?.Invoke();
        };

        // The chip of an environment is also the way back from the settings: to the agents of that
        // environment. A branch and a lens of the column open their place (D-595).
        _panel.BranchPicked += ToBranch;
        _panel.TabPicked += name =>
        {
            CloseSettings();
            CloseOffice();
            Change(_model.ToEnvironment(name, _sessions));
        };
        WireOffice();
        WireOfficeLine();
        _panel.RowPicked += Pick;
        // The row has asked already: its cross turns into a tick and a way back (D-531).
        _panel.RowClosed += CloseSession;
        _panel.RowMoved += (id, before) =>
        {
            _sessions = _sessions.Moved(id, before);
            Save();
            Draw();
        };
        _panel.RowRenamed += (id, name) =>
        {
            _sessions = _sessions.Rename(id, name);
            Save();
            Draw();
        };
        _panel.CreateAsked += PickFolderQuickly;
        _panel.GroupCreateAsked += (folder, kind, agent) => StartIn(folder, kind, agent: agent);
        _panel.HooksAnswered += HooksAnswered;
        _panel.FolderOpenAsked = OpenInExplorer;
        _panel.PaletteClosed += FocusOpenTerminal;
        _panel.KeysBackAsked += FocusOpenTerminal;
        _panel.KeyAsked += KeyPairPressed;
        WireEditor();
        _panel.ResumeAsked += Resume;
        _panel.AskAnswered += Answer;
        _panel.SectionPicked += page => OpenOffice(new OfficePlace(page));
        _panel.SettingsAsked += () =>
        {
            if (SettingsOpen)
            {
                CloseSettings();
            }
            else
            {
                OpenSettings();
            }
        };
        _panel.SearchAsked += Search;
        _panel.RetryAsked += RetryStart;
        _panel.InstallPageAsked += () => Process.Start(new ProcessStartInfo(InstallPage()) { UseShellExecute = true });
        _panel.LogAsked += () => Process.Start(new ProcessStartInfo(Log.FilePath) { UseShellExecute = true });

        // The keys of a settings page and of its question come first (D-558): a letter the page
        // takes, Space held for its question, Esc that closes the question and not the settings.
        _window.PreviewKeyDown += (_, e) => e.Handled |= _settingsPanel?.KeyDownInWindow(e) == true;

        // The keys of the Office reach it wherever the keyboard of the window is (D-573).
        _window.PreviewKeyDown += (_, e) => e.Handled |= _officeScene?.KeyDownInWindow(e) == true;
        _window.PreviewKeyUp += (_, e) => e.Handled |= _settingsPanel?.KeyUpInWindow(e) == true;

        // The page in place of a terminal (a session that stopped, did not start, or the question
        // before all stop) answers its pairs; no terminal takes the keys then (D-609).
        _window.PreviewKeyDown += (_, e) => e.Handled |= !e.Handled && !SettingsOpen && _officeScene is null && _panel.MainKey(e);
        _window.PreviewKeyUp += (_, e) => e.Handled |= !e.Handled && _panel.MainKeyUp(e);

        // Esc from anywhere in the settings, a text field included: what was typed is applied on the
        // way out, the same as leaving the field.
        _window.KeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Back) && !e.Handled && SettingsOpen)
            {
                e.Handled = true;
                CloseSettings();
            }
        };
    }

    // ---- the settings in the window (D-374) ----

    private SettingsPanel? _settingsPanel;

    public bool SettingsOpen => _settingsPanel is not null;

    /// A newer version is out, or not any more: the dot on the gear follows (D-391).
    public void ShowUpdate(bool newer) => _panel.ShowUpdateDot(newer);

    /// Raised after every change in the settings, so the tray and direct mode follow it at once
    /// (D-179).
    public event Action? SettingsChanged;

    /// The settings went back to the session.
    public event Action? SettingsClosed;

    /// "Quit Aiko" on the General page: the shell decides, as programs may still run.
    public event Action? QuitAsked;

    public event Action? Closed;

    /// The window got its button on the taskbar, shown or minimized, or lost it by being hidden or
    /// closed (D-409).
    public event Action<bool>? OnTaskbarChanged;

    /// The button of the window on the taskbar: the picture of the tray and the sign of the sessions.
    public TaskbarButton Button { get; }


    internal TerminalPanel Panel => _panel;

    /// Whether a program still runs in a terminal of the window and the person could lose it. Once
    /// Aiko is on its way out the programs are already being stopped.
    public bool AnyRunning => !_quitting && _terminals.Values.Any(terminal => terminal.IsRunning);

    public void Show()
    {
        OpenOnOfficeOnce();
        Draw(evenHidden: true);
        _window.Show();
        _window.Activate();
        OnTaskbarChanged?.Invoke(_window.IsVisible);
    }

    /// The settings changed while the window is open: a renamed environment takes its sessions and
    /// its tab with it, and a new one gets a tab. With no environment left the window closes.
    public void Follow(EnvironmentSettings settings)
    {
        var names = settings.Environments.Select(environment => environment.Name).ToList();
        if (names.Count == 0)
        {
            Close();
            return;
        }

        // The settings change for many other reasons: nothing of the terminal moves then.
        var before = _settings;
        if (settings.ToJson() == before.ToJson())
        {
            return;
        }

        _sessions = _sessions.Follow(before, settings);
        _settings = settings;

        var renamedTab = before.Environments.FirstOrDefault(environment => environment.Name == _model.Environment) is { } shown
            ? settings.Environments.FirstOrDefault(environment =>
                environment.ConfigDirectories.SequenceEqual(shown.ConfigDirectories, StringComparer.OrdinalIgnoreCase))?.Name
            : null;
        _model = names.Contains(_model.Environment) ? _model
            : renamedTab is not null ? _model with { Environment = renamedTab }
            : TerminalWindowModel.Opened(_sessions, names);

        Save();
        Draw();
    }

    /// A step that stops every session: quit, restart for an update, remove Aiko or start over
    /// (D-351). While programs run, the window comes forward with the question and the step runs
    /// only after the person agrees. The open settings or the Office step aside so the question is
    /// seen, and it takes the keyboard.
    public void AskToStop(StopReason reason, Action step) => Ask(reason, step, AnyRunning);

    /// An environment goes: only its own running sessions are asked about, and after a yes they stop
    /// and leave the list with it.
    public void AskToRemoveEnvironment(string environment, Action step)
    {
        var running = _sessions.Sessions
            .Where(session => session.Environment == environment
                && _terminals.TryGetValue(session.Id, out var terminal) && terminal.IsRunning)
            .Select(session => session.Id)
            .ToList();

        Ask(StopReason.RemoveEnvironment, () =>
        {
            foreach (var id in running)
            {
                CloseSession(id);
            }

            step();
        }, running.Count > 0);
    }

    private void Ask(StopReason reason, Action step, bool atStake)
    {
        if (!atStake)
        {
            step();
            return;
        }

        _stopping = (reason, step);
        CloseOffice();
        if (_settingsPanel is { } settings)
        {
            _settingsBeforeAsking = settings.CurrentPage;
            CloseSettings();
        }

        Activate();
        Draw();
        GiveKeys();
    }

    /// Aiko quits: the window closes without asking, and every terminal ends with it.
    public void Close()
    {
        _quitting = true;
        _window.Close();
    }

    /// An error repeats in the window (CrashGuard). The sessions live on (D-351): with programs
    /// running the window only hides, and the tray or the card brings it back.
    public void StepAside()
    {
        if (AnyRunning)
        {
            _window.Hide();
            return;
        }

        Close();
    }

    /// The window again: from the tray or the card, also after it was hidden with programs running.
    public void Activate()
    {
        if (!_window.IsVisible)
        {
            Show();
            return;
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
    }

    /// New limits arrived: the percentage in the title follows them.
    public void LimitsChanged()
    {
        EndsOnTheLimit();
        Draw();
    }

    // ---- what the person did ----

    private void Change(TerminalWindowModel model)
    {
        _model = model;
        Draw();
    }

    private void Pick(string id)
    {
        _sessions = _sessions.Opened(id);
        Save();
        Change(_model.ToSession(id, _sessions));
    }

    /// The id of the last line of the quick pick, the one that opens the folder dialog.
    private const string OtherFolder = "\u0000other";

    // ---- the editor (D-354, D-369) ----

    private void WireEditor()
    {
        var editor = _panel.Editor;
        editor.SuggestionAsked += Suggest;
        editor.Passed += sequence => OpenTerminal()?.Type(sequence);
        editor.Inserted += writes =>
        {
            if (OpenTerminal() is { } terminal)
            {
                _ = WriteInTurn(terminal, writes);
            }
        };
        editor.WantedChanged += () => _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);
        editor.Sent += writes =>
        {
            if (OpenTerminal() is { } terminal)
            {
                _ = WriteInTurn(terminal, writes);
            }
        };
        editor.DictatedGoes += () =>
        {
            if (_model.Session(_sessions) is { Kind: SessionKind.Agent } session)
            {
                DictatedMarks.Write(session.Id);
            }
        };
        editor.TerminalSelection = () => OpenTerminal()?.TakeSelectedText();
        _voice = new VoiceDictation(editor, VoiceContextNow);
        _voice.SettingsAsked += () => OpenSettings(SettingsPanel.TerminalPageKey);
    }

    /// The writes of one message, one after another with a breath between them: Claude Code takes
    /// a paste and the Enter after it as one thing when they come together (spike 2026-10).
    private static async Task WriteInTurn(TerminalSurface terminal, IReadOnlyList<string> writes)
    {
        for (var at = 0; at < writes.Count; at++)
        {
            if (at > 0)
            {
                await Task.Delay(60);
            }

            terminal.Type(writes[at]);
        }
    }

    private TerminalSurface? OpenTerminal() =>
        _model.Session(_sessions) is { } open && _terminals.TryGetValue(open.Id, out var terminal) ? terminal : null;

    internal VoiceContext? VoiceContextNow() =>
        _model.Session(_sessions) is { } session
            ? new VoiceContext(session.Folder, _files.Of(session.Id))
            : null;

    /// The pictures pasted for a session go with it.
    private static void RemovePictures(string id)
    {
        try
        {
            var folder = ThisComputer.Folders.PicturesFolder(id);
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Claude Code may still read one; the folder of a closed session is not used again.
        }
    }

    /// The same once the window has drawn what it shows now.
    private void GiveKeys() => _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);

    /// The editor takes the keys again, after a palette, a dialog or a click in the terminal: the
    /// keyboard is always there (D-354, D-369). Without an editor, in a talk with an agent or under
    /// vim, they are the program's.
    private void FocusOpenTerminal()
    {
        // The Office or the settings stand over the terminal: the keys stay with them. A hidden
        // terminal that took the focus would get the arrows and Tab of the screen (WindowKeys).
        if (_officeScene is { } scene)
        {
            // A field of the screen, such as the search, keeps its focus.
            if (!scene.IsKeyboardFocusWithin)
            {
                scene.Focus();
            }

            return;
        }

        if (SettingsOpen)
        {
            return;
        }

        // A row that asks «close?» keeps the keys until it is answered.
        if (_panel.FocusQuestion())
        {
            return;
        }

        // No program takes the keys: the window reads them, not the terminal or the editor hidden under the page.
        if (_panel.NoProgramTakesKeys)
        {
            _panel.FocusPage();
        }
        else if (_panel.Editor.Wanted)
        {
            _panel.Editor.FocusText();
        }
        else
        {
            OpenTerminal()?.FocusTerminal();
        }
    }

    /// Files dropped on the terminal: into the line of Claude Code, or into the editor of a command line.
    private void Dropped(IReadOnlyList<string> paths)
    {
        if (_panel.Editor.Wanted)
        {
            _panel.Editor.DropFiles(paths);
        }
        else if (OpenTerminal() is { } terminal)
        {
            _ = WriteInTurn(terminal, TerminalPaste.ForFiles(paths));
            terminal.FocusTerminal();
        }
    }

    private static void CopyText(string text) => Copying.Text(text);

    /// A new session in a folder, in the environment of the open tab, with no question. prompt: a
    /// first message for the agent; empty for none. planning: the session starts in the plan mode,
    /// as a session of the Office does. agent: the one picked at the plus; null is the agent of the
    /// environment (D-648).
    private string? StartIn(string folder, SessionKind kind, string prompt = "", bool planning = false, string? agent = null)
    {
        if (Environment() is not { } environment)
        {
            return null;
        }

        var id = Guid.NewGuid().ToString();
        var name = kind == SessionKind.Shell ? Shell().Title : "";
        _sessions = _sessions
            .Add(id, environment.Name, folder, name, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), kind, agent ?? environment.DefaultAgent)
            .Opened(id);
        if (prompt.Length > 0)
        {
            _firstPrompts[id] = prompt;
        }

        if (planning)
        {
            _planning.Add(id);
        }

        Save();
        Change(_model.ToSession(id, _sessions));
        return id;
    }

    /// The folder of a project in Explorer (D-408). False when the folder is gone from the disk:
    /// Explorer would open some other folder in its place.
    private static bool OpenInExplorer(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return false;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{folder.TrimEnd('\\')}\"")
            {
                UseShellExecute = true,
            });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Explorer did not start; the folder is there, so there is nothing to say about it.
        }

        return true;
    }

    private string? PickFolder(string? start)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Strings.TerminalChooseFolder };
        if (start is not null && Directory.Exists(start))
        {
            dialog.InitialDirectory = start;
        }

        return dialog.ShowDialog(_window) == true ? dialog.FolderName : null;
    }

    private void Answer(bool stop)
    {
        var stopping = _stopping;
        var settingsPage = _settingsBeforeAsking;
        _stopping = null;
        _settingsBeforeAsking = null;

        if (stop && stopping is { } agreed && !StopQuestion.EndsEverySession(agreed.Reason))
        {
            // One environment goes: its step stops its sessions, and the settings come back.
            agreed.Step();
            OpenSettings();
        }
        else if (stop && stopping is { } leaving)
        {
            // The window must not hide itself on the way out, and a program that ends now is not
            // a session that ended by itself: it stays in terminal.json.
            _quitting = true;
            if (leaving.Reason != StopReason.Quit)
            {
                EndAll();
            }

            leaving.Step();
        }
        else if (stopping is not null && settingsPage is not null)
        {
            OpenSettings(settingsPage);
        }
        else
        {
            Draw();
            GiveKeys();
        }
    }

    /// Every program of the window ends now; quit closes the window and ends them on its own.
    private void EndAll()
    {
        foreach (var terminal in _terminals.Values)
        {
            terminal.Close();
        }
    }

    private void CloseSession(string id)
    {
        if (_terminals.Remove(id, out var terminal))
        {
            _panel.Release(terminal);
            terminal.Close();
        }

        _exited.Remove(id);
        _problems.Remove(id);
        Forget(id);
        _events.Forget(id);
        _files.Forget(id);
        DictatedMarks.Forget(id);
        _guard.Forget(id);
        _panel.Editor.Forget(id);
        RemovePictures(id);
        _sessions = _sessions.Close(id);
        Save();
        Change(_model.After(_sessions));
    }

    /// The window is asked to close. With programs running it only hides (D-351), unless Aiko quits
    /// or the person agreed to stop them.
    private bool MayCloseWindow()
    {
        if (_quitting || !AnyRunning)
        {
            return true;
        }

        _window.Hide();
        return false;
    }

    // ---- the terminals ----

    /// Claude Code ended by itself: its row says so, and Enter brings it back (D-351). A shell that
    /// ended leaves the list.
    private void Ended(string id, int code)
    {
        // On the way out every program ends because Aiko ends it. The sessions stay as they are,
        // and the next start brings them back (D-351).
        if (_quitting || _sessions.Find(id) is not { } session)
        {
            return;
        }

        TerminalLog.Exited(session.Environment, AgentIn(session), code);
        if (session.Kind == SessionKind.Shell)
        {
            CloseSession(id);
            return;
        }

        _exited[id] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var hadKeys = _terminals.TryGetValue(id, out var ended) && (ended.IsKeyboardFocusWithin || _panel.Editor.IsKeyboardFocusWithin);
        Draw();
        if (hadKeys && _model.Session(_sessions)?.Id == id)
        {
            GiveKeys();
        }
    }

    /// A stopped Claude Code starts again in the same terminal place, with --resume.
    private void Resume()
    {
        if (_model.Session(_sessions) is not { } session || !_exited.Remove(session.Id))
        {
            return;
        }

        if (_terminals.Remove(session.Id, out var old))
        {
            _panel.Release(old);
            old.Close();
        }

        Draw();
    }

    // ---- what the sessions do ----

    /// Claude Code set its title. The turning mark changes every second while a turn goes on, so
    /// the list is drawn only when working or the name changed.
    private void TitleCame(string id, string text)
    {
        var agent = AgentCatalog.Find(_sessions.Find(id)?.Agent) ?? AgentCatalog.Claude;
        if (ClaudeTitle.Parse(text, agent) is not { } title || (_titles.TryGetValue(id, out var before) && before == title))
        {
            return;
        }

        // A turn that ended may have moved the limit, also before the hooks are reviewed.
        if (before?.Working == true && !title.Working)
        {
            ReadLimitsOf(id);
        }

        _titles[id] = title;
        if (title.SessionName is { } name && _sessions.Titled(id, name) is var titled && titled != _sessions)
        {
            _sessions = titled;
            Save();
        }

        Draw();
    }

    private void EventCame(string id, TerminalEvent terminalEvent)
    {
        if (!_terminals.ContainsKey(id))
        {
            return;
        }

        _lastEvents[id] = terminalEvent;
        HooksRan(id);
        ReadLimitsOf(id);
        FollowConversation(id, terminalEvent.Conversation);
        Draw();
    }

    /// /clear moved the session to a new conversation: the next start comes back to that one.
    private void FollowConversation(string id, string conversation)
    {
        var moved = _sessions.MoveToConversation(id, conversation);
        if (!ReferenceEquals(moved, _sessions))
        {
            _sessions = moved;
            Save();
        }
    }

    /// The person typed into the session: a question it asked is answered.
    private void Typed(string id)
    {
        var waiting = Live(id)?.Activity == TerminalActivity.Waiting;
        _answeredAt[id] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        HooksMayBeTrusted(id);
        if (waiting)
        {
            Draw();
        }
    }

    private void Forget(string id)
    {
        _titles.Remove(id);
        _lastEvents.Remove(id);
        _seenAt.Remove(id);
        _answeredAt.Remove(id);
        _activities.Remove(id);
    }

    // ---- the view ----

    private AikoEnvironment? Environment() => _settings.Environments.FirstOrDefault(one => one.Name == _model.Environment);

    private LiveTerminal? Live(string id)
    {
        if (_exited.TryGetValue(id, out var exitedAt))
        {
            return new LiveTerminal(TerminalActivity.Exited, "") { Since = exitedAt / 1000 };
        }

        if (_problems.ContainsKey(id))
        {
            return LiveTerminal.NotStarted;
        }

        if (!_terminals.TryGetValue(id, out var terminal) || !terminal.IsRunning)
        {
            return null;
        }

        // A question of the guard holds the session until it is answered or expires: typing into
        // the terminal does not answer it, and the hook of the command that waits comes after it.
        if (_guard.Of(id) is { } guarded)
        {
            return new LiveTerminal(TerminalActivity.Waiting, EventLine(new TerminalEvent(TerminalEventKind.AsksPermission, TerminalEvent.Short(guarded.Command), guarded.AskedAt)))
            {
                Since = guarded.AskedAt / 1000,
            };
        }

        // An agent that waits for the review of the hooks waits for the person.
        if (_hooksAsk.GetValueOrDefault(id) == HooksAsk.Asking)
        {
            return new LiveTerminal(TerminalActivity.Waiting, "");
        }

        var last = _lastEvents.GetValueOrDefault(id);
        var activity = TerminalPulse.Of(_titles.GetValueOrDefault(id), last, _seenAt.GetValueOrDefault(id), _answeredAt.GetValueOrDefault(id));
        // The end of a turn says nothing the sign does not. The time at the right of a row counts
        // from the event that made the session wait for the person (D-557).
        return new LiveTerminal(activity, TerminalPulse.Says(activity, last) is { } says ? EventLine(says) : "")
        {
            Since = last?.At / 1000 ?? 0,
        };
    }

    /// The second line of a row (D-352): what the session did last, in the words of the person.
    private static string EventLine(TerminalEvent last)
    {
        var format = last.Kind switch
        {
            TerminalEventKind.Thinking => Strings.TerminalEventThinking,
            TerminalEventKind.Reading => Strings.TerminalEventReading,
            TerminalEventKind.Editing => Strings.TerminalEventEditing,
            TerminalEventKind.Running => Strings.TerminalEventRunning,
            TerminalEventKind.Searching => Strings.TerminalEventSearching,
            TerminalEventKind.Browsing => Strings.TerminalEventBrowsing,
            TerminalEventKind.Delegating => Strings.TerminalEventDelegating,
            TerminalEventKind.Using => Strings.TerminalEventUsing,
            TerminalEventKind.AsksPermission => Strings.TerminalEventAsksPermission,
            TerminalEventKind.AsksQuestion => Strings.TerminalEventAsksQuestion,
            TerminalEventKind.Failed => Strings.TerminalEventFailed,
            _ => Strings.TerminalEventOutOfLimit,
        };

        // A format without its detail drops the colon too: "running" rather than "running: ".
        return last.Detail.Length > 0 || !format.Contains("{0}", StringComparison.Ordinal)
            ? string.Format(System.Globalization.CultureInfo.CurrentCulture, format, last.Detail)
            : format.Replace(": {0}", "", StringComparison.Ordinal).Replace(" {0}", "", StringComparison.Ordinal);
    }

    /// «Aiko · Aiko/ · ветка main» for the strip of the open session.
    private string GuardWhere(Aiko.Core.Guard.GuardAsk ask)
    {
        var session = _model.Session(_sessions);
        var folder = ask.Folder.Length > 0 ? ask.Folder : session?.Folder ?? "";
        return Aiko.Core.Guard.GuardWords.Where(session?.Environment ?? "", folder, GuardAsks.BranchOf(folder));
    }

    private void Draw(bool evenHidden = false)
    {
        // A hidden window with programs running is drawn again when it is shown. Until then only
        // the counts of the tray follow the sessions.
        if (!evenHidden && !_window.IsVisible)
        {
            Notice();
            return;
        }

        // The page at the right of the terminal belongs to its session only (D-590).
        KeepWork(refresh: false);
        KeepShown();

        // The open session in a window in focus is seen: a turn that ends there is no news.
        if (TerminalPulse.Sees(_window.InView, _window.IsActive) && _model.Session(_sessions) is { } open)
        {
            _seenAt[open.Id] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        // The editor writes for the open session; a command line gets its own separator for Tab.
        if (_model.Session(_sessions) is { } session)
        {
            _panel.Editor.Show(new EditorSession(
                session.Id,
                session.Kind,
                session.Folder,
                session.Kind == SessionKind.Shell && Shell().Name != "bash" ? '\\' : '/',
                ThisComputer.Folders.PicturesFolder(session.Id),
                AgentOf(session).Program,
                OpenTerminal()?.FullScreen == true));
        }

        _panel.Show(View());
        var asked = _model.Session(_sessions) is { } here ? _guard.Of(here.Id) : null;
        _panel.ShowGuard(asked, asked is null ? "" : GuardWhere(asked));
        ShowHooksAsk();
        // The counts first: the dashboard says who waits.
        Notice();
        _officeScene?.SessionsChanged();
    }

    /// How many sessions wait, ended a turn, stopped and work (D-364, D-409): for the tray.
    /// Raised when it changes; the taskbar button takes its sign here.
    public event Action<SessionCounts>? SessionsChanged;

    private SessionCounts _counts = SessionCounts.None;

    /// An agent came into use or out of it: its first session started, or its last one ended. The tray and
    /// the buttons then show other limits (D-675).
    public event Action? AgentsInUseChanged;

    private HashSet<(string Environment, string Agent)> _inUse = [];

    /// The agents whose sessions run in the window now.
    private HashSet<(string Environment, string Agent)> AgentsInUse() =>
        [.. _sessions.Sessions
            .Where(session => session.Kind == SessionKind.Agent && _terminals.ContainsKey(session.Id) && !_exited.ContainsKey(session.Id))
            .Select(session => (session.Environment, AgentOf(session).Id))];

    /// A session came to a sign that wants the person and its sound is due (D-375, D-584): the
    /// most important of the tick. The shell plays it.
    public event Action<Aiko.Core.Series.StateSign>? NoticeAsked;

    /// What changed in the sessions since the last drawing: the counts, and the sound of a session
    /// that starts to wait (D-409). Everything that changes a session draws the window, so this is
    /// the one place to look.
    private void Notice()
    {
        var counts = SessionCounts.Of(_terminals.Keys
            .Select(id => (id, Activity: Counted(id)))
            .Where(pair => pair.Activity is not null)
            .Select(pair => (pair.id, pair.Activity!.Value)));
        if (counts != _counts)
        {
            _counts = counts;
            Button.ShowBadge(counts.Badge);
            SessionsChanged?.Invoke(counts);
        }

        var inUse = AgentsInUse();
        if (!inUse.SetEquals(_inUse))
        {
            _inUse = inUse;
            AgentsInUseChanged?.Invoke();
        }

        var sounds = new List<Aiko.Core.Series.StateSign?>();
        var sound = SettingsStore.Load().NotifySound;
        var inFocus = TerminalPulse.Sees(_window.InView, _window.IsActive);
        var open = _model.Session(_sessions)?.Id;
        foreach (var id in _terminals.Keys)
        {
            if (Live(id)?.Activity is not { } now)
            {
                continue;
            }

            TerminalActivity? before = _activities.TryGetValue(id, out var was) ? was : null;
            _activities[id] = now;
            sounds.Add(Notices.SoundOf(before, now, sound, inFocus, id == open));
        }

        if (Notices.Loudest(sounds) is { } loudest)
        {
            NoticeAsked?.Invoke(loudest);
        }
    }

    /// What a session counts as: a stop the person has seen since is no longer news.
    private TerminalActivity? Counted(string id)
    {
        var activity = Live(id)?.Activity;
        return activity == TerminalActivity.Exited
            && !SessionCounts.StoppedIsNews(_exited.GetValueOrDefault(id), _seenAt.GetValueOrDefault(id))
            ? TerminalActivity.Idle
            : activity;
    }

    private TerminalView View()
    {
        var session = _model.Session(_sessions);

        // Started first: a session that cannot start is a problem in the list of this very drawing.
        var terminal = session is null ? null : TerminalOf(session);

        AskView? ask = _stopping is { } stopping && StopQuestion.For(stopping.Reason) is var question
            ? new AskView(question.Title, question.Body, question.Stop, question.Keep)
            : null;

        var now = DateTimeOffset.Now;
        return new TerminalView(
            [.. _settings.Environments.Select(environment => Tab(environment.Name, now))],
            _officeScene?.Place.Page,
            SessionRows.For(_sessions, _model.Environment, Live, Environment()?.OfficeFolder, Environment()?.ProjectFolders),
            _model.Environment,
            session?.Id,
            session?.Name,
            _model.View(_sessions),
            ask,
            terminal,
            DateTimeOffset.Now)
        {
            Stopped = session is not null && _exited.ContainsKey(session.Id),
            Problem = session is not null && _problems.TryGetValue(session.Id, out var problem) ? problem.Problem : null,
            ProblemCode = session is not null && _problems.TryGetValue(session.Id, out var failed) ? failed.Code : 0,
            Shell = session?.Kind == SessionKind.Shell,
            Program = (session is null ? AgentCatalog.Claude : AgentOf(session)).Program,
            FullScreen = terminal?.FullScreen == true,
            ProgramRenames = terminal?.FullScreen == true || session is { Kind: SessionKind.Agent } && AgentOf(session).OwnKeys.Contains(Aiko.Core.Series.InputMap.Key(Aiko.Core.Series.InputAction.Rename)),
            Agents = AgentsHere(),
            OfficeLine = OfficeLineOf(session),
            ListFolded = _model.ListFolded,
            Persona = _settings.Environments.Any(environment => environment.Persona),
            OfficeLens = _officeScene?.Lens,
        };
    }

    private TabView Tab(string environment, DateTimeOffset now)
    {
        var agents = LimitsOfAgents(environment);
        var open = environment == _model.Environment && _model.Session(_sessions) is { Kind: SessionKind.Agent } session ? AgentOf(session).Id : null;
        return new TabView(environment, environment == _model.Environment, SessionRows.Counts(_sessions, environment, Live), LimitBadge.Nearest(agents, now))
        {
            Open = LimitBadge.Open(agents, open, now),
            Room = LimitBadge.Room(agents, now),
        };
    }

    /// What is known of the limits of every agent of an environment, the agent of the environment first.
    private IReadOnlyList<AgentLimit> LimitsOfAgents(string name) =>
        _settings.Environments.FirstOrDefault(environment => environment.Name == name) is { } environment
            ? _agentLimits.All(environment, _limitsOf(name))
            : [new AgentLimit(AgentCatalog.ClaudeId, _limitsOf(name) ?? LimitSnapshot.NoData(name))];

    /// Codex has no hook for a turn that ended on the limit, only its file: the row of the session then
    /// says it stopped on the limit, as with Claude Code. A hook that came within seconds after the
    /// record, as Stop, is the same end.
    private void EndsOnTheLimit()
    {
        foreach (var session in _sessions.Sessions.Where(session => session.Kind == SessionKind.Agent && _terminals.ContainsKey(session.Id)))
        {
            if (_agentLimits.EndOf(session.ResumeId) is { } end
                && (!_lastEvents.TryGetValue(session.Id, out var last) || (last.Kind != TerminalEventKind.OutOfLimit && last.At < end.ToUnixTimeMilliseconds() + SameEnd)))
            {
                _lastEvents[session.Id] = new TerminalEvent(TerminalEventKind.OutOfLimit, "", end.ToUnixTimeMilliseconds());
            }
        }
    }

    private const long SameEnd = 10_000;

    /// A session of an agent beside Claude Code did something: its file may hold a new limit.
    private void ReadLimitsOf(string id)
    {
        if (_sessions.Find(id) is { Kind: SessionKind.Agent } session && session.Agent != AgentCatalog.ClaudeId
            && _settings.Environments.FirstOrDefault(environment => environment.Name == session.Environment) is { } environment)
        {
            _agentLimits.Read(environment);
        }
    }

    /// The environment and the session on screen are the ones to come back to: back in this environment,
    /// and when Aiko starts again. Written only when they change.
    private void KeepShown()
    {
        var shown = _sessions.Showing(_model.Environment, _model.Session(_sessions)?.Id);
        if (!ReferenceEquals(shown, _sessions))
        {
            _sessions = shown;
            Save();
        }
    }

    private void Save()
    {
        if (!_keepsNothing)
        {
            SettingsStore.SaveTerminal(_sessions);
        }
    }

    private readonly bool _keepsNothing;

    /// The shell a command line starts with. The window draws often and the search reads PATH, so
    /// it is looked for again only when a command line starts.
    private ShellLaunch Shell() => _shellFound ??= ShellLaunch.Find();

    private ShellLaunch? _shellFound;

    /// Words in a command line asked for a command: Claude Code proposes one under the field.
    private void Suggest(string words)
    {
        if (_model.Session(_sessions) is not { Kind: SessionKind.Shell } session)
        {
            return;
        }

        Ask(
            session,
            ShellAsk.Suggest(Shell().Name, session.Folder, words),
            answer => _panel.Editor.ShowSuggestion(words, answer is null ? null : ShellAsk.CommandIn(answer)));
    }

    /// One question to Claude Code with claude -p, in the limits of the session's environment (D-360).
    /// The answer comes back on the window's thread; null when Claude Code is not there or did not answer.
    private void Ask(TerminalSession session, string question, Action<string?> answered)
    {
        var environment = _settings.Environments.FirstOrDefault(one => one.Name == session.Environment);
        var home = ThisComputer.Home;
        var config = environment?.ConfigDirectories.FirstOrDefault() ?? ClaudeConfigFolder.Resolve(null, home);
        if (ClaudeLauncher.FindClaude() is not { } claude)
        {
            answered(null);
            return;
        }

        Task.Run(() => new ClaudeCli(claude).Ask(config, question, TimeSpan.FromSeconds(60)))
            .ContinueWith(task => _window.Dispatcher.BeginInvoke(() => answered(task.IsCompletedSuccessfully ? task.Result : null)), TaskScheduler.Default);
    }

    /// The language Claude Code answers in: the language of Aiko.
    private static string Language() =>
        System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? "Russian" : "English";

    private static string CommandLine(string program, IReadOnlyList<string> arguments) =>
        AgentLaunchPlan.WindowsLine(program, arguments);

    private static Dictionary<string, string?> Variables(AgentLaunchPlan plan) =>
        plan.Variables.ToDictionary(change => change.Name, change => change.Value, StringComparer.OrdinalIgnoreCase);
}
