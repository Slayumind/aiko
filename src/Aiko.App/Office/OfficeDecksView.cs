using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The register of decks, the section «Колоды» of the title bar (D-554): the decks of every
/// environment under its name, in the order of its Office, each with its icon in its colour, its
/// cards by status and «сейчас», the release or goal of this month with the bar of its criteria. The
/// head of the columns stands in its own row over a hairline; the rows scroll under it. A click
/// selects a deck and the panel at the right shows it; Enter or a double click opens it. N opens the
/// panel of a new deck.
sealed class OfficeDecksView : OfficeView
{
    /// The page edge of the stage and the columns of the table, as on the mockup: the deck, three
    /// counts, the bar and the words of «сейчас».
    private const double Edge = 24;
    private const double NameWidth = 180;
    private const double CountWidth = 46;
    private const double BarWidth = 100;
    private const double CellGap = 10;

    /// The rows run nearer the scroll bar than the heads, as on the mockup: the words of «сейчас»
    /// get the room.
    private const double RowsRight = 8;

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly StageSplit _split;
    private readonly KeysLine _keys = new();
    private readonly DeckPanelLayer _layer;
    private readonly PlanLook _look;
    private readonly ScrollViewer _scroll = new()
    {
        Focusable = false,
        Style = OfficeParts.StyleOf("QuietScroll"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    private DecksRegister _register = new([]);
    private DeckId? _pick;
    private string? _door = TryPick;
    private bool _opened;

    /// The selection came by an arrow: its row is scrolled into sight once it is drawn.
    private bool _stepped;

    public OfficeDecksView(OfficeScene scene)
        : base(scene)
    {
        _split = new StageSplit(Pane.Decks, scene.Panes);
        _split.FoldChanged += Refresh;
        _look = new PlanLook(Scene.Stores);
        var screen = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_keys, Dock.Bottom);
        screen.Children.Add(_keys);
        screen.Children.Add(_split);
        _root.Children.Add(screen);
        _layer = new DeckPanelLayer(_root, Scene);
        _root.Loaded += (_, _) => Scene.PreviewKeyDown += OnKey;
        _root.Unloaded += (_, _) => Scene.PreviewKeyDown -= OnKey;
        if (TryNewDeck)
        {
            NewDeck();
        }
    }

    /// For a picture of the checks: the code of the deck selected when the screen opens, and the panel
    /// of a new deck open.
    internal static string? TryPick { get; set; }

    internal static bool TryNewDeck { get; set; }

    public override FrameworkElement Root => _root;

    public override StageSplit Split => _split;

    /// The register selects decks only: Ctrl+Enter has nothing to go into here.
    protected override OfficeWork? Selected => null;

    protected override void DrawKeys() =>
        _keys.Show(_split.Keys(DeckSelection.RegisterKeys(_pick is not null), pair => new KeyAction(pair, KeyRun(pair.Key))));

    protected override void ClearSelection()
    {
        _pick = null;
        Draw();
    }

    public override void Refresh()
    {
        var offices = Scene.Stores.Select(store => new PlanOffice(store.Environment.Name, store.Office) { Sessions = Scene.SessionSign }).ToList();
        _register = OfficeDecks.Register(offices, OfficeStore.Today);
        if (_door is { } door)
        {
            _pick = _register.Decks.FirstOrDefault(line => line.Deck.Code == door)?.Id;
            _door = null;
        }

        if (_pick is not null && _register.Find(_pick) is null)
        {
            _pick = null;
        }

        Draw();
    }

    private void Draw()
    {
        var offset = _scroll.VerticalOffset;
        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true };
        var head = Head();
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
        var heads = Heads();
        DockPanel.SetDock(heads, Dock.Top);
        stage.Children.Add(heads);
        _scroll.Content = _register.Count == 0 ? Empty() : Rows();
        // The scroll keeps its offset from one drawing to the next: it leaves the stage drawn before.
        (_scroll.Parent as Panel)?.Children.Remove(_scroll);
        stage.Children.Add(_scroll);
        stage.MouseLeftButtonUp += (_, e) =>
        {
            // A click on empty space clears the selection.
            if (!e.Handled && _pick is not null)
            {
                Select(null);
            }
        };
        _split.Stage = stage;
        _split.Panel = new DecksPanel(_look).Register(_register, _pick);
        DrawKeys();
        _scroll.ScrollToVerticalOffset(offset);
    }

