using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The glitches of the names of the environment shown as its limit runs out (D-614): the names
/// of the folders and sessions in the list and the title over the terminal. The core says what
/// breaks (LimitGlitch); this draws it. The clock runs only while a step of the limit is reached,
/// motion is on, a name is on the screen and the window is not minimized, so a window nobody sees
/// and a calm one do nothing.
sealed class LimitGlitches
{
    private readonly List<Entry> _entries = [];
    private readonly Random _random = new();
    private readonly DispatcherTimer _timer;
    private LimitStep _step;
    private IReadOnlyList<(int Text, int Letter)> _kept = [];
    private bool _keptStale = true;

    /// For a snapshot: every name shows a glitch at once, the kinds in turn (AIKO_TRY_GLITCH).
    internal static bool TryShow { get; set; }

    private int _shown;

    /// Whether the window is on screen: minimized, the clock stands.
    public bool InView
    {
        get => _inView;
        set
        {
            _inView = value;
            Run();
        }
    }

    private bool _inView = true;

    /// For the checks: whether the clock runs.
    internal bool Runs => _timer.IsEnabled;

    private sealed record Entry(TextBlock Block, string Text, bool Whole)
    {
        public Dictionary<int, char> Kept { get; } = [];
    }

    public LimitGlitches()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(LimitGlitch.Tick) };
        _timer.Tick += (_, _) => OnTick();
    }

    /// The step of the environment shown.
    public void Set(LimitStep step)
    {
        if (step == _step)
        {
            return;
        }

        _step = step;
        _keptStale = true;
        Run();
    }

    /// A name that may break while it is on the screen. Whole: the name of the session chosen,
    /// which never keeps a broken letter. A list drawn anew drops its old names by their unload.
    public void Add(TextBlock block, bool whole = false)
    {
        var entry = new Entry(block, block.Text, whole);
        void Join()
        {
            if (!_entries.Contains(entry))
            {
                _entries.Add(entry);
                _keptStale = true;
                Run();
            }
        }

        // A snapshot draws its names without loading them: the door draws the glitch at once.
        if (TryShow && entry.Text.Length > 1)
        {
            var kind = (GlitchKind)(_shown++ % 3);
            Draw(entry, new Glitch(0, 0, Math.Min(3, entry.Text.Length), kind, 0, LimitGlitch.Noise(3, _random)));
        }

        block.Loaded += (_, _) => Join();
        block.Unloaded += (_, _) =>
        {
            _entries.Remove(entry);
            _keptStale = true;
            Run();
        };
        if (block.IsLoaded)
        {
            Join();
        }
    }

    private void Run()
    {
        var on = LimitGlitch.Every(_step) is not null && Motion.IsOn && _inView && _entries.Count > 0;
        if (on && !_timer.IsEnabled)
        {
            _timer.Start();
        }
        else if (!on && _timer.IsEnabled)
        {
            _timer.Stop();
        }

        if (!on)
        {
            foreach (var entry in _entries.Where(entry => entry.Kept.Count > 0))
            {
                entry.Kept.Clear();
                Draw(entry, null);
            }
        }
    }

    private void OnTick()
    {
        var texts = _entries.Select(entry => entry.Text).ToList();
        if (_keptStale)
        {
            _keptStale = false;
            var whole = Enumerable.Range(0, _entries.Count).Where(at => _entries[at].Whole).ToHashSet();
            _kept = LimitGlitch.KeptLetters(_step, texts, whole, _random);
            foreach (var entry in _entries)
            {
                entry.Kept.Clear();
            }

            foreach (var (text, letter) in _kept)
            {
                _entries[text].Kept[letter] = LimitGlitch.Noise(1, _random)[0];
            }

            foreach (var entry in _entries)
            {
                Draw(entry, null);
            }
        }

        // The letters that stay broken tremble now and then.
        foreach (var entry in _entries.Where(entry => entry.Kept.Count > 0 && _random.Next(4) == 0))
        {
            foreach (var letter in entry.Kept.Keys.ToList())
            {
                entry.Kept[letter] = LimitGlitch.Noise(1, _random)[0];
            }

            Draw(entry, null);
        }

        if (LimitGlitch.Next(_step, texts, _random) is { } glitch)
        {
            var entry = _entries[glitch.Text];
            Draw(entry, glitch);
            var back = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(glitch.Milliseconds) };
            back.Tick += (_, _) =>
            {
                back.Stop();
                Draw(entry, null);
            };
            back.Start();
        }
    }

    /// The text of the entry with its broken letters and the glitch of this moment, if any.
    private static void Draw(Entry entry, Glitch? glitch)
    {
        var block = entry.Block;
        var text = entry.Text;
        block.Inlines.Clear();
        var plain = new System.Text.StringBuilder();
        for (var at = 0; at < text.Length; at++)
        {
            var inGlitch = glitch is not null && at >= glitch.From && at < glitch.From + glitch.Length;
            if (!inGlitch && !entry.Kept.ContainsKey(at))
            {
                plain.Append(text[at]);
                continue;
            }

            Flush(block, plain);
            if (entry.Kept.TryGetValue(at, out var noise))
            {
                block.Inlines.Add(new Run(noise.ToString()));
                continue;
            }

            switch (glitch!.Kind)
            {
                case GlitchKind.Swap:
                    block.Inlines.Add(new Run(glitch.Noise[at - glitch.From].ToString()));
                    break;
                case GlitchKind.Flicker:
                    block.Inlines.Add(new Run(text[at].ToString()) { Foreground = Faded(block.Foreground, at % 2 == 0 ? 0 : 0.25) });
                    break;
                default:
                    block.Inlines.Add(new InlineUIContainer(Slice(block, text[at])) { BaselineAlignment = BaselineAlignment.TextBottom });
                    break;
            }
        }

        Flush(block, plain);
    }

    private static void Flush(TextBlock block, System.Text.StringBuilder plain)
    {
        if (plain.Length > 0)
        {
            block.Inlines.Add(new Run(plain.ToString()));
            plain.Clear();
        }
    }

    private static Brush Faded(Brush brush, double opacity) =>
        brush is SolidColorBrush solid ? new SolidColorBrush(solid.Color) { Opacity = opacity } : Brushes.Transparent;

    /// A letter moved aside, with a crimson and a mint copy at its edges (Keyline).
    private static Grid Slice(TextBlock block, char letter)
    {
        var shift = (letter % 2 == 0) ? 3 : -3;
        var grid = new Grid { ClipToBounds = false };
        foreach (var (token, x) in new[] { ("Pulse", shift - 2), ("Positive", shift + 2) })
        {
            grid.Children.Add(Copy(block, letter, Tokens.Brush(token), x, 0.8));
        }

        grid.Children.Add(Copy(block, letter, block.Foreground, shift, 1));
        return grid;
    }

    private static TextBlock Copy(TextBlock block, char letter, Brush brush, double x, double opacity) => new()
    {
        Text = letter.ToString(),
        FontFamily = block.FontFamily,
        FontSize = block.FontSize,
        FontWeight = block.FontWeight,
        Foreground = brush,
        Opacity = opacity,
        RenderTransform = new TranslateTransform(x, 0),
    };
}
