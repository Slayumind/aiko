using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The parts the deck screen and the card window share: the words of statuses and types, the chip,
/// the blocker mark, the colour of a deck and the icon buttons of the bars.
static class CardParts
{
    /// The styles of Controls.xaml (the thin scroll, the menu): read here, because the parts are
    /// drawn before they sit in a window, and FindResource finds nothing there.
    public static readonly ResourceDictionary Controls = new()
    {
        Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
    };

    public static Style StyleOf(object key) => (Style)Controls[key];

    /// The brush of a deck colour (D-476): the token Deck + the name. A colour the window has no
    /// token for is drawn muted, never in a status colour.
    public static Brush DeckBrush(string color)
    {
        var key = color switch
        {
            "foreground" => "Ink",
            "muted" or "" => "Muted",
            _ => "Deck" + char.ToUpperInvariant(color[0]) + color[1..],
        };
        return Tokens.Brush(key) ?? Tokens.Brush("Muted");
    }

    public static FrameworkElement DeckIcon(OfficeDeck? deck, GlyphSize size) =>
        deck is null
            ? Glyph.Draw("modules", size, "QuietText")
            : Glyph.Draw(IconSet.Paths.ContainsKey(deck.Icon) ? deck.Icon : "modules", size, DeckBrush(deck.Color));

    public static string ColumnName(CardStatus status) => status switch
    {
        CardStatus.Backlog => Strings.OfficeColumnBacklog,
        CardStatus.Todo => Strings.OfficeColumnTodo,
        _ => Strings.OfficeColumnDone,
    };

    /// The status as the value of a chip and a row of its list: lower case.
    public static string StatusWord(CardStatus status) => status switch
    {
        CardStatus.Backlog => Strings.OfficeStatusBacklog,
        CardStatus.Todo => Strings.OfficeStatusTodo,
        _ => Strings.OfficeStatusDone,
    };

    public static string TypeWord(CardType type) => type switch
    {
        CardType.Debt => Strings.OfficeTypeDebt,
        CardType.Idea => Strings.OfficeTypeIdea,
        CardType.Blocker => Strings.OfficeTypeBlocker,
        _ => Strings.OfficeTypeTask,
    };

    public static string FocusWord(FocusList? list) => list switch
    {
        FocusList.Today => Strings.OfficeFocusToday,
        FocusList.Tomorrow => Strings.OfficeFocusTomorrow,
        FocusList.Week => Strings.OfficeFocusWeek,
        _ => Strings.OfficeFocusNone,
    };

    public static string RepeatWord(CardRepeat repeat) => repeat switch
    {
        CardRepeat.Daily => Strings.OfficeRepeatDaily,
        CardRepeat.Weekly => Strings.OfficeRepeatWeekly,
        _ => Strings.OfficeRepeatNone,
    };

    /// Why a change was refused, in words, or null when the window has nothing to say about it.
    public static string? Refusal(OfficeResult result) => result.Refusal switch
    {
        OfficeRefusal.OpenChecklist => string.Format(CultureInfo.CurrentCulture, Strings.OfficeDoneRefused, result.Count),
        _ => null,
    };

