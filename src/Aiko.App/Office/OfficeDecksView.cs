using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The register of all decks, the first screen of the Office (D-475, D-476): one row per deck with
/// its nearest release or goal, the criteria of it, the cards to do, the cards of today and the open
/// blockers. With two environments the decks of each stand under its name, one environment under the
/// other, as on Focus (D-528, D-529). A click on a row opens the deck. The bar has focus, the
/// roadmap, the archive and a new deck (D-483).
sealed class OfficeDecksView : OfficeView
{
    private readonly Grid _root = new() { Background = Brushes.Transparent };
    private readonly ContentControl _bar = new() { Focusable = false };
    private readonly ScrollViewer _table = new()
    {
        Style = OfficeParts.StyleOf("QuietScroll"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Focusable = false,
    };

    private readonly Grid _over = new() { Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
    private OfficeNewDeckPanel? _panel;

    public OfficeDecksView(OfficeScene scene) : base(scene)
    {
        var page = new DockPanel();
        DockPanel.SetDock(_bar, Dock.Top);
        page.Children.Add(_bar);
        page.Children.Add(_table);
        _root.Children.Add(page);
        _root.Children.Add(_over);

        // A click beside the panel closes it, as a menu does.
        _over.MouseDown += (_, e) =>
        {
            if (e.OriginalSource == _over)
            {
                ClosePanel();
            }
        };
    }

    public override FrameworkElement Root => _root;

    public override void Refresh()
    {
        var count = Scene.Stores.Sum(store => store.Office.Decks.Count);
        _bar.Content = OfficeHeader.Bar(
            OfficeHeader.Title(Strings.OfficeDecks, count),
            IconAction("location-crosshairs", Strings.OfficeFocus, () => Scene.Go(new OfficePlace(OfficePage.Focus))),
            IconAction("flag", Strings.OfficeRoadmap, () => Scene.Go(new OfficePlace(OfficePage.Roadmap))),
            IconAction("box", Strings.ArchiveTitle, () => Scene.Go(new OfficePlace(OfficePage.Archive))),
            IconAction("plus", Strings.OfficeNewDeck, OpenPanel));

        _table.Content = count == 0 ? OfficeParts.Empty(Strings.OfficeDecksEmpty) : Table();
    }

    /// One head for the table, then the decks of each environment; with two, each group under the
    /// name of its environment and the number of its decks.
    private FrameworkElement Table()
    {
        var table = new StackPanel();
        table.Children.Add(HeadRow());
        foreach (var store in Scene.Stores)
        {
            var rows = OfficeDecks.Register(store.Office, OfficeStore.Today);
            if (Scene.Stores.Count > 1)
            {
                var number = Mono(Count(rows.Count), "QuietText");
                table.Children.Add(OfficeParts.EnvironmentHead(store.Environment.Name, number, lined: false));
            }

            foreach (var row in rows)
            {
                table.Children.Add(Row(store, row));
            }
        }

        return table;
    }

    /// Six columns as in the mockup: 196, the rest, 60, 68, 60 and 60, with 12 between them.
    private static Grid Columns()
    {
        var grid = new Grid { Margin = new Thickness(OfficeParts.Gutter, 0, OfficeParts.Gutter, 0) };
        double[] widths = [196, 0, 60, 68, 60, 60];
        for (var i = 0; i < widths.Length; i++)
        {
            if (i > 0)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = widths[i] == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(widths[i]) });
        }

        return grid;
    }

    private static void Put(Grid grid, int column, FrameworkElement cell, bool right = false)
    {
        cell.VerticalAlignment = VerticalAlignment.Center;
        cell.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        Grid.SetColumn(cell, column * 2);
        grid.Children.Add(cell);
    }

    private static FrameworkElement HeadRow()
    {
        var grid = Columns();
        grid.Height = 33;
        string[] names =
        [
            Strings.OfficeDecks.ToLower(CultureInfo.CurrentCulture), Strings.OfficeDecksNext, Strings.OfficeDecksCriteria,
            Strings.OfficeStatusTodo, Strings.OfficeFocusToday, Strings.OfficeDecksBlockers,
        ];
        for (var i = 0; i < names.Length; i++)
        {
            var name = Mono(names[i], "QuietText");
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            Put(grid, i, name, right: i > 1);
        }

        return Lined(grid);
    }

