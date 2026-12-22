using System.Windows;
using System.Windows.Controls;
using Aiko.Core.Series;

namespace Aiko.App;

/// The account of one program on the page of an environment: a thin frame with its name in the line,
/// the facts as rows «name value», and under them quiet words with the pair of the account at the
/// right. Claude Code and every agent beside it have the same frame.
sealed class AccountFrame : ContentControl
{
    /// The column of the names.
    private const double NameWidth = 84;

    private readonly TitledFrame _frame = new();
    private readonly Grid _rows = new();
    private readonly TextBlock _said = new() { Style = SettingsStyles.Of("QuietHint") };
    private readonly ContentControl _pair = new() { Focusable = false, VerticalAlignment = VerticalAlignment.Top };
    private readonly ContentControl _sign = new() { Focusable = false, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, Tokens.Get<double>("Space6"), 0) };
    private readonly TextBlock _state = Value();

    public AccountFrame()
    {
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(NameWidth) });
        _rows.ColumnDefinitions.Add(new ColumnDefinition());
        _frame.Content = new StackPanel
        {
            Children = { _rows, new PairLine { Margin = new Thickness(0, Tokens.Get<double>("Space10"), 0, 0), Children = { _said, _pair } } },
        };
        Content = _frame;
    }

    /// The words in the line of the frame.
    public string Caption
    {
        set => _frame.Title = new TextBlock { Text = value, Style = SettingsStyles.Of("QuietHint") };
    }

    /// The words of the state, as they are now.
    internal string State => _state.Text;

    /// The quiet words under the rows, as they are now.
    internal string Said => _said.Text;

    /// The pair of the account, or nothing.
    public FrameworkElement? Offer
    {
        get => (FrameworkElement?)_pair.Content;
        set => _pair.Content = value;
    }

    /// A row «name value»; the value is filled by the page.
    public TextBlock Row(string name)
    {
        var value = Value();
        Put(name, value);
        return value;
    }

    /// The row of the sign-in: its state is a sign, as in every row (D-552), then the words.
    public void StateRow(string name)
    {
        var line = new DockPanel();
        DockPanel.SetDock(_sign, Dock.Left);
        line.Children.Add(_sign);
        line.Children.Add(_state);
        Put(name, line);
    }

    public void ShowState(bool signedIn, string words)
    {
        _sign.Content = SignMark.Create(signedIn ? StateSign.Done : StateSign.Open);
        _state.Text = words;
    }

    /// The words beside the pair.
    public void Say(string words, string tone = "QuietText")
    {
        _said.Text = words;
        _said.Foreground = Tokens.Brush(tone);
    }

    private void Put(string name, UIElement value)
    {
        var row = _rows.RowDefinitions.Count;
        _rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var words = new TextBlock { Text = name, Style = SettingsStyles.Of("RowHint") };
        Grid.SetRow(words, row);
        Grid.SetRow(value, row);
        Grid.SetColumn(value, 1);
        _rows.Children.Add(words);
        _rows.Children.Add(value);
    }

    private static TextBlock Value() => new() { Style = SettingsStyles.Of("RowHint"), Foreground = Tokens.Brush("Ink") };
}
