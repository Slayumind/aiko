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
/// the 52 deck icons and one of the 14 deck colours. The code of the deck is made from the name by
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
    private readonly StackPanel _folderPart = new();
    private DeckKind _kind = DeckKind.Product;
    private string _icon = "modules";
    private string _color;

    /// The folder where the sessions of the deck start, null for the Office folder (D-481).
    private string? _folder;

    /// stores: the environments a new deck may go to, the first one chosen. A deck that is edited
    /// stays in its own: give its store alone.
    public OfficeNewDeckPanel(IReadOnlyList<OfficeStore> stores, OfficeDeck? editing = null)
    {
        _stores = stores;
        _store = stores[0];
        _editing = editing;

        // A new deck takes the first colour no deck has yet, so decks stay apart from the start.
        var used = stores.SelectMany(store => store.Office.Decks).Select(d => OfficeDecks.SeenColor(d.Color)).ToHashSet();
        _color = OfficeDecks.ChoiceColors.FirstOrDefault(c => !used.Contains(c)) ?? OfficeDecks.ChoiceColors[0];
        if (editing is not null)
        {
            _name.Text = editing.Name;
            _name.CaretIndex = _name.Text.Length;
            _kind = editing.Kind;
            _icon = editing.Icon;
            _color = editing.Color;
            _folder = editing.Folders.FirstOrDefault();
        }

        // In the middle of a wide window; a narrow one keeps the edge of its pages at both sides.
        MaxWidth = 520;
        VerticalAlignment = VerticalAlignment.Top;
        Margin = new Thickness(OfficeParts.Gutter, 52, OfficeParts.Gutter, 12);
        // The focus of an icon or a colour reaches past it, and the scroll cuts what leaves its content:
        // that much of the room of the panel is inside the scroll.
        var reach = Tokens.Get<double>("FocusRing");
        Padding = new Thickness(20 - reach, 20 - reach, 20 - reach, 20 - reach);

        Field(_name);
        _name.Padding = new Thickness(10, 6, 10, 6);
        _name.IsKeyboardFocusedChanged += (_, _) => DrawFolder();
        _name.TextChanged += (_, _) => _problem.Visibility = Visibility.Collapsed;
        _problem.TextWrapping = TextWrapping.Wrap;
        _problem.Visibility = Visibility.Collapsed;
        _problem.Margin = new Thickness(0, 6, 0, 0);
        _hint.TextWrapping = TextWrapping.Wrap;
        _hint.Margin = new Thickness(0, 10, 0, 0);

        var body = new StackPanel { Margin = new Thickness(reach) };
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

        body.Children.Add(Label(Strings.OfficeNewDeckFolder));
        body.Children.Add(_folderPart);
        body.Children.Add(Label(Strings.OfficeNewDeckKind));
        body.Children.Add(Switch(_kinds));
        body.Children.Add(_hint);
        body.Children.Add(Label(Strings.OfficeNewDeckIcon));
        body.Children.Add(_icons);
        body.Children.Add(Label(Strings.OfficeNewDeckColour));
        _colors.Margin = new Thickness(0, 2, 0, 0);
        body.Children.Add(_colors);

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
            else if (e.OriginalSource is not TextBox && InputKeys.Held == ModifierKeys.None && InputKeys.IsKey(e.Key, InputAction.New))
            {
                e.Handled = true;
                PickFolder();
            }
            else if (e.OriginalSource is not TextBox && InputKeys.Held == ModifierKeys.None && InputKeys.IsKey(e.Key, InputAction.Delete) && _folder is not null)
            {
                e.Handled = true;
                ClearFolder();
            }
            // Enter makes the deck from anywhere in the panel, as its pair says; a focused button
            // of an icon or a colour keeps its own Enter.
            else if (InputKeys.IsKey(e.Key, InputAction.Open) && e.OriginalSource is not System.Windows.Controls.Primitives.ButtonBase)
            {
                e.Handled = true;
                Create();
            }
        };

        DrawEnvironments();
        DrawFolder();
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
        var deck = new OfficeDeck { Code = code, Name = name, Kind = _kind, Icon = _icon, Color = _color, Folders = _folder is null ? [] : [_folder] };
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
        var result = _store.Change(office => OfficeCards.EditDeck(office, deck.Code, d => d with { Name = name, Kind = _kind, Icon = _icon, Color = _color, Folders = FoldersOf(d) }, OfficeActor.Owner));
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

    /// «Enter create · Esc cancel», or «save» when a deck is edited: the pairs of the panel, shown in
    /// the keys line of the window while it is open, as on the mockup (D-609).
    public IReadOnlyList<KeyAction> KeyActions =>
    [
        new(new KeyPair(InputMap.Key(InputAction.Open), _editing is null ? Strings.KeysCreate : Strings.KeysSave), Create),
        new(KeyPairs.Cancel, () => Closed?.Invoke()),
    ];

    /// The folders of the deck after the panel: the chosen one first, the others kept; no folder
    /// takes them all away. Unchanged, they stay as they were.
    private IReadOnlyList<string> FoldersOf(OfficeDeck deck) =>
        _folder == deck.Folders.FirstOrDefault() ? deck.Folders : OfficeDecks.WithFolder(deck.Folders, _folder ?? "");

    /// The folder of the deck: its path and «Выбрать», «Убрать» beside it; without one, where the
    /// sessions start instead.
    private void DrawFolder()
    {
        _folderPart.Children.Clear();
        var row = new DockPanel { LastChildFill = true };
        // «N choose · Del remove», as the folders of an environment (D-558). While the name is typed N
        // and Del belong to it, so only the verbs stand here, for a click.
        string KeyOf(InputAction action) => _name.IsKeyboardFocused ? "" : InputMap.Key(action);
        var pairs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        pairs.Children.Add(KeysLine.Pair(new KeyAction(new KeyPair(KeyOf(InputAction.New), Strings.OfficeNewDeckFolderPick), PickFolder)));
        if (_folder is not null)
        {
            var clear = KeysLine.Pair(new KeyAction(new KeyPair(KeyOf(InputAction.Delete), Strings.OfficeNewDeckFolderClear), ClearFolder));
            clear.Margin = new Thickness(KeysLine.PairGap, 0, 0, 0);
            pairs.Children.Add(clear);
        }

        DockPanel.SetDock(pairs, Dock.Right);
        row.Children.Add(pairs);
        var path = Text(_folder is null ? Strings.OfficeNewDeckFolderNone : Tail(PageLines.ShortPath(_folder)), "TextSmall", _folder is null ? "QuietText" : "Ink", FontWeights.Normal);
        path.VerticalAlignment = VerticalAlignment.Center;
        path.TextWrapping = TextWrapping.Wrap;
        path.ToolTip = _folder;
        row.Children.Add(path);
        _folderPart.Children.Add(row);
        if (_folder is not null)
        {
            var hint = Text(Strings.OfficeNewDeckFolderHint, "TextSmall", "QuietText", FontWeights.Normal);
            hint.Margin = new Thickness(0, 6, 0, 0);
            _folderPart.Children.Add(hint);
        }
    }

    private void ClearFolder()
    {
        _folder = null;
        DrawFolder();
    }

    /// The cells of the type the path has beside its buttons.
    private const int PathCells = 38;

    /// A long path keeps its end, where the name of the project is: «…\kodiaks\gpa-engine».
    private static string Tail(string folder) => folder.Length <= PathCells ? folder : "…" + folder[^(PathCells - 1)..];

    private void PickFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Strings.PickProject };
        if (_folder is not null)
        {
            dialog.InitialDirectory = _folder;
        }

        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            SetFolder(dialog.FolderName);
        }
    }

    /// For a picture of the checks, which cannot click through the folder dialog.
    internal void SetFolder(string folder)
    {
        _folder = folder;
        DrawFolder();
    }

    /// A switch of parts in a hairline, as Product or Area is.
    /// A choice among words, «[Продукт] Область», as every choice of the window (D-493, D-609).
    private static Panel Switch(Panel parts)
    {
        parts.HorizontalAlignment = HorizontalAlignment.Left;
        return parts;
    }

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

    /// One word of a choice: in brackets when chosen, brighter under the mouse, a click picks it.
    private static FrameworkElement SwitchPart(string text, bool on, Action pick)
    {
        var word = new Border
        {
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Margin = new Thickness(0, 0, BracketChoice.WordGap, 0),
            Child = BracketChoice.Option(text, on, "TextBody"),
        };
        App.Hover.On(word);
        word.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            pick();
        };
        return word;
    }

    private void DrawIcons()
    {
        _icons.Children.Clear();
        foreach (var key in OfficeDecks.Icons)
        {
            var on = key == _icon;
            var face = new Grid { Width = 32, Height = 28 };
            face.Children.Add(new Border { Background = on ? Tokens.Brush("Raised") : Brushes.Transparent });
            face.Children.Add(Glyph.Draw(key, GlyphSize.Medium, on ? "Ink" : "Muted"));
            var button = Choice(face, () =>
            {
                _icon = key;
                DrawIcons();
            }, gap: 2);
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
        foreach (var color in OfficeDecks.ChoiceColors)
        {
            var face = new Grid { Width = 18, Height = 18 };
            face.Children.Add(new Border { Background = OfficeLook.DeckBrush(color) });
            if (color == OfficeDecks.SeenColor(_color))
            {
                // The chosen colour carries the sign of a yes: a line around it is the focus of the keyboard.
                face.Children.Add(SignMark.On(StateSign.Done, "Background"));
            }

            var button = Choice(face, () =>
            {
                _color = color;
                DrawColors();
            }, gap: 4);
            button.ToolTip = color;
            _colors.Children.Add(button);
        }
    }

    /// gap: the room to the next one, outside the button, so its focus stands around the face alone.
    private static Button Choice(FrameworkElement face, Action pick, double gap)
    {
        var button = new Button { Content = face, Margin = new Thickness(0, 0, gap, gap), Cursor = Cursors.Hand, Template = Bare(), FocusVisualStyle = FocusRing() };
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
/// The stage under it lies under the scrim, still there and quieter; the column of the window does not.
sealed class DeckPanelLayer
{
    private readonly Grid _over = new() { Background = Tokens.Brush("Scrim"), Visibility = Visibility.Collapsed };
    private readonly OfficeScene _scene;
    private readonly Func<KeysLine?> _keys;
    private OfficeNewDeckPanel? _panel;

    /// host: the screen; the layer goes over all of it. keys: the keys line of the window under it,
    /// which shows the pairs of the panel while it is open.
    public DeckPanelLayer(Panel host, OfficeScene scene, Func<KeysLine?> keys)
    {
        _scene = scene;
        _keys = keys;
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
        _keys()?.Over(panel.KeyActions);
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
        _keys()?.Over(null);
        _scene.Focus();
    }
}