    /// «Колоды  12 · обе среды».
    private FrameworkElement Head()
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(Edge, 18, Edge, 16) };
        line.Children.Add(Widgets.Text(Strings.OfficeDecks, "TextBody", "Ink", FontWeights.Medium));
        var count = _register.Count.ToString(CultureInfo.CurrentCulture) + (Scene.Stores.Count > 1 ? " · " + Strings.PlanBothEnvironments : "");
        var quiet = PlanLook.Body(count, "QuietText");
        quiet.Margin = new Thickness(14, 0, 0, 0);
        line.Children.Add(quiet);
        return line;
    }

    /// «Колода | сег зав нед позже готово | сейчас» in their own row, a hairline from edge to edge
    /// under it: the five places of the row (D-588).
    private static FrameworkElement Heads()
    {
        var row = Table();
        row.Margin = new Thickness(Edge, 0, Edge, 16);
        Put(row, 0, PlanLook.Small(Strings.DecksColumnDeck, "QuietText"));
        string[] heads = [Strings.DecksColumnToday, Strings.DecksColumnTomorrow, Strings.DecksColumnWeek, Strings.DecksColumnLater, Strings.DecksColumnDone];
        for (var at = 0; at < heads.Length; at++)
        {
            Put(row, at + 1, Centered(PlanLook.Small(heads[at], "QuietText")));
        }

        var now = PlanLook.Small(Strings.DecksColumnNow, "QuietText");
        Put(row, 6, now);
        Grid.SetColumnSpan(now, 3);
        var block = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        block.Children.Add(rule);
        block.Children.Add(row);
        return block;
    }

    private FrameworkElement Empty()
    {
        var words = PlanLook.Small(Strings.OfficeDecksEmpty, "QuietText");
        words.TextWrapping = TextWrapping.Wrap;
        words.Margin = new Thickness(Edge, 10, Edge, 16);
        return words;
    }

    /// The decks under the name of their environment; with one environment, without the name.
    private StackPanel Rows()
    {
        var rows = new StackPanel { Background = Brushes.Transparent, Margin = new Thickness(Edge, 2, RowsRight, 16) };
        foreach (var environment in _register.Environments.Where(e => e.Decks.Count > 0))
        {
            if (_register.Environments.Count > 1)
            {
                var name = PlanLook.Small(environment.Environment, "QuietText");
                name.Margin = new Thickness(0, 14, 0, 4);
                rows.Children.Add(name);
            }

            foreach (var line in environment.Decks)
            {
                rows.Children.Add(Row(line));
            }
        }

        return rows;
    }

    /// One deck: icon and name, the five counts of the row (a zero is a quiet dot), the bar and the
    /// words of «сейчас». Selected, the
    /// name is in brackets; the other decks fade to BarTrack.
    private Grid Row(DeckLine line)
    {
        var lit = DeckSelection.Lit(_pick, line);
        var selected = _pick == line.Id;
        var row = Table();
        row.Background = Brushes.Transparent;
        row.Cursor = Cursors.Hand;
        row.Margin = new Thickness(0, 3, 0, 3);

        var deck = new DockPanel();
        var icon = _look.DeckIcon(line.Deck.Code);
        icon.Margin = new Thickness(0, 0, PlanLook.TableIconGap, 0);
        if (!lit && icon is GlyphMark mark)
        {
            mark.Brush = Tokens.Brush("BarTrack");
        }

        DockPanel.SetDock(icon, Dock.Left);
        deck.Children.Add(icon);
        var name = PlanLook.Small(BracketChoice.Bracketed(line.Deck.Name, selected), lit ? "Ink" : "BarTrack");
        name.FontWeight = FontWeights.Medium;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        deck.Children.Add(name);
        Put(row, 0, deck);
        for (var at = 0; at < line.Counts.Count; at++)
        {
            var count = line.Counts[at];
            Put(row, at + 1, Centered(PlanLook.Small(count == 0 ? "·" : Count(count), lit && count > 0 ? "Muted" : "BarTrack")));
        }

        if (line.Now is { } now)
        {
            var bar = new FlatBar { Height = 8, Background = Tokens.Brush("Background"), VerticalAlignment = VerticalAlignment.Center };
            bar.Show(FlatBar.From(line.Bar, _ => OfficeLook.DeckBrush(line.Deck.Color), _ => lit));
            Put(row, 6, bar);
            Put(row, 7, Now(line, now, lit));
        }

        row.ToolTip = line.Deck.Name;
        if (selected && _stepped)
        {
            _stepped = false;
            row.Loaded += (_, _) => row.BringIntoView();
        }

        row.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                _opened = true;
                Open(line.Id);
            }
        };
        PlanLook.OnClick(row, () =>
        {
            if (_opened)
            {
                _opened = false;
                return;
            }

            Select(line.Id);
        });
        return row;
    }

    /// «Walls & Floors · цель · 0/4»: the name muted, the rest quiet.
    private static TextBlock Now(DeckLine line, OfficeRelease now, bool lit)
    {
        var ratio = string.Format(CultureInfo.InvariantCulture, "{0}/{1}", line.Ticked, line.Criteria);
        var rest = " · " + (line.Area ? string.Format(CultureInfo.CurrentCulture, Strings.PlanGoalMeta, ratio) : ratio);
        var text = PlanLook.Small("", "QuietText");
        text.Inlines.Add(new System.Windows.Documents.Run(now.Name) { Foreground = Tokens.Brush(lit ? "Muted" : "BarTrack") });
        text.Inlines.Add(new System.Windows.Documents.Run(rest) { Foreground = Tokens.Brush(lit ? "QuietText" : "BarTrack") });
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.ToolTip = now.Name + rest;
        return text;
    }

    /// The columns of the table: the deck, three counts, the bar and the words, 10 apart.
    private static Grid Table()
    {
        var grid = new Grid();
        double[] widths = [NameWidth, CountWidth, CountWidth, CountWidth, CountWidth, CountWidth, BarWidth, 0];
        for (var at = 0; at < widths.Length; at++)
        {
            if (at > 0)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(CellGap) });
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = widths[at] == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(widths[at]) });
        }

        return grid;
    }

    private static void Put(Grid grid, int column, FrameworkElement cell)
    {
        cell.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(cell, column * 2);
        grid.Children.Add(cell);
    }

    private static TextBlock Centered(TextBlock text)
    {
        text.TextAlignment = TextAlignment.Center;
        return text;
    }

    private static string Count(int number) => number.ToString(CultureInfo.CurrentCulture);

    private void Select(DeckId? deck)
    {
        _split.FadeNext();
        _pick = deck is null ? null : DeckSelection.Toggle(_pick, deck);
        Draw();
    }

    private void Open(DeckId deck)
    {
        if (_register.Find(deck) is not null)
        {
            Scene.Go(new OfficePlace(OfficePage.Deck, deck.Code, Environment: deck.Environment));
        }
    }

    private void NewDeck() => _layer.Open(new OfficeNewDeckPanel(Scene.Stores));

    private static readonly InputAction[] Offered = [InputAction.Pick, InputAction.Open, InputAction.New, InputAction.Back, InputAction.Search];

    private Action KeyRun(string key) => InputMap.ActionOf(key, Offered) switch
    {
        InputAction.Pick => () => Step(1),
        InputAction.Open => () =>
        {
            if (_pick is not null)
            {
                Open(_pick);
            }
        }
        ,
        InputAction.New => NewDeck,
        InputAction.Back => () => Select(null),
        _ => () => Scene.Go(new OfficePlace(OfficePage.Search)),
    };

    /// ↑↓ select the neighbour deck in the order of the register, from nothing the first or the
    /// last; the selection stays at the ends.
    protected override void Step(int step)
    {
        var decks = _register.Environments.SelectMany(environment => environment.Decks).Select(line => line.Id).ToList();
        if (decks.Count == 0 || step == 0)
        {
            return;
        }

        var at = _pick is null ? -1 : decks.IndexOf(_pick);
        var next = at < 0 ? (step > 0 ? 0 : decks.Count - 1) : Math.Clamp(at + step, 0, decks.Count - 1);
        if (decks[next] == _pick)
        {
            return;
        }

        _split.FadeNext();
        _pick = decks[next];
        _stepped = true;
        Draw();
    }

    /// ↑↓ select a deck, Enter opens the selected one, N a new one, Esc clears the selection; with
    /// nothing selected Esc goes on to the window.
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.OriginalSource is TextBox || _layer.IsOpen || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        if (StepKey(e))
        {
            e.Handled = true;
            return;
        }

        switch (InputKeys.Of(e, Offered))
        {
            case InputAction.Open when _pick is not null:
                Open(_pick);
                e.Handled = true;
                break;
            case InputAction.New:
                NewDeck();
                e.Handled = true;
                break;
            case InputAction.Back when DeckSelection.Escape(_pick is not null, onDeck: false) == DeckEscape.Clear:
                Select(null);
                e.Handled = true;
                break;
        }
    }
}
