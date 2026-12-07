using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Aiko.App;

/// A choice written as text (DESIGN, «Выбранное — в квадратных скобках»): «[день] месяц». The
/// chosen word is ink in brackets; the others are muted, grow brighter under the mouse and are
/// picked by a click. No underline, no ground. The scale switch at the right of a picture's head
/// line, the date of a card, a deck in a panel.
///
///     var scale = new BracketChoice([dayWord, monthWord], chosen: 0);
///     scale.Picked += index => ShowScale(index);
sealed class BracketChoice : StackPanel
{
    /// The room between two words: a space of the mono type.
    public const double WordGap = 8;

    private readonly string _size;

    public BracketChoice(IReadOnlyList<string> words, int chosen, string size = "TextSmall")
    {
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        _size = size;
        Words = words;
        Show(chosen);
    }

    public IReadOnlyList<string> Words { get; }

    public int Chosen { get; private set; }

    /// A word other than the chosen one was clicked: its place in Words.
    public event Action<int>? Picked;

    /// Draws the words with another one chosen, as a key that changes the scale does.
    public void Show(int chosen)
    {
        Chosen = chosen;
        Children.Clear();
        for (var at = 0; at < Words.Count; at++)
        {
            var word = Word(at, at == chosen);
            if (at > 0)
            {
                word.Margin = new Thickness(WordGap, 0, 0, 0);
            }

            Children.Add(word);
        }
    }

    /// The chosen word in brackets, the others as they are: for a text that is not a control, such
    /// as the selected deck in a head line, «[Aiko]».
    public static string Bracketed(string word, bool chosen) => chosen ? "[" + word + "]" : word;

    private FrameworkElement Word(int at, bool chosen)
    {
        var text = Widgets.Text(Bracketed(Words[at], chosen), _size, chosen ? "Ink" : "Muted", FontWeights.Normal);
        if (chosen)
        {
            return text;
        }

        var back = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = text };
        Hover.On(back);
        back.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Show(at);
            Picked?.Invoke(at);
        };
        return back;
    }
}
