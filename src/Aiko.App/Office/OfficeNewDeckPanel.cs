using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The panel "New deck" over the register of decks (D-500, D-508): a name, the environment the deck
/// lives in when the Office shows two (D-529), the kind Product or Area with its hint (D-471), one of
/// the 52 deck icons and one of the 13 deck colours. The code of the deck is made from the name by
/// the core, free in every environment; a refusal is said in words under the name.
///
/// The same panel edits a deck that is there. Its code stays: the numbers of its cards are made with
/// it. A product that becomes an area shows its releases as goals, and back.
sealed class OfficeNewDeckPanel : FloatingPanel
{
    private readonly IReadOnlyList<OfficeStore> _stores;
    private readonly OfficeDeck? _editing;
    private readonly StackPanel _environments = new() { Orientation = Orientation.Horizontal };
    private OfficeStore _store;
    private readonly TextBox _name = new();
    private readonly TextBlock _problem = Text("", "TextSmall", "Caution", FontWeights.Normal);
    private readonly TextBlock _hint = Text("", "TextSmall", "QuietText", FontWeights.Normal);
    private readonly StackPanel _kinds = new() { Orientation = Orientation.Horizontal };
    private readonly WrapPanel _icons = new();
    private readonly WrapPanel _colors = new();
    private DeckKind _kind = DeckKind.Product;
    private string _icon = "modules";
    private string _color;

