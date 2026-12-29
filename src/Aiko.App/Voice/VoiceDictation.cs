using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// What the hint of a recording is made of: the session it starts in (D-313).
sealed record VoiceContext(string Folder, IReadOnlyList<string> Files);

/// Voice input of the terminal window: the press, the mic, the recogniser and the field.
///
/// The rules are the core's (VoiceInput, DictationText); this class only moves sound and text
/// between threads. The mic reads on its own thread, the recogniser runs on a worker, and every
/// change to the field happens on the window's thread. Nothing of it lives between recordings:
/// the mic is closed and the model is freed.
sealed class VoiceDictation
{
    /// The recogniser waits for this much sound before its first pass, and between passes when
    /// the last one came back at once (a pass over silence takes a few milliseconds with VAD).
    private static readonly TimeSpan FirstSound = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan Breath = TimeSpan.FromMilliseconds(250);

    private readonly IDictationField _input;
    private readonly Func<VoiceContext?> _context;
    private readonly Dispatcher _window;
    private readonly DispatcherTimer _tick;
    private readonly Stopwatch _listened = new();
    private VoiceState _state = VoiceState.For(false);
    private AppSettings _settings = AppSettings.Default;
    private Recording? _recording;
    private DictationText _text = DictationText.Empty;

    public VoiceDictation(IDictationField input, Func<VoiceContext?> context)
    {
        _input = input;
        _context = context;
        _window = input.Dispatcher;

        // Only while a recording goes on: the wave follows the sound and the clock counts.
        _tick = new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Render, (_, _) => Tick(), _window);
        _tick.Stop();

