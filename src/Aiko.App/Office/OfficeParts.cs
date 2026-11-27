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

    /// The left and right edge of a page (the token PageGutter): the bar, the columns, the tables
    /// and the document windows start their text here.
    public static double Gutter => Tokens.Get<double>("PageGutter");

    /// The step above and below the text of a row of a list. Every list of the Office has it, so
    /// a card stands the same in a deck, in focus, on the roadmap and in a release.
    public const double RowStep = 6;

    /// The padding of a row of a column: the gutter on both sides and the row step.
    public static Thickness RowPadding => new(Gutter, RowStep, Gutter, RowStep);

    /// Columns side by side with a faint line between them, as in the mockups. The line is the
    /// line of a table (RowLine): every column screen draws it here.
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
                var rule = new Rule { Orientation = Orientation.Vertical, Background = Tokens.Brush("RowLine"), HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(rule, i);
                grid.Children.Add(rule);
            }
        }

        return grid;
    }

    /// The head of a column (D-518): its name with a capital letter, the number of what it holds on
    /// the right, and quiet lines under it, such as the kind and the day of a focus list.
    public static FrameworkElement ColumnHead(string name, int? count, params UIElement[] below)
    {
        var first = new DockPanel();
        if (count is { } number)
        {
            var quiet = Widgets.Mono(number.ToString(System.Globalization.CultureInfo.CurrentCulture), "QuietText");
            DockPanel.SetDock(quiet, Dock.Right);
            first.Children.Add(quiet);
        }

        var title = Widgets.Text(name, "TextBody", "Ink", FontWeights.Medium);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        first.Children.Add(title);
        var head = new StackPanel { Margin = new Thickness(Gutter, 12, Gutter, RowStep) };
        head.Children.Add(first);
        foreach (var line in below)
        {
            head.Children.Add(line);
        }

        return head;
    }

    /// A quiet line under the name of a column, in the type of a section label.
    public static TextBlock HeadLine(string text, string tone = "QuietText")
    {
        var line = Widgets.Mono(text, tone);
        line.Margin = new Thickness(0, 2, 0, 0);
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        return line;
    }

    /// The name of a release or a goal over its cards in a column, and their number on the right.
    public static DockPanel GroupHead(FrameworkElement title, int count)
    {
        var row = new DockPanel { LastChildFill = true, Margin = new Thickness(Gutter, 10, Gutter, 3) };
        var number = Widgets.Mono(count.ToString(System.Globalization.CultureInfo.CurrentCulture), "QuietText");
        number.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(number, Dock.Right);
        row.Children.Add(number);
        row.Children.Add(title);
        return row;
    }

    /// The name of an environment over its cards in a column, when the Office shows two (D-528), and
    /// on the right what its group counts. lined sets the group apart by the line of a table, as in
    /// the columns of Focus; a table, whose rows have lines of their own, needs none.
    public static FrameworkElement EnvironmentHead(string name, FrameworkElement right, bool lined)
    {
        var row = new DockPanel { LastChildFill = true, Margin = new Thickness(Gutter, 10, Gutter, 3) };
        right.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        var title = Widgets.Mono(name, "Muted");
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(title);
        return !lined
            ? row
            : new PixelBorder { BorderBrush = Tokens.Brush("RowLine"), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 8, 0, 0), Child = row };
    }

    /// The label of a section of a page (D-518): a quiet word in lower case, such as "checklist 3
    /// of 12" over the checklist. The style SectionLabel of the settings is the same.
    public static TextBlock SectionLabel(string text) => new() { Text = text, Style = StyleOf("SectionLabel"), Margin = new Thickness(0) };

    /// The gap between a section label and its list.
    public const double LabelGap = 14;

    /// What an empty column or page says, in one width (D-518): "Empty." in a column.
    public static TextBlock Empty(string text)
    {
        var empty = Widgets.Text(text, "TextSmall", "QuietText", FontWeights.Normal);
        empty.TextWrapping = TextWrapping.Wrap;
        empty.MaxWidth = 420;
        empty.HorizontalAlignment = HorizontalAlignment.Left;
        empty.VerticalAlignment = VerticalAlignment.Top;
        empty.Margin = new Thickness(Gutter, 12, Gutter, 12);
        return empty;
    }

    /// A row that lights up under the mouse, as the rows of the mockups do, with the fade of every
    /// hover. Rows of a column take RowPadding.
    public static Border Row(UIElement child, Thickness padding)
    {
        var row = new Border { Child = child, Padding = padding, Cursor = Cursors.Hand };
        Widgets.LightOnHover(row);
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

        var tone = chosen == true ? "Ink" : "Muted";
        var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush(tone)).Color);
        var words = new System.Windows.Documents.Run(text) { Foreground = ink };
        line.Inlines.Add(words);
        var row = new Border
        {
            // A row without a mark stands under the words of the marked ones.
            Padding = new Thickness(chosen is null ? 14 + MarkWidth() : 14, 4, 14, 4),
            Cursor = Cursors.Hand,
            Child = line,
            ToolTip = tip,
        };
        Widgets.LightOnHover(row);
        Widgets.FadeOnHover(row, ink, tone, "Ink");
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

    /// The same line inside a context menu. A menu wraps any other element in a menu item of a
    /// full row height, so the line came with an empty row under it; a Separator is not wrapped.
    public static Separator MenuLine()
    {
        var line = new FrameworkElementFactory(typeof(Rule));
        line.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 4));
        return new Separator { Template = new ControlTemplate(typeof(Separator)) { VisualTree = line }, Focusable = false };
    }
}
