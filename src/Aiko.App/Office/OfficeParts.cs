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

    /// What the thin scroll bar takes at the right of a board: the bar of 6 at the edge and 3 before
    /// it. The columns stand this much closer to it, so they keep the widths of their heads.
    public const double BarRoom = 9;

    /// A column narrower than this takes the small head of the set: the Plan and a deck alike.
    public const double HeadRoom = 300;

    /// Where the head of a screen stands (its title line and its choices): on the edge of the page,
    /// with the same air above and under it on every screen of the Office (D-609).
    public static Thickness Head => new(Gutter, 18, Gutter, 16);

    /// The label of a section of a page (D-518): a quiet word in lower case, such as "checklist 3
    /// of 12" over the checklist. The style SectionLabel of the settings is the same.
    public static TextBlock SectionLabel(string text) => new() { Text = text, Style = StyleOf("SectionLabel"), Margin = new Thickness(0) };

    /// The gap between a section label and its list.
    public const double LabelGap = 14;

    /// What an empty column or page says, in one width (D-518): "Empty." in a column.
    /// The inset of a side panel of the Office and of a document (the tokens PanelSide, PanelTop).
    public static Thickness PanelInset => new(Tokens.Get<double>("PanelSide"), Tokens.Get<double>("PanelTop"), Tokens.Get<double>("PanelSide"), Tokens.Get<double>("PanelTop"));

    /// The head of a column: its name, quiet and cut short when the column is narrow, and its count
    /// at the right. The Plan and the deck screen take it, each with its own tones.
    /// The head of a column of the Plan (Keyline .kx-headline): the name of the horizon as a head of
    /// the set, its count at the right in the title size, and over the count a quiet line when the
    /// count needs a reason, such as the norm of an over-full day. The two stand on one bottom line.
    public static (DockPanel Line, Aiko.App.Head Name) Headline(string name, string count, string countTone, string? above)
    {
        var head = new Aiko.App.Head { Text = name, VerticalAlignment = VerticalAlignment.Bottom };
        var right = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(Tokens.Get<double>("Space12"), 0, 0, 0),
        };
        if (above is not null)
        {
            var reason = Widgets.Text(above, "TextSmall", "QuietText", FontWeights.Normal);
            reason.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(reason);
        }

        var number = Widgets.Text(count, "TextTitle", countTone, FontWeights.Normal);
        number.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(number);
        var line = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        line.Children.Add(right);
        line.Children.Add(head);
        return (line, head);
    }

    public static DockPanel ColumnHead(TextBlock name, TextBlock count)
    {
        var top = new DockPanel();
        DockPanel.SetDock(count, Dock.Right);
        top.Children.Add(count);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        top.Children.Add(name);
        return top;
    }

    public static TextBlock Empty(string text) => Empty(text, new Thickness(Gutter, 12, Gutter, 12));

    /// The one empty state of the Office: small quiet words, at most 420 wide. margin places it
    /// where the screen has its own inset: a page, a column of a month, the column of decks.
    public static TextBlock Empty(string text, Thickness margin)
    {
        var empty = Widgets.Text(text, "TextSmall", "QuietText", FontWeights.Normal);
        empty.TextWrapping = TextWrapping.Wrap;
        empty.MaxWidth = 420;
        empty.HorizontalAlignment = HorizontalAlignment.Left;
        empty.VerticalAlignment = VerticalAlignment.Top;
        empty.Margin = margin;
        return empty;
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
        var words = new System.Windows.Documents.Run(text) { Foreground = Tokens.Brush(tone) };
        line.Inlines.Add(words);
        var row = new Border
        {
            // A row without a mark stands under the words of the marked ones.
            Height = FloatingList.RowHeight,
            Padding = new Thickness(chosen is null ? FloatingList.Inset + MarkWidth() : FloatingList.Inset, 0, FloatingList.Inset, 0),
            Cursor = Cursors.Hand,
            Child = line,
            ToolTip = tip,
        };
        Widgets.LightOnHover(row);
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

        var panel = new FloatingPanel { MinWidth = 260, Margin = new Thickness(0, 0, 12, 12), Child = list };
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

    /// A word of Aiko on a page, after a hairline at the left as a quote: «Мы молодцы» (D-591).
    public static FrameworkElement Quote(FrameworkElement words)
    {
        words.Margin = new Thickness(11, 0, 0, 0);
        return new Grid { Children = { new Rule { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Left }, words } };
    }

}
