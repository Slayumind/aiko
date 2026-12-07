using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The parts the search draws, in the look of the series and of the Plan (PlanLook): the query
/// line with its block caret, a filter of the filter row, the head of a group, a row with its sign,
/// title, place and date, and the words of dates, months and columns.
sealed class SearchLook(PlanLook plan)
{
    /// The columns of a row, as on the mockup: 4ch of signs, the title, the place, 7ch of date. The
    /// place is a little wider than the 17em of the mockup, so «Garden Planner App · сделать» fits.
    private const double SignColumn = 30;
    private const double WhereColumn = 222;
    private const double DateColumn = 50;
    private const double Gap = 10;

    public PlanLook Plan => plan;

    /// The name of a deck; a card without one is in «Другое».
    public string DeckName(string? code) => plan.DeckName(code ?? "");

    /// «› 3D▌  найдено 4 · обе среды»; with an empty query «в архиве 1 · обе среды»; when nothing
    /// is found, only the query.
    public FrameworkElement QueryLine(string query, SearchFound found, bool both)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        var typed = PlanLook.Body("› " + query, "Ink");
        typed.FontWeight = FontWeights.Medium;
        line.Children.Add(typed);
        line.Children.Add(new Border
        {
            Width = 7,
            Height = 14,
            Margin = new Thickness(1, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = Tokens.Brush("Ink"),
        });
        if (found.Count == 0)
        {
            return line;
        }

        var words = string.Format(CultureInfo.CurrentCulture, found.Empty ? Strings.SearchRecent : Strings.SearchFound, found.Count);
        var count = PlanLook.Body(both ? words + " · " + Strings.PlanBothEnvironments : words, "QuietText");
        count.Margin = new Thickness(14, 0, 0, 0);
        line.Children.Add(count);
        return line;
    }

    /// One filter of the filter row: «[все] 4» when chosen, «релизы 1» when not. A click chooses it.
    public FrameworkElement Filter(string label, int count, bool chosen, Action click)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        var name = PlanLook.Small(BracketChoice.Bracketed(label, chosen), chosen ? "Ink" : "QuietText");
        row.Children.Add(name);
        var number = PlanLook.Small(count.ToString(CultureInfo.CurrentCulture), "Muted");
        number.Margin = new Thickness(6, 0, 0, 0);
        row.Children.Add(number);
        if (!chosen)
        {
            Brighten(row, name, "QuietText", "Ink");
        }

