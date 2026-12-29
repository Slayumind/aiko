using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The account of one program on the page of an environment: a thin frame with its name in the line,
/// the facts as rows «name value», and under them quiet words with the pair of the account at the
/// right. Claude Code and every agent beside it have the same frame.
sealed class AccountFrame : ContentControl
{
    /// The column of the names.
    private const double NameWidth = 84;

    /// A frame narrower than this has the value under its name: beside it a word would break in the middle.
    private const double Beside = 300;

    private readonly TitledFrame _frame = new();
    private readonly Grid _rows = new();
    private readonly List<(TextBlock Name, FrameworkElement Value)> _facts = [];
    private bool _under;
    private readonly TextBlock _said = new() { Style = SettingsStyles.Of("QuietHint") };
    private readonly ContentControl _pair = new() { Focusable = false, VerticalAlignment = VerticalAlignment.Top };
    private readonly ContentControl _sign = new() { Focusable = false, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, Tokens.Get<double>("Space6"), 0) };
    private readonly TextBlock _state = Value();
    private readonly PairLine _foot;

    public AccountFrame()
    {
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(NameWidth) });
        _rows.ColumnDefinitions.Add(new ColumnDefinition());
        _foot = new PairLine { Margin = new Thickness(0, Tokens.Get<double>("Space10"), 0, 0), Children = { _said, _pair } };
        _frame.Content = new StackPanel { Children = { _rows, _foot } };
        Content = _frame;
        SizeChanged += (_, e) =>
        {
            if (e.NewSize.Width < Beside != _under)
            {
                _under = !_under;
                _facts.ForEach(Place);
            }
        };
        ShowFoot();
    }

    /// Whose account it is, in the line of the frame: the sign of the agent and «аккаунт Claude».
    public AgentDescription Agent
    {
        set
        {
            var caption = new StackPanel { Orientation = Orientation.Horizontal };
            if (AgentSign.BeforeName(value.Id, "Muted") is { } sign)
            {
                caption.Children.Add(sign);
            }

            caption.Children.Add(new TextBlock { Text = string.Format(Strings.SectionAccountOf, value.Name), Style = SettingsStyles.Of("QuietHint") });
            _frame.Title = caption;
        }
    }

    /// The words of the state, as they are now.
    internal string State => _state.Text;

    /// The quiet words under the rows, as they are now.
    internal string Said => _said.Text;

    /// The pair of the account, or nothing.
    public FrameworkElement? Offer
    {
        get => (FrameworkElement?)_pair.Content;
        set
        {
            _pair.Content = value;
            ShowFoot();
        }
    }

    /// A row «name value»; the value is filled by the page.
    public TextBlock Row(string name)
    {
        var value = Value();
        Put(name, value);
        return value;
    }

    /// The value of a row; with nothing to say the row is not drawn.
    public void Fill(TextBlock value, string words)
    {
        value.Text = words;
        value.Visibility = words.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _facts.Find(fact => fact.Value == value).Name.Visibility = value.Visibility;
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
        ShowFoot();
    }

    /// The line of the words and the pair takes its room only with one of them there.
    private void ShowFoot() =>
        _foot.Visibility = _said.Text.Length > 0 || Offer is not null ? Visibility.Visible : Visibility.Collapsed;

    /// A fact has two rows of the grid: its name with the value beside it, and the value under it.
    private void Put(string name, FrameworkElement value)
    {
        _rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var fact = (Name: new TextBlock { Text = name, Style = SettingsStyles.Of("RowHint") }, Value: value);
        _facts.Add(fact);
        _rows.Children.Add(fact.Name);
        _rows.Children.Add(value);
        Place(fact);
    }

    private void Place((TextBlock Name, FrameworkElement Value) fact)
    {
        var row = 2 * _facts.IndexOf(fact);
        Grid.SetRow(fact.Name, row);
        Grid.SetColumnSpan(fact.Name, _under ? 2 : 1);
        Grid.SetRow(fact.Value, _under ? row + 1 : row);
        Grid.SetColumn(fact.Value, _under ? 0 : 1);
        Grid.SetColumnSpan(fact.Value, _under ? 2 : 1);
    }

    private static TextBlock Value() => new() { Style = SettingsStyles.Of("RowHint"), Foreground = Tokens.Brush("Ink") };
}
