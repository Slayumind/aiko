using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The small parts the Plan draws in its columns and in its panel, in the look of the series
/// (DESIGN, «Направление экранов»): a deck with its icon in its colour, a row with its sign, a
/// quiet label, a pair of a word and a value, a line of the table of decks.
sealed class PlanLook(IReadOnlyList<OfficeStore> stores)
{
    /// The column of signs: «[x]» in the small type.
    public const double SignWidth = 22;

    /// The column of signs of the lines of the panel: «16/20».
    public const double LineSignWidth = 40;

    /// The room between the sign and the text of a row.
    public const double SignGap = 6;

    /// The room between a deck icon and its name.
    public const double IconGap = 8;

    /// The deck of a code in any environment: a code is one deck in the whole Office (D-529).
    public OfficeDeck? Deck(string code) =>
        code.Length == 0 ? null : stores.Select(store => store.Office.FindDeck(code)).FirstOrDefault(deck => deck is not null);

    /// The name of a deck; the cards without a deck are «Другое».
    public string DeckName(string code) => code.Length == 0 ? Strings.PlanOther : Deck(code)?.Name ?? code;

    /// The brush of a deck in a bar or a chart. «Другое» has BarTrack, a grey that no deck gets: Muted
    /// is one of the thirteen colours, so the rest looked like a deck of that colour.
    public Brush BarBrush(string? code) => string.IsNullOrEmpty(code) ? Tokens.Brush("BarTrack") : OfficeLook.DeckBrush(Deck(code)?.Color);

    /// The icon of a deck in its colour; «Другое» has the box in Muted.
    public FrameworkElement DeckIcon(string code) => DeckIcon(code, "Muted");

    /// The icon of a deck in the list that names the colours of a chart: «Другое» has the grey of its bar.
    public FrameworkElement LegendIcon(string code) => DeckIcon(code, "BarTrack");

    private FrameworkElement DeckIcon(string code, string rest)
    {
        var icon = Deck(code) is { } deck ? OfficeLook.DeckIcon(deck, GlyphSize.List) : Glyph.Draw("box", GlyphSize.List, rest);
        icon.Margin = new Thickness(0, 0, IconGap, 0);
        return icon;
    }

    /// The step above the head of a group in a column: of a deck on the Plan, of a release in a deck.
    public static double HeadStep => Tokens.Get<double>("Space8");

    /// The step above a release by months, which has no head over it.
    public static double ReleaseStep => Tokens.Get<double>("Space6");

    /// The words of an empty column, on the line of the first row of the columns beside it. step: what
    /// that row has above it, HeadStep or ReleaseStep.
    public static TextBlock EmptyColumn(string words, double step)
    {
        var empty = Small(words, "QuietText");
        empty.TextWrapping = TextWrapping.Wrap;
        empty.Margin = new Thickness(0, step, 0, 0);
        return empty;
    }

