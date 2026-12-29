using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Aiko.App;

/// The head of a screen (Keyline .kx-head): Oswald SemiBold in capitals, with the letters drawn a
/// little closer by HeadTracking. It is the only place of the window that writes in capitals; the
/// text itself stays in normal case in strings.json.
///
/// WPF has no room between letters for a TextBlock, so the head draws its own glyph runs. The lines
/// are balanced, as text-wrap: balance does on the web: a head of two lines gets two lines of near
/// the same width, not one long line and one short word.
internal sealed class Head : FrameworkElement
{
    // A head is HeadNarrow in a window of 320 px, HeadSize from 1000 px, and grows in a line between.
    private const double NarrowWindow = 320;
    private const double WideWindow = 1000;

    private static readonly Lazy<GlyphTypeface> Face = new(LoadFace);

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(Head),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(Head),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly List<string> _lines = [];
    private Window? _window;

    public Head()
    {
        Loaded += (_, _) => Follow(Window.GetWindow(this));
        Unloaded += (_, _) => Follow(null);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// Ink when not set.
    public Brush? Foreground
    {
        get => (Brush?)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// The small head of a panel or a column: HeadSmall, whatever the width of the window. A column
    /// that grows past its threshold sets it again, and the head measures anew.
    public bool Small
    {
        get => _small;
        set
        {
            if (_small != value)
            {
                _small = value;
                InvalidateMeasure();
                InvalidateVisual();
            }
        }
    }

    private bool _small;

    /// A name typed by a person, such as the title of a card, keeps its own case.
    public bool Plain { get; init; }

    /// As high as its capitals and as wide as its letters, as text-box: trim-both cap alphabetic does:
    /// the room around the head is then the room the eye sees.
    public bool Trimmed { get; init; }

    /// The size of the letters for a window of this width.
    public static double SizeFor(double windowWidth, bool small)
    {
        if (small)
        {
            return Tokens.Get<double>("HeadSmall");
        }

        var narrow = Tokens.Get<double>("HeadNarrow");
        var wide = Tokens.Get<double>("HeadSize");
        var share = Math.Clamp((windowWidth - NarrowWindow) / (WideWindow - NarrowWindow), 0, 1);
        return Math.Round(narrow + (wide - narrow) * share);
    }

    /// The width of the window that a picture shows: a part drawn with no window has nothing to follow.
    internal static double WidthForSnapshot { get; set; } = WideWindow;

    private double FontSize => SizeFor(_window?.ActualWidth ?? WidthForSnapshot, Small);

    private double LineHeight => FontSize * Tokens.Get<double>("HeadShare");

    /// From the baseline of the last line down to the bottom of the head: a word beside the head,
    /// set on the same bottom and lifted by this much less its own room under the baseline, stands
    /// on the baseline of the head (.kx-headline, align-items: last baseline).
    public double BelowBaseline => LineHeight - ToBaseline;

    /// From the top of a line down to its baseline.
    private double ToBaseline
    {
        get
        {
            // As CSS does: the whole height of the face (ascent and descent) is centred in the line.
            var face = Face.Value;
            return (LineHeight - face.Height * FontSize) / 2 + face.Baseline * FontSize;
        }
    }

    /// The room over the capitals of the first line that a trimmed head leaves out.
    private double Over => Trimmed ? ToBaseline - Face.Value.CapsHeight * FontSize : 0;

    private string Shown => Plain ? Text : Text.ToUpper(CultureInfo.CurrentUICulture);

    protected override Size MeasureOverride(Size available)
    {
        var words = Shown.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _lines.Clear();
        _lines.AddRange(Balance(words, available.Width));
        if (_lines.Count == 0)
        {
            return default;
        }

        // The tracking after the last letter is not a part of the word.
        var width = _lines.Max(LineWidth) - (Trimmed ? Tokens.Get<double>("HeadTracking") * FontSize : 0);
        return new Size(width, _lines.Count * LineHeight - (Trimmed ? Over + BelowBaseline : 0));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var brush = Foreground ?? Tokens.Brush("Ink");
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var i = 0; i < _lines.Count; i++)
        {
            if (Run(_lines[i], i, dpi) is { } run)
            {
                dc.DrawGlyphRun(brush, run);
            }
        }
    }

    /// The fewest lines that fit, then the narrowest width that keeps that many lines.
    private List<string> Balance(string[] words, double width)
    {
        var lines = Wrap(words, width);
        if (lines.Count < 2)
        {
            return lines;
        }

        var (low, high) = (lines.Max(LineWidth) / 2, lines.Max(LineWidth));
        while (high - low > 1)
        {
            var middle = (low + high) / 2;
            if (Wrap(words, middle).Count > lines.Count)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return Wrap(words, high);
    }

    private List<string> Wrap(string[] words, double width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in words)
        {
            var longer = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && LineWidth(longer) > width)
            {
                lines.Add(line);
                line = word;
            }
            else
            {
                line = longer;
            }
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    private double LineWidth(string line) => line.Sum(Advance);

    private double Advance(char letter)
    {
        var face = Face.Value;
        var glyph = face.CharacterToGlyphMap.TryGetValue(letter, out var found) ? found : (ushort)0;
        return face.AdvanceWidths[glyph] * FontSize + Tokens.Get<double>("HeadTracking") * FontSize;
    }

    private GlyphRun? Run(string line, int index, double pixelsPerDip)
    {
        if (line.Length == 0)
        {
            return null;
        }

        var face = Face.Value;
        var glyphs = line.Select(letter => face.CharacterToGlyphMap.TryGetValue(letter, out var glyph) ? glyph : (ushort)0).ToList();
        var advances = line.Select(Advance).ToList();
        // The baseline sits on a whole pixel of the screen, so the letters stay sharp at 150 %.
        var baseline = Math.Round((index * LineHeight + ToBaseline - Over) * pixelsPerDip) / pixelsPerDip;
        return new GlyphRun(face, 0, false, FontSize, (float)pixelsPerDip, glyphs, new Point(0, baseline),
            advances, null, null, null, null, null, null);
    }

    private void Follow(Window? window)
    {
        if (_window is not null)
        {
            _window.SizeChanged -= OnWindowSized;
        }

        _window = window;
        if (_window is not null)
        {
            _window.SizeChanged += OnWindowSized;
            InvalidateMeasure();
        }
    }

    private void OnWindowSized(object sender, SizeChangedEventArgs e)
    {
        if (!Small && e.WidthChanged)
        {
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    private static GlyphTypeface LoadFace()
    {
        var family = new FontFamily(new Uri("pack://application:,,,/"), "/Aiko.App;component/Assets/Fonts/#Oswald SemiBold");
        var weight = FontWeight.FromOpenTypeWeight((int)Tokens.Get<double>("HeadWeight"));
        var typeface = new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal);
        return typeface.TryGetGlyphTypeface(out var face)
            ? face
            : throw new InvalidOperationException("Oswald SemiBold is not in the build: the head cannot be drawn.");
    }
}