        PlanLook.OnClick(row, click);
        return row;
    }

    /// «Разговоры 1» over the rows of a group.
    public FrameworkElement GroupHead(SearchFoundGroup group, bool first)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, first ? 8 : 14, 0, 4) };
        row.Children.Add(PlanLook.Small(GroupName(group.Group), "Muted"));
        var count = PlanLook.Small(group.Total.ToString(CultureInfo.CurrentCulture), "QuietText");
        count.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(count);
        return row;
    }

    /// «и ещё 40» under a group that shows only its first rows.
    public FrameworkElement More(int more)
    {
        var text = PlanLook.Small(string.Format(CultureInfo.CurrentCulture, Strings.SearchMore, more), "QuietText");
        text.Margin = new Thickness(SignColumn + Gap, 3, 0, 3);
        return text;
    }

    /// A row: the sign, the title with the match in ink and a release's «13/28» quiet at its right,
    /// as on the Plan, the place with the deck icon, the date. A dim row fades to BarTrack; under the mouse the title grows
    /// brighter. The selected title is ink.
    public Grid Row(SearchItem item, string where, bool lit, bool selected)
    {
        var grid = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 3, 0, 3) };
        foreach (var width in new[] { SignColumn, Gap })
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
        }

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foreach (var width in new[] { Gap, WhereColumn, Gap, DateColumn })
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
        }

        Put(grid, 0, Sign(item, lit));
        var tone = !lit ? "BarTrack" : selected ? "Ink" : "Muted";
        var title = Title(item.Title, tone);
        Put(grid, 2, WithCount(title, item.Count, lit));
        if (!selected)
        {
            Brighten(grid, title, tone, lit ? "Ink" : "Muted");
        }

        Put(grid, 4, Where(item, where, lit));
        var date = PlanLook.Small(Date(item.When), lit ? "QuietText" : "BarTrack");
        date.HorizontalAlignment = HorizontalAlignment.Right;
        Put(grid, 6, date);
        grid.ToolTip = string.Concat(item.Title.Select(part => part.Text));
        return grid;
    }

    /// The title cut at the matches: the match in ink and the medium weight, so it stands out of a
    /// dim title too; the rest in its tone.
    public static TextBlock Title(IReadOnlyList<TextPart> parts, string tone)
    {
        var text = PlanLook.Small("", tone);
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        foreach (var part in parts)
        {
            text.Inlines.Add(part.Match ? new Run(part.Text) { Foreground = Tokens.Brush("Ink"), FontWeight = FontWeights.Medium } : new Run(part.Text));
        }

        return text;
    }

    /// «Разговоры», «Релизы», «Карточки», «Архив».
    public static string GroupName(SearchGroup group) => group switch
    {
        SearchGroup.Conversations => Strings.SearchConversations,
        SearchGroup.Releases => Strings.SearchReleases,
        SearchGroup.Cards => Strings.SearchCards,
        _ => Strings.SearchArchive,
    };

    /// The month of a release inside a line, as each language writes it: «декабрь», "December";
    /// «позже» for later.
    public static string MonthWord(DateOnly? month)
    {
        if (month is not { } day)
        {
            return Strings.SearchLater;
        }

        var name = OfficeLook.Culture.DateTimeFormat.MonthNames[day.Month - 1];
        return Strings.Language == StringLanguage.Russian ? name.ToLower(OfficeLook.Culture) : name;
    }

    /// The column of a card in a line: «бэклог», «сделать», «готово».
    public static string StatusWord(CardStatus? status) => status switch
    {
        CardStatus.Todo => Strings.OfficeStatusTodo,
        CardStatus.Done => Strings.OfficeStatusDone,
        _ => Strings.OfficeStatusBacklog,
    };

    /// The name of a column: «Бэклог», «Сделать», «Готово».
    public static string ColumnName(CardStatus status) => status switch
    {
        CardStatus.Todo => Strings.OfficeColumnTodo,
        CardStatus.Done => Strings.OfficeColumnDone,
        _ => Strings.OfficeColumnBacklog,
    };

    /// «4 дек», "Dec 4" at the right of a row: three letters of the month in both languages, where
    /// Russian would write «нояб.».
    public static string Date(DateTimeOffset? when)
    {
        if (when is not { } at)
        {
            return "";
        }

        var local = at.ToLocalTime();
        var month = OfficeLook.Culture.DateTimeFormat.MonthNames[local.Month - 1];
        var shortMonth = month[..Math.Min(3, month.Length)];
        return string.Format(CultureInfo.CurrentCulture, Strings.SearchRowDate, local.Day,
            Strings.Language == StringLanguage.Russian ? shortMonth.ToLower(OfficeLook.Culture) : shortMonth);
    }

    /// «25 ноября», "November 25" in the panel.
    public static string Day(DateTimeOffset when) => when.ToLocalTime().ToString(Strings.SearchDayFormat, OfficeLook.Culture);

    /// The sign of the row, the same column for every row; a release without a session has none
    /// there, its count stands at the right of its name (D-583).
    private static FrameworkElement Sign(SearchItem item, bool lit)
    {
        TextBlock mark = item.Sign is { } sign ? PlanLook.Lined(SignMark.Create(sign)) : PlanLook.Small("", "QuietText");
        mark.Width = SignColumn;
        mark.TextAlignment = TextAlignment.Center;
        if (!lit)
        {
            mark.Foreground = Tokens.Brush("BarTrack");
        }

        return mark;
    }

    /// The place of a row with the icon of its deck in its colour; a conversation has no deck.
    private FrameworkElement Where(SearchItem item, string where, bool lit)
    {
        var row = new DockPanel();
        if (item.Group != SearchGroup.Conversations)
        {
            var icon = plan.DeckIcon(item.Deck ?? "");
            icon.Margin = new Thickness(0, 0, 6, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            if (!lit && icon is GlyphMark glyph)
            {
                glyph.Brush = Tokens.Brush("BarTrack");
            }

            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
        }

        var text = PlanLook.Small(where, lit ? "QuietText" : "BarTrack");
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(text);
        return row;
    }

    /// The title with «13/28» quiet at its right, as the meta of a row of the Plan.
    private static FrameworkElement WithCount(TextBlock title, string? count, bool lit)
    {
        if (count is null)
        {
            return title;
        }

        var line = new DockPanel();
        var number = PlanLook.Small(count, lit ? "QuietText" : "BarTrack");
        number.Margin = new Thickness(Gap, 0, 0, 0);
        number.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(number, Dock.Right);
        line.Children.Add(number);
        line.Children.Add(title);
        return line;
    }

    private static void Put(Grid grid, int column, UIElement child)
    {
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }

    /// The text grows one step brighter while the mouse is over the element, with the one fade.
    private static void Brighten(UIElement over, TextBlock text, string tone, string hover)
    {
        var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush(tone)).Color);
        text.Foreground = ink;
        Widgets.FadeOnHover(over, ink, tone, hover);
    }
}
