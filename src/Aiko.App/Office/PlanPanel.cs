using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The panel at the right of the Plan (DESIGN, «Экран — картинка и панель справа») for a deck or a
/// column selected. A card or a release stands in the panel as itself (OfficeDocumentPage, D-579);
/// without a selection there is no panel (D-572). The words are the words of the mockup.
sealed class PlanPanel(PlanLook look, IReadOnlyList<string> columnNames, int carried, Action<PlanPick> select)
{
    /// The inside of the panel of the series, as on the mockups: 16 at the sides, 18 above and below.
    private const double Side = 16;
    private const double Top = 18;

    /// The panel of a deck or a column, or null for any other selection.
    public FrameworkElement? Show(PlanBoard board, PlanPick? pick)
    {
        if (pick?.Kind is not (PlanPickKind.Deck or PlanPickKind.Column))
        {
            return null;
        }

        var panel = new StackPanel { Margin = new Thickness(Side, Top, Side, Top) };
        var parts = pick.Kind == PlanPickKind.Deck ? Deck(board, pick.Deck!) : Column(board, pick.Column);
        foreach (var part in parts)
        {
            if (panel.Children.Count > 0 && part.Margin == default)
            {
                part.Margin = new Thickness(0, 4, 0, 0);
            }

            panel.Children.Add(part);
        }

        return panel;
    }

    /// A deck: its rows by the columns of the scale.
    private IEnumerable<FrameworkElement> Deck(PlanBoard board, string deck)
    {
        var name = look.DeckName(deck);
        yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, board.Scale == PlanScale.Day ? Strings.PlanDeckWeek : Strings.PlanDeckMonths, name), first: true);
        foreach (var column in board.Columns)
        {
            var rows = column.Rows.Where(row => row.Deck == deck).ToList();
            if (rows.Count == 0)
            {
                continue;
            }

            yield return PlanLook.Label(columnNames[column.Index] + " · " + rows.Count.ToString(CultureInfo.CurrentCulture));
            foreach (var row in rows)
            {
                yield return Line(row, board.Scale, board);
            }
        }
    }

    /// A column: its rows by deck.
    private IEnumerable<FrameworkElement> Column(PlanBoard board, int index)
    {
        var column = board.Columns[index];
        yield return PlanLook.Label(columnNames[index] + " · " + column.Count.ToString(CultureInfo.CurrentCulture), first: true);
        if (column.Count == 0)
        {
            var empty = PlanLook.Small(PlanLook.EmptyWords(board.Scale, index, carried), "Muted");
            empty.TextWrapping = TextWrapping.Wrap;
            yield return empty;
        }

        foreach (var group in column.Groups)
        {
            yield return look.DeckHead(group.Deck, group.Rows.Count, selected: false, () => select(PlanPick.OfDeck(group.Deck)));
            foreach (var row in group.Rows)
            {
                yield return Line(row, board.Scale, board);
            }
        }
    }

    /// A line of a list: the sign of a card or the count of a release; a click selects it when it
    /// stands on the board.
    private FrameworkElement Line(PlanRow row, PlanScale scale, PlanBoard? board)
    {
        var mark = scale == PlanScale.Day && row.Sign is { } state
            ? SignMark.Create(state)
            : PlanLook.Small(PlanLook.Ratio(row), "QuietText");
        Action? click = board is null ? null : () => select(PlanSelection.OfRow(row, scale));
        var line = PlanLook.Line(mark, row.Title, click);
        line.Margin = new Thickness(0, 4, 0, 0);
        return line;
    }
}