    private Button Row(OfficeStore store, DeckRow row)
    {
        var grid = Columns();
        grid.Height = 41;

        var deck = new DockPanel { LastChildFill = true };
        var icon = OfficeLook.DeckIcon(row.Deck, GlyphSize.Medium);
        icon.Margin = new Thickness(0, 0, 10, 0);
        DockPanel.SetDock(icon, Dock.Left);
        deck.Children.Add(icon);
        var name = Text(row.Deck.Name, "TextBody", "Ink", FontWeights.Normal);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        deck.Children.Add(name);
        Put(grid, 0, deck);

        if (row.Next is { } next)
        {
            var title = Text(next.Name, "TextBody", "Muted", FontWeights.Normal);
            Put(grid, 1, OfficeLook.WithChip(title, row.Deck.Kind == DeckKind.Area ? Strings.OfficeGoal : null));
            var complete = OfficeReleases.CriteriaClosed(row.CriteriaDone, row.CriteriaAll);
            Put(grid, 2, Number($"{row.CriteriaDone}/{row.CriteriaAll}", complete ? "Positive" : "QuietText"), right: true);
        }
        else
        {
            Put(grid, 1, Text("—", "TextBody", "QuietText", FontWeights.Normal));
        }

        Put(grid, 3, row.Todo > 0 ? Number(Count(row.Todo), "Ink") : Number("0", "QuietText"), right: true);
        Put(grid, 4, row.Today > 0 ? Number(Count(row.Today), "Ink") : Number("·", "QuietText"), right: true);
        if (row.Blockers > 0)
        {
            var mark = new StackPanel { Orientation = Orientation.Horizontal };
            mark.Children.Add(OfficeLook.Barrier());
            mark.Children.Add(Number(Count(row.Blockers), "Caution"));
            Put(grid, 5, mark, right: true);
        }

        var hover = new Border { Background = Tokens.Brush("Raised"), Opacity = 0 };
        var face = new Grid { Background = Brushes.Transparent };
        face.Children.Add(hover);
        face.Children.Add(Lined(grid));

        var button = new Button
        {
            Content = face,
            Cursor = Cursors.Hand,
            Template = Bare(),
            FocusVisualStyle = FocusRing(),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        button.MouseEnter += (_, _) => Fade(hover, on: true);
        button.MouseLeave += (_, _) => Fade(hover, on: false);
        var code = row.Deck.Code;
        button.Click += (_, _) => Scene.Go(new OfficePlace(OfficePage.Deck, code, Environment: store.Environment.Name));
        return button;
    }

    /// A row with the faint line of a table under it.
    private static FrameworkElement Lined(FrameworkElement row)
    {
        var lined = new DockPanel();
        var line = new Rule { Background = Tokens.Brush("RowLine") };
        DockPanel.SetDock(line, Dock.Bottom);
        lined.Children.Add(line);
        lined.Children.Add(row);
        return lined;
    }

    private static TextBlock Number(string text, string tone) => Text(text, "TextBody", tone, FontWeights.Normal);

    private static string Count(int number) => number.ToString(CultureInfo.CurrentCulture);

    private void OpenPanel()
    {
        if (_panel is not null)
        {
            _panel.FocusName();
            return;
        }

        _panel = new OfficeNewDeckPanel(Scene.Stores);
        _panel.Closed += ClosePanel;
        _over.Children.Add(_panel);
        _over.Visibility = Visibility.Visible;
        Motion.Appear(_panel);
        _panel.FocusName();
    }

    private void ClosePanel()
    {
        if (_panel is null)
        {
            return;
        }

        _over.Children.Clear();
        _over.Visibility = Visibility.Collapsed;
        _panel = null;
        Scene.Focus();
    }
}
