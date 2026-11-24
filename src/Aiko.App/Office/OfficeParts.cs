using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Aiko.App;

/// The frame parts of the Office screens: the root with the thin scroll and the menus of the
/// window, the columns with their lines, a row that lights up, the menu of a row and the list
/// that floats under a chip.
static class OfficeParts
{
    /// The styles of Controls.xaml (the thin scroll, the menu): read here, because the parts are
    /// drawn before they sit in a window, and FindResource finds nothing there.
    public static readonly ResourceDictionary Controls = new()
    {
        Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
    };

    public static Style StyleOf(object key) => (Style)Controls[key];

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

    /// A row of a list that floats over the window (the repeat list of the mockup): "[x] text" with
    /// the mark in Positive for the chosen one and QuietText for the others (D-493), Raised under
    /// the mouse.
    public static Border ChoiceRow(string text, bool? chosen, Action pick, string? tip = null)
    {
        var line = new TextBlock { FontFamily = Tokens.Mono, FontSize = Tokens.Get<double>("TextBody"), VerticalAlignment = VerticalAlignment.Center };
        if (chosen is { } on)
        {
            line.Inlines.Add(new System.Windows.Documents.Run(on ? "[x] " : "[ ] ") { Foreground = Tokens.Brush(on ? "Positive" : "QuietText") });
        }

        var words = new System.Windows.Documents.Run(text) { Foreground = Tokens.Brush(chosen == true ? "Ink" : "Muted") };
        line.Inlines.Add(words);
        var row = new Border
        {
            // A row without a mark stands under the words of the marked ones.
            Padding = new Thickness(chosen is null ? 14 + MarkWidth() : 14, 4, 14, 4),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = line,
            ToolTip = tip,
        };
        row.MouseEnter += (_, _) =>
        {
            row.Background = Tokens.Brush("Raised");
            words.Foreground = Tokens.Brush("Ink");
        };
        row.MouseLeave += (_, _) =>
        {
            row.Background = Brushes.Transparent;
            words.Foreground = Tokens.Brush(chosen == true ? "Ink" : "Muted");
        };
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            pick();
        };
        return row;
    }

    /// The width of "[x] " in the mono face of the body.
    private static double MarkWidth()
    {
        var mark = new TextBlock { Text = "[x] ", FontFamily = Tokens.Mono, FontSize = Tokens.Get<double>("TextBody") };
        mark.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Round(mark.DesiredSize.Width);
    }

    /// A list that floats under a chip (.rp of the mockup): 260 wide at least, 6 above and below.
    public static Popup ChoiceList(FrameworkElement under, IEnumerable<UIElement> rows)
    {
        var list = new StackPanel();
        foreach (var row in rows)
        {
            list.Children.Add(row);
        }

        var panel = new FloatingPanel { MinWidth = 260, Padding = new Thickness(0, 6, 0, 6), Margin = new Thickness(0, 0, 12, 12), Child = list };
        var popup = new Popup
        {
            PlacementTarget = under,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            AllowsTransparency = true,
            StaysOpen = false,
            Child = new Border { LayoutTransform = PopupZoom.Of(under), Child = panel },
        };
        return popup;
    }

    /// The line between the rows of a floating list.
    public static FrameworkElement ListLine() => new Rule { Margin = new Thickness(0, 4, 0, 4) };
}