    /// stores: the environments a new deck may go to, the first one chosen. A deck that is edited
    /// stays in its own: give its store alone.
    public OfficeNewDeckPanel(IReadOnlyList<OfficeStore> stores, OfficeDeck? editing = null)
    {
        _stores = stores;
        _store = stores[0];
        _editing = editing;

        // A new deck takes the first colour no deck has yet, so decks stay apart from the start.
        var used = stores.SelectMany(store => store.Office.Decks).Select(d => d.Color).ToHashSet();
        _color = OfficeDecks.Colors.FirstOrDefault(c => !used.Contains(c)) ?? OfficeDecks.Colors[0];
        if (editing is not null)
        {
            _name.Text = editing.Name;
            _name.CaretIndex = _name.Text.Length;
            _kind = editing.Kind;
            _icon = editing.Icon;
            _color = editing.Color;
        }

        Width = 520;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Top;
        Margin = new Thickness(0, 52, 0, 12);
        Padding = new Thickness(20, 18, 20, 16);

        Field(_name);
        _name.Padding = new Thickness(10, 6, 10, 6);
        _name.TextChanged += (_, _) => _problem.Visibility = Visibility.Collapsed;
        _problem.TextWrapping = TextWrapping.Wrap;
        _problem.Visibility = Visibility.Collapsed;
        _problem.Margin = new Thickness(0, 6, 0, 0);
        _hint.TextWrapping = TextWrapping.Wrap;
        _hint.Margin = new Thickness(0, 10, 0, 0);

        var body = new StackPanel();
        body.Children.Add(Text(editing is null ? Strings.OfficeNewDeck : Strings.OfficeEditDeck, "TextBody", "Ink", FontWeights.Medium));
        body.Children.Add(Label(Strings.OfficeNewDeckName));
        body.Children.Add(_name);
        body.Children.Add(_problem);
        if (editing is not null)
        {
            var code = Text(string.Format(CultureInfo.CurrentCulture, Strings.OfficeEditDeckCode, editing.Code), "TextSmall", "QuietText", FontWeights.Normal);
            code.TextWrapping = TextWrapping.Wrap;
            code.Margin = new Thickness(0, 6, 0, 0);
            body.Children.Add(code);
        }
        if (editing is null && stores.Count > 1)
        {
            body.Children.Add(Label(Strings.OfficeNewDeckEnvironment));
            body.Children.Add(Switch(_environments));
        }

        body.Children.Add(Label(Strings.OfficeNewDeckKind));
        body.Children.Add(Switch(_kinds));
        body.Children.Add(_hint);
        body.Children.Add(Label(Strings.OfficeNewDeckIcon));
        body.Children.Add(_icons);
        body.Children.Add(Label(Strings.OfficeNewDeckColour));
        _colors.Margin = new Thickness(0, 2, 0, 0);
        body.Children.Add(_colors);
        body.Children.Add(Buttons());

        Child = new ScrollViewer
        {
            Style = OfficeParts.StyleOf("QuietScroll"),
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };

        PreviewKeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Back))
            {
                e.Handled = true;
                Closed?.Invoke();
            }
            else if (InputKeys.IsKey(e.Key, InputAction.Open) && e.OriginalSource == _name)
            {
                e.Handled = true;
                Create();
            }
        };

        DrawEnvironments();
        DrawKinds();
        DrawIcons();
        DrawColors();
    }

    /// The panel is done: cancelled, or the deck is made.
    public event Action? Closed;

    public void FocusName() => Dispatcher.BeginInvoke(() => Keyboard.Focus(_name), System.Windows.Threading.DispatcherPriority.Input);

    private void Create()
    {
        if (_editing is not null)
        {
            Save(_editing);
            return;
        }

        var name = _name.Text.Trim();
        var elsewhere = _stores.Where(store => store != _store).SelectMany(store => store.Office.Decks.Select(d => d.Code)).ToHashSet(StringComparer.Ordinal);
        var code = name.Length == 0 ? "" : OfficeDecks.CodeFor(_store.Office, name, elsewhere) ?? "";
        var deck = new OfficeDeck { Code = code, Name = name, Kind = _kind, Icon = _icon, Color = _color };
        var result = name.Length == 0
            ? OfficeResult.Refused(_store.Office, OfficeRefusal.EmptyTitle)
            : _store.Change(office => OfficeCards.AddDeck(office, deck, OfficeActor.Owner, elsewhere));
        if (result.Done)
        {
            Closed?.Invoke();
            return;
        }

        Problem(result.Refusal switch
        {
            OfficeRefusal.EmptyTitle => Strings.OfficeNewDeckNoName,
            OfficeRefusal.CodeTaken => string.Format(CultureInfo.CurrentCulture, Strings.OfficeNewDeckCodeTaken, code),
            OfficeRefusal.Busy => null,
            _ => Strings.OfficeNewDeckBadCode,
        });
    }

    /// Says why the deck was not made under the name. Busy is said by the scene over the screen
    /// (OfficeLook.Refusal), so the panel only stays open.
    private void Problem(string? words)
    {
        _problem.Text = words ?? "";
        _problem.Visibility = words is null ? Visibility.Collapsed : Visibility.Visible;
        Keyboard.Focus(_name);
    }

    private void Save(OfficeDeck deck)
    {
        var name = _name.Text.Trim();
        var result = _store.Change(office => OfficeCards.EditDeck(office, deck.Code, d => d with { Name = name, Kind = _kind, Icon = _icon, Color = _color }, OfficeActor.Owner));
        if (result.Done)
        {
            Closed?.Invoke();
            return;
        }

        Problem(result.Refusal == OfficeRefusal.Busy ? null : OfficeLook.Refusal(result) ?? Strings.OfficeNewDeckNoName);
    }

    /// A label of the panel in the one style of section labels: quiet lower case (D-518).
    private static TextBlock Label(string text) => new()
    {
        Text = text,
        Style = OfficeParts.StyleOf("SectionLabel"),
        Margin = new Thickness(0, 14, 0, 10),
    };

    private FrameworkElement Buttons()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var cancel = Flat(Strings.Cancel, () => Closed?.Invoke(), ghost: false);
        cancel.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(cancel);
        row.Children.Add(Flat(_editing is null ? Strings.Create : Strings.Save, Create, ghost: false, main: true));
        return row;
    }

    /// A switch of parts in a hairline, as Product or Area is.
    private static PixelBorder Switch(Panel parts) => new()
    {
        BorderBrush = Tokens.Brush("Hairline"),
        BorderThickness = new Thickness(1),
        HorizontalAlignment = HorizontalAlignment.Left,
        Child = parts,
    };

    /// The environments by their names, the chosen one lit.
    private void DrawEnvironments()
    {
        _environments.Children.Clear();
        foreach (var store in _stores)
        {
            _environments.Children.Add(SwitchPart(store.Environment.Name, store == _store, () =>
            {
                _store = store;
                DrawEnvironments();
            }));
        }
    }

    /// Product or Area, a switch of two parts; the hint under it says what the kind has.
    private void DrawKinds()
    {
        _kinds.Children.Clear();
        _kinds.Children.Add(SwitchPart(Strings.OfficeDeckProduct, _kind == DeckKind.Product, () => PickKind(DeckKind.Product)));
        _kinds.Children.Add(SwitchPart(Strings.OfficeDeckArea, _kind == DeckKind.Area, () => PickKind(DeckKind.Area)));
        _hint.Text = _kind == DeckKind.Product ? Strings.OfficeNewDeckProductHint : Strings.OfficeNewDeckAreaHint;
    }

    private void PickKind(DeckKind kind)
    {
        _kind = kind;
        DrawKinds();
    }

    private static Button SwitchPart(string text, bool on, Action pick)
    {
        var face = new Border
        {
            Background = on ? Tokens.Brush("Raised") : Brushes.Transparent,
            Padding = new Thickness(14, 3, 14, 3),
            Child = Text(text, "TextBody", on ? "Ink" : "QuietText", FontWeights.Normal),
        };
        return Choice(face, pick);
    }

    private void DrawIcons()
    {
        _icons.Children.Clear();
        foreach (var key in OfficeDecks.Icons)
        {
            var on = key == _icon;
            var face = new Grid { Width = 32, Height = 28, Margin = new Thickness(0, 0, 2, 2) };
            face.Children.Add(new Border { Background = on ? Tokens.Brush("Raised") : Brushes.Transparent });
            face.Children.Add(Glyph.Draw(key, GlyphSize.Medium, on ? "Ink" : "Muted"));
            var button = Choice(face, () =>
            {
                _icon = key;
                DrawIcons();
            });
            button.ToolTip = key;
            if (!on)
            {
                Hover(button, face);
            }

            _icons.Children.Add(button);
        }
    }

    private void DrawColors()
    {
        _colors.Children.Clear();
        foreach (var color in OfficeDecks.Colors)
        {
            var face = new Grid { Width = 18, Height = 18, Margin = new Thickness(0, 0, 4, 4) };
            face.Children.Add(new Border { Background = OfficeLook.DeckBrush(color) });
            if (color == _color)
            {
                // The chosen colour has a line of Ink 2 px away from it.
                face.Children.Add(new PixelBorder { BorderBrush = Tokens.Brush("Ink"), BorderThickness = new Thickness(1), Margin = new Thickness(-3) });
            }

            var button = Choice(face, () =>
            {
                _color = color;
                DrawColors();
            });
            button.ToolTip = color;
            _colors.Children.Add(button);
        }
    }

    private static Button Choice(FrameworkElement face, Action pick)
    {
        var button = new Button { Content = face, Cursor = Cursors.Hand, Template = Bare(), FocusVisualStyle = FocusRing() };
        button.Click += (_, _) => pick();
        Motion.SetPress(button, true);
        return button;
    }

    /// The icon grows brighter under the mouse, as every icon button does (D-540).
    private static void Hover(Button button, Grid face)
    {
        var light = App.Hover.Light();
        App.Hover.Brighten(face, light);
        button.MouseEnter += (_, _) => App.Hover.Fade(light, on: true);
        button.MouseLeave += (_, _) => App.Hover.Fade(light, on: false);
    }
}

