using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// A strip over the input that says one thing: its name in the gap of the line and quiet words under
/// it. The colour of the line is the state: Caution waits for the person, Destructive is a problem,
/// Hairline is only said.
sealed class WordStrip
{
    private readonly TextBlock _title = Widgets.Text("", "TextSmall", "Ink", FontWeights.Normal);
    private readonly TextBlock _text = Widgets.Text("", "TextSmall", "Muted", FontWeights.Normal);

    public WordStrip()
    {
        _text.TextWrapping = TextWrapping.Wrap;
        _text.VerticalAlignment = VerticalAlignment.Top;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        Frame = NewFrame();
        Frame.Title = _title;
        Frame.Content = _text;
    }

    public TitledFrame Frame { get; }

    /// The frame of every strip over the input, not shown yet.
    public static TitledFrame NewFrame() => new()
    {
        Padding = new Thickness(14, 8, 14, 10),
        Margin = new Thickness(Tokens.Get<double>("Space20"), Tokens.Get<double>("Space14"), Tokens.Get<double>("Space20"), 0),
        Visibility = Visibility.Collapsed,
    };

    public void Say(string title, string text, string line)
    {
        _title.Text = title;
        _text.Text = text;
        Frame.Line = Tokens.Brush(line);
        Frame.Visibility = Visibility.Visible;
    }

    public void Hide() => Frame.Visibility = Visibility.Collapsed;
}
