using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core.Office;
using Aiko.Core.Terminal;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The column of decks in the Office (D-595): the decks of both environments in the order of their
/// Offices, under the name of the environment and its limit from 50 % (D-608). The column is the legend of
/// the screen: on the right of a deck its weight there, «·» for none. The pointer on a deck lights
/// its rows on the screen; a click opens the deck. The «+» of an environment makes a new deck.
sealed class DeckLegend
{
    /// The rows of the column, as the rows of agents: 26 high, the icon in a column of two
    /// characters, 20 at the left and 16 at the right.
    private const double RowHeight = 26;
    private const double LeadWidth = 16;
    private const double LeadGap = 10;

    private readonly StackPanel _rows = new();
    private DeckId? _lit;

    /// The head of an environment under the mouse, kept lit over a redraw (KeptLight).
    private readonly KeptLight _kept = new();

    public DeckLegend()
    {
        Root = new ScrollViewer
        {
            Focusable = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 0, 8),
            Content = _rows,
        };
    }

    public FrameworkElement Root { get; }

    /// A click on a deck: its screen opens.
    public event Action<DeckId>? Picked;

    /// The pointer came on a deck, or left the column: null.
    public event Action<DeckId?>? Lit;

    /// The «+» at the name of an environment: a new deck there.
    public event Action<OfficeStore>? NewDeckAsked;

    /// Draws the column again: the decks of every store, the weights of the screen or none, the
    /// deck whose screen is open, and the limit of each environment.
    /// firstDeck: with no deck anywhere, the words and the pair of the first deck under the first
    /// environment (D-602).
    public void Show(IReadOnlyList<OfficeStore> stores, IReadOnlyDictionary<DeckId, string>? weights, DeckId? open, Func<string, LimitBadge?> limit, KeyAction? firstDeck = null)
    {
        _rows.Children.Clear();
        foreach (var store in stores)
        {
            var name = store.Environment.Name;
            _rows.Children.Add(Group(store, limit(name)));
            if (firstDeck is not null && store == stores[0])
            {
                _rows.Children.Add(FirstDeck(firstDeck));
            }

            foreach (var deck in store.Office.Decks)
            {
                var id = new DeckId(name, deck.Code);
                _rows.Children.Add(Row(deck, id, weights is null ? null : DeckWeights.Of(weights, id), id == open));
            }
        }
    }

    /// «Колод пока нет…» and the pair «N новая колода», in the inset of the rows.
    private static StackPanel FirstDeck(KeyAction pair)
    {
        var words = OfficeParts.Empty(Aiko.Core.Strings.DeckColumnEmpty, new Thickness(0));
        var key = KeysLine.Pair(pair);
        key.HorizontalAlignment = HorizontalAlignment.Left;
        key.Margin = new Thickness(0, 6, 0, 0);
        return new StackPanel { Margin = new Thickness(20, 6, 16, 8), Children = { words, key } };
    }

    /// The name of an environment, 11 quiet, with its limit near its end, and the «+» of a new deck
    /// that shows under the pointer.
    private FrameworkElement Group(OfficeStore store, LimitBadge? limit)
    {
        var line = new DockPanel { Margin = new Thickness(20, 12, 12, 4), Background = Brushes.Transparent };
        var add = Icon(Glyph.Draw("plus", GlyphSize.Small, "Muted"));
        add.ToolTip = Aiko.Core.Strings.OfficeNewDeck;
        add.Opacity = 0;

        // The button takes no height: the name keeps the rhythm of the column (D-595).
        add.Margin = new Thickness(0, -6, 0, -6);
        add.Click += (_, _) => NewDeckAsked?.Invoke(store);
        DockPanel.SetDock(add, Dock.Right);
        line.Children.Add(add);
        var name = Text(store.Environment.Name, "TextTiny", "QuietText", FontWeights.Normal);
        name.VerticalAlignment = VerticalAlignment.Center;
        var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { name } };
        if (limit is { } badge && BranchChips.Percent(badge.Percent) is { } percent)
        {
            var tone = LimitSteps.Token(BranchChips.Tone(badge.Percent));
            if (AgentSign.Draw(badge.Agent, tone) is { } sign)
            {
                sign.Margin = new Thickness(6, 0, -2, 0);
                head.Children.Add(sign);
            }

            var number = Text(percent, "TextTiny", tone, FontWeights.Normal);
            number.VerticalAlignment = VerticalAlignment.Center;
            number.Margin = new Thickness(6, 0, 0, 0);
            head.Children.Add(number);
        }

        line.Children.Add(head);

        // The column is drawn anew while the mouse is over it: the «+» stays lit, as in the sessions.
        _kept.Keep(line, add, "group:" + store.Environment.Name);
        return line;
    }

    /// A deck: its icon in its colour, its name, its weight quiet at the right. The deck whose
    /// screen is open has the one ground of the column.
    private FrameworkElement Row(OfficeDeck deck, DeckId id, string? weight, bool open)
    {
        var grid = new Grid { Height = RowHeight, Margin = new Thickness(20, 0, 16, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LeadWidth + LeadGap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = OfficeLook.DeckIcon(deck, GlyphSize.List);
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.HorizontalAlignment = HorizontalAlignment.Left;
        grid.Children.Add(icon);
        var name = Text(deck.Name, "TextBody", open ? "Ink" : "Muted", FontWeights.Normal);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(name, 1);
        grid.Children.Add(name);
        if (weight is not null)
        {
            var aside = Text(weight, "TextSmall", "QuietText", FontWeights.Normal);
            aside.VerticalAlignment = VerticalAlignment.Center;
            aside.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(aside, 2);
            grid.Children.Add(aside);
        }

        var back = new Border
        {
            Background = open ? Tokens.Brush("Raised") : Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = grid,
            ToolTip = deck.Name,
        };
        Hover.On(back);
        back.MouseEnter += (_, _) => Light(id);
        // From one deck to the next the light moves straight on: the leave waits for the enter of
        // the next row, so the screen does not fade back and out again between two rows.
        back.MouseLeave += (_, _) => back.Dispatcher.BeginInvoke(() =>
        {
            if (_lit == id)
            {
                Light(null);
            }
        }, System.Windows.Threading.DispatcherPriority.Input);
        back.MouseLeftButtonUp += (_, _) => Picked?.Invoke(id);
        return back;
    }

    private void Light(DeckId? deck)
    {
        if (deck == _lit)
        {
            return;
        }

        _lit = deck;
        Lit?.Invoke(deck);
    }
}