/// The layer of the deck panel over a screen: the register opens it for a new deck (N), a deck for
/// its edit (E). A click beside the panel closes it, as a menu does; the focus goes back to the scene.
sealed class DeckPanelLayer
{
    private readonly Grid _over = new() { Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
    private readonly OfficeScene _scene;
    private OfficeNewDeckPanel? _panel;

    /// host: the screen; the layer goes over all of it.
    public DeckPanelLayer(Panel host, OfficeScene scene)
    {
        _scene = scene;
        host.Children.Add(_over);
        _over.MouseDown += (_, e) =>
        {
            if (e.OriginalSource == _over)
            {
                Close();
            }
        };
    }

    public bool IsOpen => _panel is not null;

    /// Opens this panel, or brings the focus back to the open one.
    public void Open(OfficeNewDeckPanel panel)
    {
        if (_panel is not null)
        {
            _panel.FocusName();
            return;
        }

        _panel = panel;
        _panel.Closed += Close;
        _over.Children.Add(_panel);
        _over.Visibility = Visibility.Visible;
        Motion.Appear(_panel);
        _panel.FocusName();
    }

    private void Close()
    {
        if (_panel is null)
        {
            return;
        }

        _over.Children.Clear();
        _over.Visibility = Visibility.Collapsed;
        _panel = null;
        _scene.Focus();
    }
}
