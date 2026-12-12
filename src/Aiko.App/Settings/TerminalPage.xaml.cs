using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The settings of the terminal: the zoom, the notices, voice input, who recognises it, the model and the key (D-313, D-315, D-396).
public partial class TerminalPage : UserControl, IKeyedPage
{
    private static readonly AikoLanguage[] SpeechLanguages = [AikoLanguage.System, AikoLanguage.Russian, AikoLanguage.English];

    private static readonly long TotalMegabytes = VoiceModel.Megabytes(VoiceModel.Bytes);

    private AppSettings _settings = SettingsStore.Load();

    /// Filling the controls raises their events, and those events save. See GeneralPage.
    private bool _filling;
    private bool _failed;

    private readonly SettingsQuestion _removeModel;
    private readonly SettingsQuestion _removeKey;

    public TerminalPage()
    {
        InitializeComponent();
        _removeModel = new SettingsQuestion(Keys, Strings.SettingsKeyRemoveModel, Strings.SettingsModelAsk, TotalMegabytes.ToString(System.Globalization.CultureInfo.CurrentCulture));
        _removeModel.Confirmed += () =>
        {
            ModelDownload.Remove();
            ShowModel();
        };
        ModelQuestionHost.Content = _removeModel;
        _removeKey = new SettingsQuestion(Keys, Strings.SettingsKeyRemoveKey, Strings.SettingsKeyAsk);
        _removeKey.Confirmed += RemoveKey;
        KeyQuestionHost.Content = _removeKey;
        Fill();
        Track.SizeChanged += (_, _) => ShowModel();

        // The download outlives the page; while the page is shown it follows it.
        Loaded += (_, _) =>
        {
            ModelDownload.Progress += OnProgress;
            ModelDownload.Ended += OnEnded;
        };
        Unloaded += (_, _) =>
        {
            ModelDownload.Progress -= OnProgress;
            ModelDownload.Ended -= OnEnded;
        };
    }

    public PageKeys Keys { get; } = new();

    /// Raised after a change was saved, so the navigation can redraw its line under the item.
    public event Action? Saved;

    private void Fill()
    {
        _filling = true;
        VoiceOn.IsChecked = _settings.VoiceInput;
        var engine = SettingsScene.VoiceEngine ?? _settings.VoiceEngine;
        Local.IsChecked = engine == VoiceEngine.Local;
        Cloud.IsChecked = engine == VoiceEngine.OpenAI;
        FillSpeech();
        FillZoom();
        Sound.IsChecked = _settings.NotifySound;
        _filling = false;

        ShowModel();
        ShowKey();
    }

    // ---- the notices ----

    private void OnNotifyChanged(object sender, RoutedEventArgs e)
    {
        Save(settings => settings with { NotifySound = Sound.IsChecked == true });
    }

