using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Aiko.App;

/// A choice written as text (DESIGN, «Выбранное — в квадратных скобках»): «[день] месяц». The
/// chosen word is ink in brackets; the others are muted, grow brighter under the mouse and are
/// picked by a click. No underline, no ground. The scale switch at the right of a picture's head
/// line, the date of a card, a deck in a panel. Where it has less room than its words, as in the
/// panel of a card (D-579), the words go on the next line, flush with the first.
///
///     var scale = new BracketChoice([dayWord, monthWord], chosen: 0);
///     scale.Picked += index => ShowScale(index);
sealed class BracketChoice : WrapPanel
{
    /// The room between two words: a space of the mono type.
    public static readonly double WordGap = Tokens.Get<double>("WordGap");

    private readonly string _size;
    private readonly bool _clears;

    /// clears: a click on the chosen word takes the choice away, and Picked says -1. The date of a
    /// card can be none.
    public BracketChoice(IReadOnlyList<string> words, int chosen, string size = "TextSmall", bool clears = false)
    {
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        _size = size;
        _clears = clears;
        Words = words;
        Show(chosen);
    }

    public IReadOnlyList<string> Words { get; set; }

    /// Each word is a stop of the keyboard, and Space or Enter picks it: a choice on a page of
    /// settings, where Tab walks from block to block. A screen of the Office has keys of its own.
    public bool TakesKeyboard
    {
        get;
        init
        {
            field = value;
            Show(Chosen);
        }
    }

    /// The sign before each word, in the tone of the word, as the sign of an agent before its name.
    /// Null for a word with none.
    public Func<int, string, GlyphMark?>? Sign
    {
        get;
        init
        {
            field = value;
            Show(Chosen);
        }
    }

    public int Chosen { get; private set; }

    /// A word other than the chosen one was clicked: its place in Words; -1 when a choice that
    /// clears lost its word.
    public event Action<int>? Picked;

    /// Draws the words with another one chosen, as a key that changes the scale does.
    public void Show(int chosen)
    {
        Chosen = chosen;
        Children.Clear();
        for (var at = 0; at < Words.Count; at++)
        {
            var word = Word(at, at == chosen);
            if (at < Words.Count - 1)
            {
                word.Margin = new Thickness(0, 0, WordGap, 0);
            }

            Children.Add(word);
        }
    }

    /// The chosen word in brackets, the others as they are: for a text that is not a control, such
    /// as the selected deck in a head line, «[Aiko]».
    public static string Bracketed(string word, bool chosen) => chosen ? "[" + word + "]" : word;

    /// One word of a choice as a text: the chosen in brackets and ink, the others muted. Every
    /// choice among words draws its words here; a quiet label that can be chosen, as a column head,
    /// keeps the tone of a label.
    public static TextBlock Option(string word, bool chosen, string size = "TextSmall") =>
        Widgets.Text(Bracketed(word, chosen), size, Tone(chosen), FontWeights.Normal);

    /// The tone of a word of a choice, for a word inside a longer text.
    public static string Tone(bool chosen) => chosen ? "Ink" : "Muted";

    private FrameworkElement Word(int at, bool chosen)
    {
        var text = Drawn(at, chosen);
        if (TakesKeyboard)
        {
            return Stop(at, chosen, text);
        }

        if (chosen && !_clears)
        {
            return text;
        }

        var back = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = text };
        Hover.On(back);
        var picked = chosen ? -1 : at;
        back.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Show(picked);
            Picked?.Invoke(picked);
        };
        return back;
    }

    /// The word with its sign inside the brackets: «[✳ Claude]».
    private FrameworkElement Drawn(int at, bool chosen)
    {
        if (Sign?.Invoke(at, Tone(chosen)) is not { } sign)
        {
            return Option(Words[at], chosen, _size);
        }

        TextBlock Part(string words) => Widgets.Text(words, _size, Tone(chosen), FontWeights.Normal);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (chosen)
        {
            row.Children.Add(Part("["));
        }

        row.Children.Add(sign);
        row.Children.Add(Part(chosen ? Words[at] + "]" : Words[at]));
        return row;
    }

    /// The word as a button. The words are drawn anew after a pick, so the keyboard goes to the new
    /// word in the same place.
    private Button Stop(int at, bool chosen, FrameworkElement text)
    {
        return Widgets.TextStop(text, Words[at], chosen ? null : Pick);

        void Pick()
        {
            var hadKeyboard = Children[at].IsKeyboardFocused;
            Show(at);
            if (hadKeyboard)
            {
                Children[at].Focus();
            }

            Picked?.Invoke(at);
        }
    }
}
