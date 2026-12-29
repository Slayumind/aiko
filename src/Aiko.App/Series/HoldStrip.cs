using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Aiko.Core;

namespace Aiko.App;

/// The red strip that asks before a delete (D-552, D-555): a red frame with «Удалить навсегда» in
/// a gap of its top line, and plain words inside of what goes and what stays. The names in the
/// words are ink. Holding Space or the red pair fills it from the left (HoldFill); half a second and
/// Confirmed is raised. In a card or release window it stands over the keys line, on a screen in the
/// right panel at the selected thing.
///
///     var strip = new HoldStrip(Strings.CardDeleteWords, "«" + card.Title + "»");
///     strip.Confirmed += () => Delete(card);
///     // keys line: new KeyAction(KeyPairs.HoldToDelete, strip.Press, strip.Release)
sealed partial class HoldStrip : ContentControl
{
    private readonly HoldFill _fill;
    private readonly TextBlock _caption;
    private readonly TextBlock _text;
    private readonly StackPanel _body = new();

    /// words: the text of the strip, with {0}, {1} and on for the names, which are drawn in ink.
    public HoldStrip(string words, params string[] names)
        : this(new HoldFill(), words, names)
    {
    }

    /// The same with a fill of the caller's, for a check with its own clock.
    public HoldStrip(HoldFill fill, string words, params string[] names)
        : this(fill, ready: false, words, names)
    {
    }

    /// The green strip of a step that is a decision, not a danger: the ship of a release (D-591).
    /// It shows while the key is held and fills as the red one does.
    public static HoldStrip Ready(string caption, string words, params string[] names) =>
        new(new HoldFill(), ready: true, words, names) { Caption = caption };

    private HoldStrip(HoldFill fill, bool ready, string words, string[] names)
    {
        if (ready)
        {
            fill.Background = Tokens.Brush("ReadyHold");
        }

        _fill = fill;
        _fill.Confirmed += () =>
        {
            OpenQuestion.Leave(this);
            Confirmed?.Invoke();
        };
        _caption = Widgets.Text(Strings.HoldStripCaption, "TextSmall", ready ? "Positive" : "Destructive", FontWeights.Normal);
        _caption.TextTrimming = TextTrimming.CharacterEllipsis;
        _text = Widgets.Text("", "TextSmall", "Muted", FontWeights.Normal);
        _text.TextWrapping = TextWrapping.Wrap;
        _text.LineHeight = Tokens.Get<double>("TextSmall") * Tokens.Get<double>("LineShare");
        SetWords(words, names);
        _body.Children.Add(_text);

        Content = new TitledFrame
        {
            Line = Tokens.Brush(ready ? "Positive" : "Destructive"),
            Title = _caption,
            Backdrop = _fill,
            Content = _body,
            Padding = new Thickness(14, 8, 14, 10),
        };
        IsTabStop = false;
        FocusVisualStyle = null;
        Focusable = !ready;
        if (!ready)
        {
            // The green strip only shows a hold that runs already; the red one asks and waits.
            IsVisibleChanged += (_, _) => Ask();
        }
    }

    /// The question holds the window while it is in sight (OpenQuestion). A strip that stayed after its
    /// answer is asked again with this.
    public void Ask()
    {
        if (IsVisible)
        {
            OpenQuestion.Take(this);
        }
        else
        {
            OpenQuestion.Leave(this);
        }
    }

    /// The words in the gap of the top line, «Удалить навсегда» unless a question names its own
    /// step, as the settings do: «Начать заново».
    public string Caption
    {
        get => _caption.Text;
        set => _caption.Text = value;
    }

    /// The words of the strip drawn anew, for a question whose names change while it is closed.
    public void SetWords(string words, params string[] names)
    {
        _text.Inlines.Clear();
        foreach (var inline in Words(words, names))
        {
            _text.Inlines.Add(inline);
        }
    }

    /// A part under the words, such as a tick box of a question in the settings.
    public void Add(UIElement part) => _body.Children.Add(part);

    /// The hold lasted its time: the step is to be done.
    public event Action? Confirmed;

    /// Enter or the red pair went down.
    public void Press() => _fill.Press();

    /// Enter or the red pair went up, or Esc.
    public void Release() => _fill.Release();

    /// The words cut at their holes: the plain parts muted, the names ink.
    private static IEnumerable<Inline> Words(string words, string[] names)
    {
        var at = 0;
        foreach (Match hole in Hole().Matches(words))
        {
            if (hole.Index > at)
            {
                yield return new Run(words[at..hole.Index]);
            }

            var index = int.Parse(hole.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            yield return new Run(index < names.Length ? names[index] : hole.Value) { Foreground = Tokens.Brush("Ink") };
            at = hole.Index + hole.Length;
        }

        if (at < words.Length)
        {
            yield return new Run(words[at..]);
        }
    }

    [GeneratedRegex(@"\{(\d+)\}")]
    private static partial Regex Hole();
}