    /// The head of a deck group: its icon, its name and its count on the right. Selected, the name
    /// is in brackets and ink. No count when the title above already says the same number.
    /// Not lit, it goes under the veil with its rows.
    public FrameworkElement DeckHead(string code, int? count, bool selected, Action click, bool lit = true)
    {
        var row = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, HeadStep, 0, 4) };
        if (count is { } shown)
        {
            var number = Small(shown.ToString(CultureInfo.CurrentCulture), "QuietText");
            number.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
        }

        var icon = DeckIcon(code);

        // The icon stands in the middle of the column of the signs «[ ]» below it, and the name over
        // the titles of the rows, past their signs.
        var side = (SignWidth - (double)GlyphSize.List) / 2;
        icon.Margin = new Thickness(side, 0, side + SignGap, 0);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        var name = Lined(BracketChoice.Option(DeckName(code), selected));
        name.FontWeight = FontWeights.Medium;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(name);
        if (!selected)
        {
            Widgets.FadeOnHover(row, name, "Muted");
        }

        OnClick(row, click);
        if (lit)
        {
            return row;
        }

        var veiled = new Grid();
        veiled.Children.Add(row);
        Spotlight.Shade(veiled);
        return veiled;
    }

    /// A row of a column: the sign, the title that wraps and the meta on the right. Dim rows fade
    /// to BarTrack; under the mouse a title grows one step brighter.
    public static Grid Row(PlanRow row, string? meta, bool lit, bool selected) => Row(row.Sign, row.Title, row.Done, meta, lit, selected);

    /// A row of any list of the series: the cards of a deck draw with it too. under: what stands below
    /// the title in a taller row, as the line and the bar of a release by months. signs: false in a list where no row can have a sign:
    /// its titles start at the edge of the column, under its head.
    public static Grid Row(StateSign? sign, string title, bool done, string? meta, bool lit, bool selected, FrameworkElement? under = null, bool signs = true)
    {
        // A chosen row stands on a plate of Raised that reaches half of the gap between two columns
        // on both sides (D-628, Cyberlution); the words keep their places.
        var reach = selected ? Tokens.Get<double>("Space10") : 0;
        var step = under is null ? Tokens.Get<double>("Space2") : ReleaseStep;
        var grid = new Grid
        {
            Background = selected ? Tokens.Brush("Raised") : Brushes.Transparent,
            Cursor = Cursors.Hand,
            Margin = selected ? new Thickness(-reach, 0, -reach, 0) : new Thickness(0, step, 0, step),
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(reach + (signs ? SignWidth + SignGap : 0)) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(reach) });
        // The plate takes the room of the row's own step above and below, so the rows keep their places.
        var inside = selected ? new Thickness(0, step, 0, step) : default;
        if (under is not null)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            under.Margin = new Thickness(0, 0, 0, inside.Bottom);
            inside.Bottom = 0;
            Grid.SetRow(under, 1);
            Grid.SetColumn(under, 1);
            Grid.SetColumnSpan(under, 2);
            grid.Children.Add(under);
        }

        if (sign is { } state)
        {
            var mark = Lined(SignMark.Create(state));
            mark.HorizontalAlignment = HorizontalAlignment.Left;
            mark.VerticalAlignment = VerticalAlignment.Top;
            mark.Margin = new Thickness(reach, inside.Top, 0, inside.Bottom);
            grid.Children.Add(mark);
        }

        var tone = selected ? "Ink" : done ? "QuietText" : "Muted";
        var words = Small(title, tone);
        words.TextWrapping = TextWrapping.Wrap;
        words.VerticalAlignment = VerticalAlignment.Top;
        words.Margin = inside;
        Grid.SetColumn(words, 1);
        grid.Children.Add(words);
        if (!selected)
        {
            Widgets.FadeOnHover(grid, words, tone, "Ink");
        }

        if (meta is not null)
        {
            var right = Small(meta, "QuietText");
            right.VerticalAlignment = VerticalAlignment.Top;
            right.Margin = new Thickness(SignGap, inside.Top, 0, inside.Bottom);
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);
        }

        // Not chosen while something else is: the veil of the light, as everywhere (D-609).
        if (!lit)
        {
            Spotlight.Shade(grid);
        }

        grid.ToolTip = title;
        return grid;
    }

    /// The meta of a row: nothing for a card, «N/M» of the criteria of a release, «цель · N/M» of a
    /// goal.
    public static string? Meta(PlanRow row, PlanScale scale)
    {
        if (scale == PlanScale.Day)
        {
            return null;
        }

        var count = Ratio(row);
        return row.Goal ? string.Format(CultureInfo.CurrentCulture, Strings.PlanGoalMeta, count) : count;
    }

    /// Why a column of the Plan is empty and what to do (AIKO-623, D-588). An empty week right after
    /// a new week says that its unfinished cards went first into Later.
    /// With no deck anywhere the first column says where cards come from, and the others are
    /// quiet (D-602). With decks and no card yet there is nothing to drag: the first column says how
    /// to make the first card.
    public static string EmptyWords(PlanScale scale, int column, int carried, bool noDecks = false, bool noCards = false) => (scale, column) switch
    {
        (_, 0) when noDecks => Strings.PlanNoDecks,
        _ when noDecks => "",
        (PlanScale.Day, 0) when noCards => InputMap.Fill(Strings.PlanNoCards),
        (PlanScale.Day, _) when noCards => "",
        (PlanScale.Day, 0) => Strings.PlanEmptyToday,
        (PlanScale.Day, 1) => Strings.OfficeEmptyTomorrow,
        (PlanScale.Day, _) => carried > 0 ? string.Format(CultureInfo.CurrentCulture, Strings.PlanWeekCarried, carried) : Strings.PlanEmptyWeek,
        (_, 0) => Strings.PlanEmptyThisMonth,
        (_, 1) => Strings.PlanEmptyNextMonth,
        _ => InputMap.Fill(Strings.PlanEmptyLaterMonths),
    };

    /// The month of a release inside a line, as each language writes it: «декабрь», "December";
    /// «позже» for a release without a month.
    public static string MonthWord(string? month) => DateWords.Month(month) ?? Strings.DeckLater;

    /// «13/28».
    public static string Ratio(PlanRow row) => string.Format(CultureInfo.InvariantCulture, "{0}/{1}", row.Ticked, row.Total);

    /// «7 из 10».
    public static string CountOf(int part, int all) => string.Format(CultureInfo.CurrentCulture, Strings.PlanCountOf, part, all);

    /// A text of the small type, 12, in the line of the mockups.
    public static TextBlock Small(string text, string tone) => Lined(Widgets.Text(text, "TextSmall", tone, FontWeights.Normal));

    /// A text of the body type, 13: the words of the panel.
    public static TextBlock Body(string text, string tone) => Lined(Widgets.Text(text, "TextBody", tone, FontWeights.Normal));

    /// The line of the mockups, 1.45 of the text, so wrapped titles and lists breathe as there.
    public static TextBlock Lined(TextBlock text)
    {
        text.LineHeight = Math.Round(text.FontSize * LineShare);
        text.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        return text;
    }

    private static double LineShare => Tokens.Get<double>("LineShare");

    /// A quiet label of the panel, such as «Критерии», with the step above it.
    public static TextBlock Label(string text, bool first = false)
    {
        var label = Body(text, "QuietText");
        label.Margin = new Thickness(0, first ? 0 : 12, 0, 0);
        label.TextWrapping = TextWrapping.Wrap;
        return label;
    }

    /// A word and its value in ink, as «Взято 10 из 10»; over the norm, in the colour of waiting.
    /// wordWidth is the column of the words: the search has longer ones. The word stands at the
    /// first line of a value that wraps.
    public static FrameworkElement Pair(string word, string value, bool over = false, double wordWidth = 82)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(wordWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var label = Body(word, "QuietText");
        label.VerticalAlignment = VerticalAlignment.Top;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.Margin = new Thickness(0, 0, 8, 0);
        grid.Children.Add(label);
        var text = Body(value, over ? "Caution" : "Ink");
        text.TextWrapping = TextWrapping.Wrap;
        text.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        return grid;
    }

    /// A line of a list in the panel: the sign or the count of the criteria in its column, the title
    /// muted and ink under the mouse.
    public static FrameworkElement Line(string sign, string signTone, string title, Action? click) =>
        Line(Small(sign, signTone), title, click);

    /// A line of a list with a sign of its own: the state sign of a card (SignMark).
    public static FrameworkElement Line(TextBlock mark, string title, Action? click)
    {
        var grid = new Grid { Background = Brushes.Transparent };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LineSignWidth + SignGap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        mark.Width = LineSignWidth;
        mark.TextAlignment = TextAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Top;
        grid.Children.Add(mark);
        var text = Small(title, "Muted");
        text.TextWrapping = TextWrapping.Wrap;
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        if (click is not null)
        {
            grid.Cursor = Cursors.Hand;
            Widgets.FadeOnHover(grid, text, "Muted");
            OnClick(grid, click);
        }

        return grid;
    }

    /// An item of a checklist or of the criteria: the sign and the text in ink.
    public static FrameworkElement Item(bool done, string text)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SignWidth + SignGap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var mark = Lined(SignMark.Create(done ? StateSign.Done : StateSign.Open));
        mark.HorizontalAlignment = HorizontalAlignment.Left;
        mark.VerticalAlignment = VerticalAlignment.Top;
        grid.Children.Add(mark);
        var words = Small(text, "Ink");
        words.TextWrapping = TextWrapping.Wrap;
        Grid.SetColumn(words, 1);
        grid.Children.Add(words);
        return grid;
    }

    /// A click on an element: the mouse went up on it.
    public static void OnClick(UIElement element, Action click)
    {
        element.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            click();
        };
    }
}
