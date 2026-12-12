using System.Windows;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The first run in the terminal window (D-394). Before the first environment there is no terminal
/// to open, so the same window comes with its own title bar and the checklist in the middle, one
/// step at a time. Finish hands the place over: this window closes where it stood, and the terminal
/// opens there with the environments just written.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
sealed class FirstRunHost
{
    private readonly TerminalPanel _panel = new();
    private readonly TerminalWindow _window;
    private SettingsPanel _settings;

    public FirstRunHost()
    {
        var screens = WorkAreas.All();
        _window = new TerminalWindow(_panel, WindowPlace.Inside(WindowPlace.Fit(SettingsStore.LoadTerminal().Window, screens), screens));
        SystemParameters.StaticPropertyChanged += OnScreenChanged;
        _panel.Show(Empty());
        _settings = NewSettings(null);
        _panel.ShowSettings(_settings);
        _window.Closing += (_, _) => _settings.Leave();

        // The keys of the checklist: Enter of the step in sight, ↑↓ between steps, as in the settings
        // of the terminal window. Without this the first run answered only to the mouse.
        _window.PreviewKeyDown += (_, e) => e.Handled |= _settings.KeyDownInWindow(e);
        _window.PreviewKeyUp += (_, e) => e.Handled |= _settings.KeyUpInWindow(e);
        _window.Closed += (_, _) =>
        {
            SystemParameters.StaticPropertyChanged -= OnScreenChanged;
            Closed?.Invoke();
        };
    }

    /// Raised after every change, so the tray, the island and direct mode follow it at once.
    public event Action? SettingsChanged;

    /// "Quit Aiko", from the checklist's own pages.
    public event Action? QuitAsked;

    /// Finish wrote the environments: the terminal takes the window.
    public event Action<string>? Finished;

    public event Action? Closed;

    public bool IsVisible => _window.IsVisible;

    public void Show()
    {
        _window.Show();
        _window.Activate();
    }

    public void Activate()
    {
        _window.Activate();
    }

    public void Close() => _window.Close();

    /// The screen became smaller while the first run is open, as the one of a virtual machine does: the
    /// window stays whole on it (D-616).
    private void OnScreenChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SystemParameters.WorkArea) || _window.WindowState != WindowState.Normal)
        {
            return;
        }

        var now = new WindowPlace(_window.Left, _window.Top, _window.Width, _window.Height, false);
        var place = WindowPlace.Inside(now, WorkAreas.All());
        if (place != now)
        {
            (_window.Left, _window.Top, _window.Width, _window.Height) = (place.Left, place.Top, place.Width, place.Height);
        }
    }

    private SettingsPanel NewSettings(ChecklistAnswers? answers)
    {
        var settings = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, answers);
        settings.SettingsChanged += () => SettingsChanged?.Invoke();
        settings.QuitRequested += () => QuitAsked?.Invoke();
        settings.FirstRunFinished += note => Finished?.Invoke(note);

        // A new language: the checklist is made again in it, with the answers given so far. The window
        // is inside the event of the old panel, so the new one comes after it.
        settings.LanguagePicked += given => _window.Dispatcher.BeginInvoke(() =>
        {
            settings.Leave();
            _settings = NewSettings(given);
            _panel.ShowSettings(_settings);
            SettingsChanged?.Invoke();
        });
        return settings;
    }

    /// A title bar with no environments yet: the window buttons and nothing to switch.
    private static TerminalView Empty() => new(
        [],
        null,
        [],
        string.Empty,
        null,
        string.Empty,
        MainView.NoSessions,
        null,
        null,
        DateTimeOffset.Now);
}
