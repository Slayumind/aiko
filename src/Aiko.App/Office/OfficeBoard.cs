using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The parts of the Office screens with columns, Focus and Roadmap: the top line with its crumb,
/// the icon buttons, the chip, the mark of a deck and the columns with their thin lines.
static class OfficeBoard
{
    private static readonly ResourceDictionary Controls = new()
    {
        Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
    };

    /// The root of a screen: the dark ground, the thin scroll bars and the menus of the window.
    public static Grid Root()
    {
        var root = new Grid { Background = Tokens.Brush("Background"), ClipToBounds = true };
        root.Resources.MergedDictionaries.Add(Controls);
        root.Resources[typeof(ScrollViewer)] = Controls["QuietScroll"];
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        return root;
    }

    /// The brush of a deck colour (D-476). A deck never takes a status colour.
    public static Brush DeckBrush(OfficeDeck? deck) => Tokens.Brush(deck?.Color switch
    {
        "coral" => "DeckCoral",
        "olive" => "DeckOlive",
        "lime" => "DeckLime",
        "teal" => "DeckTeal",
        "cyan" => "DeckCyan",
        "sky" => "DeckSky",
        "steel" => "DeckSteel",
        "indigo" => "DeckIndigo",
        "orchid" => "DeckOrchid",
        "lavender" => "DeckLavender",
        "rose" => "DeckRose",
        "foreground" => "Ink",
        _ => "Muted",
    });

    /// The icon of a deck in its colour, with the deck name as its tip.
    public static FrameworkElement DeckMark(OfficeDeck? deck)
    {
        var key = deck is not null && IconSet.Paths.ContainsKey(deck.Icon) ? deck.Icon : "modules";
        var icon = Glyph.Draw(key, GlyphSize.Medium, DeckBrush(deck));
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 1, 0, 0);
        if (deck is not null)
        {
            icon.ToolTip = deck.Name;
        }