    /// One word per step of WindowZoom, in the order of the steps, the chosen one in brackets.
    private void FillZoom()
    {
        var steps = WindowZoom.Steps.ToList();
        var words = steps.Select(step => string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.ZoomStep, step)).ToList();
        var choice = new BracketChoice(words, steps.IndexOf(WindowZoom.Read(_settings.WindowZoom)));
        choice.Picked += at => Save(settings => settings with { WindowZoom = steps[at] });
        ZoomSteps.Content = choice;
    }

    /// The language Whisper hears, as words in brackets.
    private void FillSpeech()
    {
        var choice = new BracketChoice(
            [Strings.LanguageSystem, Strings.LanguageRussian, Strings.LanguageEnglish],
            Math.Max(0, Array.IndexOf(SpeechLanguages, _settings.VoiceLanguage)));
        choice.Picked += at => Save(settings => settings with { VoiceLanguage = SpeechLanguages[at] });
        SpeechChoice.Content = choice;
    }

    /// The change goes to what the file holds now, not to the copy the page read when it opened:
    /// the terminal window may have changed its zoom or its header since.
    private void Save(Func<AppSettings, AppSettings> change)
    {
        if (_filling)
        {
            return;
        }

        _settings = SettingsStore.Change(change);
        Saved?.Invoke();
    }

    /// Turning voice on with the computer chosen starts the download: that is the first time
    /// voice is turned on (D-313), and the size was on the page before the tick.
    private void OnVoiceChanged(object sender, RoutedEventArgs e)
    {
        Save(settings => settings with { VoiceInput = VoiceOn.IsChecked == true });
        if (!_filling && _settings.VoiceInput && _settings.VoiceEngine == VoiceEngine.Local)
        {
            StartDownload();
        }
    }

    private void OnEngineChanged(object sender, RoutedEventArgs e)
    {
        Save(settings => settings with { VoiceEngine = Cloud.IsChecked == true ? VoiceEngine.OpenAI : VoiceEngine.Local });
        if (!_filling && _settings.VoiceInput && _settings.VoiceEngine == VoiceEngine.Local)
        {
            StartDownload();
        }

        ShowKey();
    }

    // ---- the model ----

    private void StartDownload()
    {
        _failed = false;
        ModelDownload.Start();
        ShowModel();
    }

    /// Stops a download or starts one; a model that is here goes only after its question.
    private void ModelAction()
    {
        if (ModelDownload.Running)
        {
            ModelDownload.Stop();
        }
        else if (ModelDownload.ModelBytes == VoiceModel.Bytes)
        {
            _removeModel.Ask();
            return;
        }
        else
        {
            StartDownload();
        }

        ShowModel();
    }

    private void OnProgress(long bytes) => Dispatcher.BeginInvoke(ShowModel);

    private void OnEnded(string? problem) => Dispatcher.BeginInvoke(() =>
    {
        _failed = problem is not null and not "stopped";
        ShowModel();
    });

    /// One line and one button: what the model is now and the thing to do with it.
    private void ShowModel()
    {
        var ready = ModelDownload.ModelBytes == VoiceModel.Bytes;
        var running = ModelDownload.Running;
        var done = VoiceModel.Megabytes(ModelDownload.Done);

        Track.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        if (running && Track.ActualWidth > 0)
        {
            TrackFill.Width = Track.ActualWidth * ModelDownload.Done / VoiceModel.Bytes;
        }

        ModelLine.Text = ready ? string.Format(Strings.VoiceModelReady, TotalMegabytes)
            : running ? string.Format(Strings.VoiceModelDownloaded, done, TotalMegabytes)
            : _failed ? Strings.VoiceModelFailed
            : ModelDownload.Done > 0 ? string.Format(Strings.VoiceModelStopped, done, TotalMegabytes)
            : string.Format(Strings.VoiceModelWillDownload, TotalMegabytes);
        ModelPair.Content = Keys.Pair(SettingsKeys.Model(running, ready), ModelAction);
    }

    // ---- the key ----

    private void ShowKey()
    {
        KeyPanel.Visibility = Cloud.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        var stored = VoiceKey.Load();
        KeyMask.Text = stored is null ? "" : VoiceModel.MaskKey(stored);
        KeyMask.Visibility = stored is null ? Visibility.Collapsed : Visibility.Visible;
        KeyBox.Visibility = stored is null ? Visibility.Visible : Visibility.Collapsed;
        KeyPairHost.Content = Keys.Pair(SettingsKeys.OpenAiKey(stored is not null), KeyAction);
    }

    private void OnKeyBoxKey(object sender, KeyEventArgs e)
    {
        if (InputKeys.IsKey(e.Key, InputAction.Open))
        {
            KeyAction();
        }
    }

    /// Saves the key typed in the field; a stored key goes only after its question.
    private void KeyAction()
    {
        KeyProblem.Visibility = Visibility.Collapsed;
        if (VoiceKey.Stored)
        {
            _removeKey.Ask();
            return;
        }

        if (VoiceModel.CleanKey(KeyBox.Password) is not { } key)
        {
            Problem(Strings.VoiceKeyBad);
        }
        else if (!VoiceKey.Save(key))
        {
            Problem(Strings.VoiceKeyNotSaved);
        }

        KeyBox.Clear();
        ShowKey();
        Saved?.Invoke();
    }

    private void RemoveKey()
    {
        VoiceKey.Remove();
        ShowKey();
        Saved?.Invoke();
    }

    private void Problem(string text)
    {
        KeyProblem.Text = text;
        KeyProblem.Visibility = Visibility.Visible;
    }
}