    /// The one chip of the window (D-494): Raised ground, text 11, 18 high, 6 inside, no line.
    public static Border Chip(UIElement content) => new()
    {
        Background = Tokens.Brush("Raised"),
        Height = 18,
        Padding = new Thickness(6, 0, 6, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = content,
    };

    public static Border Chip(string text) => Chip(Mono(text, "Ink"));

    /// A text line of 11 with a chip 8 to its right.
    public static FrameworkElement WithChip(TextBlock text, string chip)
    {
        var row = new DockPanel { LastChildFill = true };
        var mark = Chip(chip);
        mark.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(mark, Dock.Right);
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(mark);
        row.Children.Add(text);
        return new Border { HorizontalAlignment = HorizontalAlignment.Left, Child = row };
    }

    /// The blocker mark (D-486): the road barrier and a word, in the colour of waiting.
    public static FrameworkElement BlockerMark(string word)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Glyph.Draw("road-barrier", GlyphSize.Small, "Caution"));
        var text = Mono(word, "Caution");
        text.Margin = new Thickness(4, 0, 0, 0);
        row.Children.Add(text);
        return row;
    }

    /// When a comment was written: "today, 19:22", "yesterday, 19:22" or "23 November, 19:22".
    public static string When(DateTimeOffset at, DateTimeOffset now)
    {
        var local = at.ToLocalTime();
        var time = local.ToString("t", CultureInfo.CurrentCulture);
        var days = DateOnly.FromDateTime(now.ToLocalTime().Date).DayNumber - DateOnly.FromDateTime(local.Date).DayNumber;
        return days switch
        {
            <= 0 => string.Format(CultureInfo.CurrentCulture, Strings.OfficeTodayAt, time),
            1 => string.Format(CultureInfo.CurrentCulture, Strings.OfficeYesterday, time),
            _ => local.ToString(Strings.Language == StringLanguage.Russian ? "d MMMM" : "MMMM d", CultureInfo.CurrentCulture) + ", " + time,
        };
    }

    /// An icon of a bar: a 16 icon in a box, muted; under the mouse the box gets the Raised ground
    /// and the icon its tone: Ink, or Positive for done and Destructive for delete (D-479).
    public static Button BarIcon(string icon, string tip, double width, double height, Action click, string hoverTone = "Ink", string tone = "Muted")
    {
        var ink = new SolidColorBrush(Tokens.Colour(tone + "Color"));
        var ground = new Border { Background = Tokens.Brush("Raised"), Opacity = 0 };
        var face = new Grid { Width = width, Height = height, Background = Brushes.Transparent };
        face.Children.Add(ground);
        face.Children.Add(Glyph.Draw(icon, GlyphSize.Medium, ink));

        var button = new Button { Content = face, Cursor = Cursors.Hand, Template = Bare(), FocusVisualStyle = FocusRing(), ToolTip = tip };
        button.MouseEnter += (_, _) => Hover(ground, ink, hoverTone, true, tone);
        button.MouseLeave += (_, _) => Hover(ground, ink, hoverTone, false, tone);
        button.Click += (_, _) => click();
        Motion.SetPress(button, true);
        WindowChromeHit(button);
        return button;
    }

    /// An icon of a bar that cannot be pressed now: quiet and pale, no hover, and a tip that says
    /// why (D-480). The tip shows because the button stays enabled and only does nothing.
    public static Button OffIcon(string icon, string tip, double width, double height)
    {
        var face = new Grid { Width = width, Height = height, Background = Brushes.Transparent };
        var glyph = Glyph.Draw(icon, GlyphSize.Medium, "QuietText");
        glyph.Opacity = 0.45;
        face.Children.Add(glyph);
        var button = new Button { Content = face, Cursor = Cursors.No, Template = Bare(), FocusVisualStyle = FocusRing(), ToolTip = tip };
        WindowChromeHit(button);
        return button;
    }

    private static void Hover(UIElement ground, SolidColorBrush ink, string hoverTone, bool on, string tone)
    {
        ground.BeginAnimation(UIElement.OpacityProperty, Motion.To(on ? 1 : 0, Motion.Or0(Motion.Hover), Motion.Standard));
        ink.BeginAnimation(SolidColorBrush.ColorProperty, Motion.To(Tokens.Colour((on ? hoverTone : tone) + "Color"), Motion.Or0(Motion.Hover)));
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
    public static System.Windows.Controls.Primitives.Popup ChoiceList(FrameworkElement under, IEnumerable<UIElement> rows)
    {
        var list = new StackPanel();
        foreach (var row in rows)
        {
            list.Children.Add(row);
        }

        var panel = new FloatingPanel { MinWidth = 260, Padding = new Thickness(0, 6, 0, 6), Margin = new Thickness(0, 0, 12, 12), Child = list };
        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = under,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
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