        input.VoicePressed += Press;
        input.VoiceCancelled += () => Cue(VoiceCue.Cancel);
        Show();
    }

    /// Opens the page of the settings where voice input is set up.
    public event Action? SettingsAsked
    {
        add => _input.VoiceSettingsAsked += value;
        remove => _input.VoiceSettingsAsked -= value;
    }

    /// Whether a dictation goes on now.
    public bool Listens => _state.Recording;

    /// The settings changed: voice input was turned on or off, or the engine changed.
    public void Use(AppSettings settings)
    {
        _settings = settings;
        if (!_state.Recording && _state.Phase != VoicePhase.Finishing)
        {
            _state = VoiceState.For(settings.VoiceInput);
        }

        Show();
    }

    /// The window closes: whatever was being said is dropped.
    public void Close()
    {
        if (_state.Phase != VoicePhase.Off)
        {
            Cue(VoiceCue.Cancel);
        }
    }

    private VoiceReadiness Readiness()
    {
        var ready = VoiceModel.Readiness(_settings.VoiceEngine, LocalModel, ModelDownload.Of(LocalModel).ModelBytes, VoiceKey.Stored);

        // A model on disk is no use without the program that reads it.
        return ready == VoiceReadiness.Ready && _settings.VoiceEngine == VoiceEngine.Local && !LocalEngines.Ready(LocalModel)
            ? VoiceReadiness.NeedsModel
            : ready;
    }

    private SpeechModel LocalModel => VoiceModel.Chosen(_settings.VoiceLocalModel);

    private void Press()
    {
        var before = _state.Phase;
        _state = VoiceInput.Next(_state, VoiceCue.Press, before == VoicePhase.Idle ? Readiness() : VoiceReadiness.Ready);

        if (before == VoicePhase.Idle && _state.Phase == VoicePhase.Warming)
        {
            Start();
        }
        else if (_state.Phase == VoicePhase.Finishing)
        {
            _recording?.Finish();
        }

        Show();
    }

    private void Cue(VoiceCue cue)
    {
        var before = _state.Phase;
        _state = VoiceInput.Next(_state, cue, VoiceReadiness.Ready);

        if (cue == VoiceCue.FirstSound && _state.Phase == VoicePhase.Listening && before == VoicePhase.Warming)
        {
            _listened.Restart();
        }

        if (_state.Phase == VoicePhase.Idle && before != VoicePhase.Idle)
        {
            // Esc, a lost mic, a refusal of OpenAI or the end: the recording is over either way. Only
            // Esc and a lost mic drop the words; a refusal keeps what came back before it (D-405).
            var dropped = !VoiceInput.KeepsText(cue);
            _recording?.Drop();
            _recording = null;
            _input.EndDictation(dropped ? null : _text.Text);
        }

        Show();
    }

    private void Start()
    {
        var context = _context();
        // InstalledUICulture is the language of Windows; CurrentUICulture follows Aiko's own.
        var language = VoiceHint.Language(_settings.VoiceLanguage, CultureInfo.InstalledUICulture.Name);
        var hint = context is null
            ? ""
            : VoiceHint.Build(context.Folder, BranchOf(context.Folder), context.Files, language);

        _text = DictationText.Empty;
        _input.BeginDictation();
        _recording = new Recording(this, _settings.VoiceEngine == VoiceEngine.OpenAI ? null : LocalModel, language, hint);
        if (!_recording.Open())
        {
            Cue(VoiceCue.NoMicrophone);
        }
    }

    private void Show()
    {
        _input.ShowVoice(VoiceInput.Line(_state, _listened.Elapsed, _settings.VoiceEngine), _state.Notice);
        var moving = _state.Recording;
        if (moving && !_tick.IsEnabled)
        {
            _tick.Start();
        }
        else if (!moving && _tick.IsEnabled)
        {
            _tick.Stop();
        }
    }

    private void Tick()
    {
        _input.PushLevel(_recording?.Level ?? 0);
        if (VoiceInput.TooLong(_state, _listened.Elapsed))
        {
            Log.Write("voice: the recording reached its longest and finished");
            Press();
            return;
        }

        Show();
    }

    // ---- what the worker and the mic report, brought to the window's thread ----

    private void Sounded(Recording from) => _window.BeginInvoke(() =>
    {
        if (from == _recording)
        {
            Cue(VoiceCue.FirstSound);
        }
    });

    private void Lost(Recording from) => _window.BeginInvoke(() =>
    {
        if (from == _recording)
        {
            Cue(VoiceCue.NoMicrophone);
        }
    });

    /// The words of a recording grew: from the computer or from OpenAI.
    private void Heard(Recording from, DictationText text, bool final) => _window.BeginInvoke(() =>
    {
        if (from != _recording)
        {
            return;
        }

        _text = text;
        _input.ShowDictation(_text);
        if (final)
        {
            Cue(VoiceCue.Finished);
        }
    });

    /// The recording could not go on. A later one may already run: only its own end counts.
    private void Gone(Recording from) => _window.BeginInvoke(() =>
    {
        if (from == _recording)
        {
            Cue(VoiceCue.Cancel);
        }
    });

    /// OpenAI refused: why, as a cue (D-405). The phrases it already sent back stay.
    private void Failed(Recording from, VoiceCue why) => _window.BeginInvoke(() =>
    {
        if (from == _recording)
        {
            Cue(why);
        }
    });

    private static string? BranchOf(string folder)
    {
        try
        {
            var dotGit = Path.Combine(folder, ".git");
            var gitFolder = File.Exists(dotGit) ? VoiceHint.GitFolder(File.ReadAllText(dotGit)) : dotGit;
            var head = gitFolder is null ? null : Path.Combine(folder, gitFolder, "HEAD");
            return head is not null && File.Exists(head) ? VoiceHint.Branch(File.ReadAllText(head)) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// One recording: the open mic and the worker that reads it. Dropped or finished, it is done;
    /// the next press makes a new one, so a late answer of an old one is easy to tell apart.
    /// model is the one that reads on this computer, null for OpenAI.
    private sealed class Recording(VoiceDictation owner, SpeechModel? model, string language, string hint)
    {
        private readonly Microphone _mic = new();
        private readonly VoiceMeter _meter = new(model?.Title ?? "OpenAI");
        private readonly CancellationTokenSource _dropped = new();
        private volatile bool _finishing;

        public double Level => _mic.Level;

        public bool Open()
        {
            _mic.FirstSound += () => owner.Sounded(this);
            _mic.Lost += () => owner.Lost(this);
            if (!_mic.Start())
            {
                _mic.Dispose();
                return false;
            }

            _ = model is null ? Task.Run(WorkWithOpenAI) : Task.Run(() => WorkOnComputer(model));
            return true;
        }

        /// The second press: the mic closes now, the worker reads what was said to the end.
        public void Finish()
        {
            _meter.Finishing();
            _finishing = true;
            _mic.Dispose();
        }

        public void Drop()
        {
            _dropped.Cancel();
            _mic.Dispose();
        }

        private void WorkOnComputer(SpeechModel chosen)
        {
            using var recognizer = LocalEngines.Open(chosen, language, hint);
            if (recognizer is null)
            {
                Log.Write($"voice input: the speech model did not load, {chosen.Id}");
                owner.Gone(this);
                return;
            }

            var text = DictationText.Empty;
            while (!_finishing && !_dropped.IsCancellationRequested)
            {
                var heard = _mic.Heard();
                if (heard.Length < Rate(FirstSound))
                {
                    Thread.Sleep(Breath);
                    continue;
                }

                var started = Stopwatch.StartNew();
                text = recognizer.Read(text, heard, last: false);
                _meter.Look();
                if (!_finishing && !_dropped.IsCancellationRequested)
                {
                    owner.Heard(this, text, final: false);
                }

                if (started.Elapsed < Breath)
                {
                    Thread.Sleep(Breath - started.Elapsed);
                }
            }

            if (!_dropped.IsCancellationRequested)
            {
                var heard = _mic.Heard();
                text = recognizer.Read(text, heard, last: true);
                _meter.Look();
                Log.Write(_meter.Line(heard.Length));
                owner.Heard(this, text, final: true);
            }
        }

        /// The sound goes to OpenAI as it comes, a tenth of a second at a time; the text comes back
        /// phrase by phrase (D-317).
        private async Task WorkWithOpenAI()
        {
            int? refused = null;
            await using var cloud = await CloudRecognizer.Open(hint, _dropped.Token, refused: status => refused = status).ConfigureAwait(false);
            if (cloud is null)
            {
                owner.Failed(this, VoiceInput.CloudCue(null, refused));
                return;
            }

            cloud.Changed += (done, reading) =>
            {
                if (!_dropped.IsCancellationRequested)
                {
                    owner.Heard(this, DictationText.Phrases(done, reading), final: false);
                }
            };

            var sent = 0;
            while (!_dropped.IsCancellationRequested && cloud.Problem is null)
            {
                var finishing = _finishing;
                var heard = _mic.Heard();
                if (heard.Length > sent)
                {
                    await cloud.Append(heard.AsSpan(sent)).ConfigureAwait(false);
                    sent = heard.Length;
                }

                if (finishing)
                {
                    break;
                }

                await Task.Delay(100).ConfigureAwait(false);
            }

            if (_dropped.IsCancellationRequested)
            {
                return;
            }

            var text = cloud.Problem is null ? await cloud.Finish().ConfigureAwait(false) : null;
            if (text is null)
            {
                owner.Failed(this, VoiceInput.CloudCue(cloud.Problem, null));
            }
            else
            {
                _meter.Look();
                Log.Write(_meter.Line(sent));
                owner.Heard(this, DictationText.Phrases(text, ""), final: true);
            }
        }

        private static int Rate(TimeSpan time) => (int)(16000 * time.TotalSeconds);
    }
}
