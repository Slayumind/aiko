using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core;

namespace Aiko.App;

/// One item of the wizard checklist: a header that says what it is and how far along, and a body
/// that unfolds under it.
[ContentProperty(nameof(Body))]
sealed class ChecklistRow : UserControl
{
    private readonly PixelBorder _frame = new();
    private readonly FrameworkElement _hover = Hover.Light();
    /// The sign of the item in the column of marks (AIKO-664): «[x]», «[ ]», «[-]», none when locked.
    private readonly ContentControl _mark = new() { Width = SignMark.ColumnWidth, Focusable = false };
    private readonly TextBlock _title = new();
    private readonly TextBlock _status = new();

    /// The first run: the name of the step as the head of the page.
    private readonly Head _head = new() { Small = true, Visibility = Visibility.Collapsed };

    /// The first run: which step this is and whether it can be skipped (D-616), under its name.
    private readonly TextBlock _note = Widgets.Text("", "TextSmall", "QuietText", FontWeights.Normal);
    private readonly RotateTransform _chevronTurn = new();
    private readonly Grid _header = new() { MinHeight = 22 };

    /// One step at a time (D-391, AIKO-664) the item is the page: its name is the head of the block,
    /// with no frame, sign, status or chevron; the list of steps beside it carries the signs.
    public void ShowAsStep()
    {
        _asStep = true;
        _header.Visibility = Visibility.Collapsed;
        _head.Visibility = Visibility.Visible;
        _frame.Cursor = Cursors.Arrow;
        _frame.BorderThickness = new Thickness(0);
        _frame.Margin = new Thickness(0);
        _pad.Padding = new Thickness(0);
        _note.Text = Aiko.Core.Series.ChecklistKeys.StepNote(Item);
        _note.Visibility = Visibility.Visible;
        _body.Margin = new Thickness(0, 10, 0, 2);
        Hover.Fade(_hover, on: false);
    }

    private readonly Border _pad = new() { Padding = new Thickness(12, 10, 12, 10) };

    private bool _asStep;
    private readonly RevealPanel _reveal = new();
    private readonly ContentPresenter _body = new() { Margin = new Thickness(26, 10, 0, 2) };
    private ItemState _state = ItemState.Locked;

    /// Built at once, not on Loaded: a snapshot draws the row without ever putting it in a window.
    public ChecklistRow()
    {
        Build();
    }

    /// Raised when the person clicks the header of an item that is not locked.
    public event Action<ChecklistRow>? HeaderClicked;

    public ChecklistItem Item { get; set; }

    public string Title
    {
        get => _title.Text;
        set
        {
            _title.Text = value;
            _head.Text = value;
        }
    }

    /// The quiet words under the name of the step, where the step has words of its own.
    public string Note
    {
        set => _note.Text = value;
    }

    /// The head of the step is set letter by letter: another step came to the page.
    public void TypeHead() => Spice.Type(_head);

    public string Status
    {
        get => _status.Text;
        set => _status.Text = value;
    }

    public object? Body
    {
        get => _body.Content;
        set => _body.Content = value;
    }

    public bool IsOpen
    {
        get => _reveal.IsOpen;
        set
        {
            _reveal.IsOpen = value;
            _chevronTurn.BeginAnimation(RotateTransform.AngleProperty, Motion.To(value ? 180 : 0, Motion.Screen, Motion.Standard));
        }
    }

    public ItemState State
    {
        get => _state;
        set
        {
            var wasDone = _state is ItemState.Done;
            _state = value;

            DrawMark();

            // The tick lands with a snap, only when it is earned while the window is open.
            if (!wasDone && value is ItemState.Done && IsLoaded && _mark.Content is TextBlock tick)
            {
                Spice.Snap(tick);
            }

            Opacity = value is ItemState.Locked ? Tokens.Get<double>("OffOpacity") : 1;
            _frame.Cursor = value is ItemState.Locked || _asStep ? Cursors.Arrow : Cursors.Hand;
        }
    }

    private void Build()
    {
        _title.FontFamily = Tokens.Mono;
        _title.FontSize = Tokens.Get<double>("TextSmall");
        _title.Foreground = Tokens.Brush("Ink");
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.Margin = new Thickness(10, 0, 8, 0);
        _title.TextTrimming = TextTrimming.CharacterEllipsis;

        _status.FontFamily = Tokens.Mono;
        _status.FontSize = Tokens.Get<double>("TextTiny");
        _status.Foreground = Tokens.Brush("Muted");
        _status.VerticalAlignment = VerticalAlignment.Center;

        var chevron = Marks.Chevron();
        chevron.Margin = new Thickness(10, 0, 0, 0);
        chevron.RenderTransformOrigin = new Point(0.5, 0.5);
        chevron.RenderTransform = _chevronTurn;

        _mark.VerticalAlignment = VerticalAlignment.Center;

        var header = _header;
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_title, 1);
        Grid.SetColumn(_status, 2);
        Grid.SetColumn(chevron, 3);
        header.Children.Add(_mark);
        header.Children.Add(_title);
        header.Children.Add(_status);
        header.Children.Add(chevron);
        header.Background = Brushes.Transparent;
        header.MouseLeftButtonUp += (_, _) =>
        {
            if (_state is not ItemState.Locked)
            {
                HeaderClicked?.Invoke(this);
            }
        };

        _reveal.Child = _body;

        var stack = new StackPanel();
        stack.Children.Add(header);
        stack.Children.Add(_head);
        _note.Visibility = Visibility.Collapsed;
        _note.Margin = new Thickness(0, 4, 0, 0);
        stack.Children.Add(_note);
        stack.Children.Add(_reveal);

        var layers = new Grid();
        _pad.Child = stack;
        layers.Children.Add(_pad);
        Hover.Brighten(header, _hover);

        _frame.BorderBrush = Tokens.Brush("Hairline");
        _frame.BorderThickness = new Thickness(1);
        _frame.Margin = new Thickness(0, 0, 0, 6);
        _frame.Child = layers;

        header.MouseEnter += (_, _) =>
        {
            if (_state is not ItemState.Locked && !_asStep)
            {
                Hover.Fade(_hover, on: true);
            }
        };
        header.MouseLeave += (_, _) => Hover.Fade(_hover, on: false);

        Content = _frame;
        State = _state;
    }

    private void DrawMark() =>
        _mark.Content = Aiko.Core.Series.ChecklistKeys.SignOf(_state) is { } sign ? SignMark.Create(sign) : null;
}