        return icon;
    }

    /// One look of a chip everywhere (D-494): Raised, Ink 11, 18 high, 6 inside, no line.
    public static Border Chip(string text) => new()
    {
        Background = Tokens.Brush("Raised"),
        Height = 18,
        Padding = new Thickness(6, 0, 6, 0),
        Margin = new Thickness(8, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = text,
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextTiny"),
            Foreground = Tokens.Brush("Ink"),
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    /// Text that wraps, with a chip glued to its last word, so the chip never starts a line (D-494).
    public static TextBlock Title(string text, string? chip, string tone, IEnumerable<Inline>? before = null)
    {
        var block = new TextBlock
        {
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextBody"),
            Foreground = Tokens.Brush(tone),
            TextWrapping = TextWrapping.Wrap,
        };

        // The line of the mockups, 1.45 of the text: a chip of 18 fits in it and does not push
        // its line apart from the others.
        block.LineHeight = Math.Round(block.FontSize * 1.45);
        block.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        if (before is not null)
        {
            block.Inlines.AddRange(before);
        }

        if (string.IsNullOrEmpty(chip))
        {
            block.Inlines.Add(new Run(text));
            return block;
        }

        var cut = text.LastIndexOf(' ') + 1;
        block.Inlines.Add(new Run(text[..cut]));
        var tail = new StackPanel { Orientation = Orientation.Horizontal };
        tail.Children.Add(new TextBlock
        {
            Text = text[cut..],
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextBody"),
            Foreground = Tokens.Brush(tone),
            VerticalAlignment = VerticalAlignment.Center,
        });
        tail.Children.Add(Chip(chip));
        block.Inlines.Add(new InlineUIContainer(tail) { BaselineAlignment = BaselineAlignment.Center });
        return block;
    }

    public static Run Span(string text, string tone) => new(text) { Foreground = Tokens.Brush(tone) };

    /// The top line of a screen: "Decks /", the icon and the name of the screen, then the buttons.
    /// "Decks" goes back to the list of decks.
    public static FrameworkElement Top(OfficeScene scene, string icon, string title, params UIElement[] buttons)
    {
        var crumb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var decks = Text(Strings.OfficeDecks + " /", "TextBody", "QuietText", FontWeights.Normal);
        decks.Cursor = Cursors.Hand;
        decks.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            scene.Go(new OfficePlace(OfficePage.Decks));
        };
        crumb.Children.Add(decks);
        var mark = Glyph.Draw(icon, GlyphSize.Medium, "Ink");
        mark.Margin = new Thickness(8, 0, 8, 0);
        crumb.Children.Add(mark);
        crumb.Children.Add(Text(title, "TextBody", "Ink", FontWeights.Medium));

        var line = new DockPanel { Height = 44, LastChildFill = true, Margin = new Thickness(20, 0, 6, 0) };
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var button in buttons)
        {
            right.Children.Add(button);
        }

        DockPanel.SetDock(right, Dock.Right);
        line.Children.Add(right);
        line.Children.Add(crumb);

        var top = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        top.Children.Add(rule);
        top.Children.Add(line);
        return top;
    }

    /// A button of the top line: an icon of 16 on a square of 38 that lights up under the mouse.
    public static Button TopButton(string icon, string tip, Action click)
    {
        var glyph = Glyph.Draw(icon, GlyphSize.Medium, "Muted");
        var face = new Grid { Width = 38, Height = 38, Background = Brushes.Transparent };
        face.Children.Add(glyph);
        var button = new Button { Content = face, Cursor = Cursors.Hand, Template = Bare(), FocusVisualStyle = FocusRing(), ToolTip = tip };
        button.MouseEnter += (_, _) =>
        {
            face.Background = Tokens.Brush("Raised");
            glyph.Fill = glyph.Stroke = Tokens.Brush("Ink");
        };
        button.MouseLeave += (_, _) =>
        {
            face.Background = Brushes.Transparent;
            glyph.Fill = glyph.Stroke = Tokens.Brush("Muted");
        };
        button.Click += (_, _) => click();
        Motion.SetPress(button, true);
        return button;
    }

    /// Columns side by side with a faint line between them, as in the mockups.
    public static Grid Columns(IReadOnlyList<(FrameworkElement Column, double Share)> columns)
    {
        var grid = new Grid();
        for (var i = 0; i < columns.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(columns[i].Share, GridUnitType.Star) });
            Grid.SetColumn(columns[i].Column, i);
            grid.Children.Add(columns[i].Column);
            if (i < columns.Count - 1)
            {
                var rule = new Rule { Orientation = Orientation.Vertical, Background = Tokens.Brush("HoverLayer"), HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(rule, i);
                grid.Children.Add(rule);
            }
        }

        return grid;
    }

    /// A row that lights up under the mouse, as the rows of the mockups do.
    public static Border Row(UIElement child, Thickness padding)
    {
        var row = new Border { Child = child, Padding = padding, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        row.MouseEnter += (_, _) => row.Background = Tokens.Brush("Raised");
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        return row;
    }

    /// Icon and text in two columns: 18 for the icon, 8 between, the text under each other.
    public static Grid IconLines(FrameworkElement icon, params UIElement[] lines)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        icon.HorizontalAlignment = HorizontalAlignment.Left;
        grid.Children.Add(icon);
        for (var i = 0; i < lines.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (lines[i] is FrameworkElement line)
            {
                line.Margin = new Thickness(8, line.Margin.Top, 0, 0);
            }

            Grid.SetColumn(lines[i], 1);
            Grid.SetRow(lines[i], i);
            grid.Children.Add(lines[i]);
        }

        return grid;
    }

    /// The type of a card as a quiet word; a blocker has the barrier in caution (D-486).
    public static FrameworkElement? TypeTag(CardType type)
    {
        if (type == CardType.Task)
        {
            return null;
        }

        if (type != CardType.Blocker)
        {
            return Mono(type == CardType.Debt ? Strings.OfficeTypeDebt : Strings.OfficeTypeIdea, "QuietText");
        }

        var tag = new StackPanel { Orientation = Orientation.Horizontal };
        var barrier = Glyph.Draw("road-barrier", GlyphSize.Small, "Caution");
        barrier.Margin = new Thickness(0, 0, 4, 0);
        tag.Children.Add(barrier);
        tag.Children.Add(Mono(Strings.OfficeTypeBlocker, "Caution"));
        return tag;
    }

    /// A menu of the window for a row.
    public static ContextMenu Menu(params MenuItem[] items)
    {
        var menu = new ContextMenu { Style = (Style)Controls[typeof(ContextMenu)] };
        menu.Resources[typeof(MenuItem)] = Controls[typeof(MenuItem)];
        foreach (var item in items)
        {
            menu.Items.Add(item);
        }

        return menu;
    }
}
