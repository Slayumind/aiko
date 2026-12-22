using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The settings of the terminal: the zoom, the notices, voice input, who recognises it, the model and the key (D-313, D-315, D-396).
public partial class TerminalPage : UserControl, IKeyedPage, IHeadedPage
{
    private static readonly AikoLanguage[] SpeechLanguages = [AikoLanguage.System, AikoLanguage.Russian, AikoLanguage.English];

    private static readonly VoiceEngine[] Engines = [VoiceEngine.Local, VoiceEngine.OpenAI];

    private static readonly long TotalMegabytes = VoiceModel.Megabytes(VoiceModel.Bytes);

    private AppSettings _settings = SettingsStore.Load();

    /// Filling the controls raises their events, and those events save. See GeneralPage.
    private bool _filling;
    private bool _failed;

    /// The engine the page shows: the one in the settings, or the one a snapshot asks for.
    private VoiceEngine _engine;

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
        RemoveKeyPair.Content = Keys.Pair(SettingsKeys.OpenAiKey(stored: true), _removeKey.Ask);
        OfferSave(open: true);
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

    Head IHeadedPage.Head => Heading;

    /// Raised after a change was saved, so the navigation can redraw its line under the item.
    public event Action? Saved;

    private void Fill()
    {
        _filling = true;
        VoiceOn.IsChecked = _settings.VoiceInput;
        _engine = SettingsScene.VoiceEngine ?? _settings.VoiceEngine;
        FillEngine();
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
        var choice = Choice(words, steps.IndexOf(WindowZoom.Read(_settings.WindowZoom)));
        choice.Picked += at => Save(settings => settings with { WindowZoom = steps[at] });
        ZoomSteps.Content = choice;
    }

    /// The language Whisper hears, as words in brackets.
    private void FillSpeech()
    {
        var choice = Choice(
            [Strings.LanguageSystem, Strings.LanguageRussian, Strings.LanguageEnglish],
            Math.Max(0, Array.IndexOf(SpeechLanguages, _settings.VoiceLanguage)));
        choice.Picked += at => Save(settings => settings with { VoiceLanguage = SpeechLanguages[at] });
        SpeechChoice.Content = choice;
    }

    /// Who recognises, as words in brackets.
    private void FillEngine()
    {
        var choice = Choice([Strings.VoiceLocalTitle, Strings.VoiceCloudTitle], Array.IndexOf(Engines, _engine));
        choice.Picked += at => PickEngine(Engines[at]);
        EngineChoice.Content = choice;
        ShowEngine();
    }

    private static BracketChoice Choice(IReadOnlyList<string> words, int chosen) =>
        new(words, chosen, "TextBody") { TakesKeyboard = true };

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

    private void PickEngine(VoiceEngine engine)
    {
        _engine = engine;
        Keys.Cancel();
        ShowEngine();
        Save(settings => settings with { VoiceEngine = engine });
        if (_settings.VoiceInput && engine == VoiceEngine.Local)
        {
            StartDownload();
        }
    }

    private void ShowEngine()
    {
        LocalPanel.Visibility = _engine == VoiceEngine.Local ? Visibility.Visible : Visibility.Collapsed;
        CloudPanel.Visibility = _engine == VoiceEngine.OpenAI ? Visibility.Visible : Visibility.Collapsed;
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
        var model = SettingsScene.Model ?? new ModelState(
            Ready: ModelDownload.ModelBytes == VoiceModel.Bytes, ModelDownload.Running, _failed, ModelDownload.Done);
        var failed = model is { Failed: true, Ready: false, Running: false };
        var done = VoiceModel.Megabytes(model.Done);

        // A download that stopped keeps what it has, and goes on from there.
        var part = model.Running || (!model.Ready && !failed && model.Done > 0);
        Track.Visibility = part ? Visibility.Visible : Visibility.Collapsed;
        if (part && Track.ActualWidth > 0)
        {
            TrackFill.Width = Track.ActualWidth * model.Done / VoiceModel.Bytes;
        }

        ModelLine.Text = model.Ready ? string.Format(Strings.VoiceModelReady, TotalMegabytes)
            : model.Running ? string.Format(Strings.VoiceModelDownloaded, done, TotalMegabytes)
            : failed ? Strings.VoiceModelFailed
            : model.Done > 0 ? string.Format(Strings.VoiceModelStopped, done, TotalMegabytes)
            : string.Format(Strings.VoiceModelWillDownload, TotalMegabytes);
        ModelLine.Foreground = Tokens.Brush(failed ? "Caution" : "Muted");
        ModelPair.Content = Keys.Pair(SettingsKeys.Model(model.Running, model.Ready), ModelAction);
    }

    // ---- the key ----

    /// A stored key is masked, with its removal beside it; with none there is the field and saving.
    private void ShowKey()
    {
        var stored = SettingsScene.Key is { } made ? (made.Length > 0 ? made : null) : VoiceKey.Load();
        KeyMask.Text = stored is null ? "" : VoiceModel.MaskKey(stored);
        StoredKey.Visibility = stored is null ? Visibility.Collapsed : Visibility.Visible;
        NewKey.Visibility = stored is null ? Visibility.Visible : Visibility.Collapsed;
    }

    /// Saving waits, quiet, while the field holds what is not a key.
    private void OfferSave(bool open)
    {
        var pair = SettingsKeys.OpenAiKey(stored: false);
        SaveKeyPair.Content = Keys.Pair(open ? pair : pair with { Tone = KeyTone.Closed }, SaveKey);
    }

    private void OnKeyBoxKey(object sender, KeyEventArgs e)
    {
        if (InputKeys.IsKey(e.Key, InputAction.Open))
        {
            SaveKey();
        }
    }

    /// Another letter in the field: what was wrong with the last try is over.
    private void OnKeyTyped(object sender, RoutedEventArgs e)
    {
        if (KeyProblem.Visibility == Visibility.Visible)
        {
            KeyProblem.Visibility = Visibility.Collapsed;
            OfferSave(open: true);
        }
    }

    /// Saves the key typed in the field. A key that does not fit stays there, to be put right.
    private void SaveKey()
    {
        if (VoiceModel.CleanKey(KeyBox.Password) is not { } key)
        {
            Problem(Strings.VoiceKeyBad);
            OfferSave(open: false);
            return;
        }

        if (!VoiceKey.Save(key))
        {
            Problem(Strings.VoiceKeyNotSaved);
            return;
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
