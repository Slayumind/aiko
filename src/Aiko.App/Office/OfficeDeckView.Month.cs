using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// A deck by months (D-595): its releases along the row of a release, this month, the next one,
/// later and shipped. A release has the bar of its criteria in the colour of the deck; a release
/// with no criterion ticked has a bar of 1 px, a shipped one none. A click selects a release and
/// its page comes in the panel; Enter opens it whole. A release is dragged into another month.
sealed partial class OfficeDeckView
{


    /// The months of the deck as drawn last, for the arrows and a drag.
    private IReadOnlyList<DeckMonthColumn> _months = [];
    private readonly List<DeckMonthRow> _shownReleases = [];

    /// The names of the four columns, the words of the Plan in the month scale (D-588) and Shipped.
    private static IReadOnlyList<string> MonthNames() =>
    [
        string.Format(CultureInfo.CurrentCulture, Strings.PlanMonthThis, MonthWord(0)),
        string.Format(CultureInfo.CurrentCulture, Strings.PlanMonthNext, MonthWord(1)),
        Strings.OfficeRoadmapLater,
        Strings.DecksShipped,
    ];

    private static string MonthWord(int ahead) => DateWords.Month(OfficeStore.Today.AddMonths(ahead).Month);

    /// The heads of the four months in their own row, riding the sideways scroll as the days do.
    private FrameworkElement MonthHeads()
    {
        var names = MonthNames();
        _headGrid = BoardColumns([.. _months.Select((column, at) => MonthHead(names[at], column.Rows.Count))]);
        _headGrid.Margin = new Thickness(Edge, 0, Edge, 16);
        _headGrid.HorizontalAlignment = HorizontalAlignment.Left;
        _headScroll.Content = _headGrid;
        (_headScroll.Parent as Panel)?.Children.Remove(_headScroll);
        var block = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        block.Children.Add(rule);
        block.Children.Add(_headScroll);
        return block;
    }

    private static FrameworkElement MonthHead(string name, int count)
    {
        var top = new DockPanel();
        var number = PlanLook.Small(count.ToString(CultureInfo.CurrentCulture), "Muted");
        DockPanel.SetDock(number, Dock.Right);
        top.Children.Add(number);
        var label = PlanLook.Small(name, "QuietText");
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        top.Children.Add(label);
        return top;
    }

    /// The releases of the four months in one scroll.
    private Grid MonthColumns()
    {
        _shownReleases.Clear();
        _rowGrid = BoardColumns([.. _months.Select((column, at) => (FrameworkElement)MonthRows(column, at))]);
        _rowGrid.Margin = new Thickness(Edge, 10, Edge - OfficeParts.BarRoom, 16);
        _rowGrid.HorizontalAlignment = HorizontalAlignment.Left;
        FitColumns();
        return _rowGrid;
    }

    private StackPanel MonthRows(DeckMonthColumn column, int index)
    {
        var panel = new StackPanel { Background = Brushes.Transparent };
        if (column.Rows.Count == 0)
        {
            panel.Children.Add(OfficeParts.Empty(Strings.DeckMonthEmpty, new Thickness(0)));
        }

        foreach (var row in column.Rows)
        {
            panel.Children.Add(ReleaseRow(row, index));
        }

        if (column.When != DeckMonth.Shipped)
        {
            _drag.Column(panel, panel);
        }

        return panel;
    }

    /// One release: its name, «критерии 14 из 28 · карточки 34 из 44» and the bar of its criteria;
    /// a shipped one «[x] name» and the day it shipped. The selected one is in brackets, without a
    /// ground; the others go under the veil of the light (D-609).
    private FrameworkElement ReleaseRow(DeckMonthRow row, int column)
    {
        var selected = _pick is { Kind: DeckPickKind.Release } pick && pick.Number == row.Release.Number;
        var shaded = new Grid();
        shaded.Children.Add(ReleaseWords(row, selected, bright: selected));
        if (_pick is not null && !selected)
        {
            Spotlight.Shade(shaded);
        }

        var element = new Border
        {
            Background = Brushes.Transparent,
            Padding = new Thickness(12, 10, 12, 12),
            Cursor = Cursors.Hand,
            Child = shaded,
        };
        Hover.On(element);
        element.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                _opened = true;
                OpenWhole();
            }
        };
        void Click() => Once(() => Select(DeckPick.OfRelease(row.Release.Number)));
        if (row.Shipped)
        {
            element.MouseLeftButtonUp += (_, _) => Click();
        }
        else
        {
            var id = _shownReleases.Count;
            _shownReleases.Add(row);

            // In the air the release is bright, as a card is.
            _drag.Watch(element, id, column, Click, () => ReleaseWords(row, selected, bright: true));
        }

        return element;
    }

    /// What a release says in its row and in the copy in the air: the name, the line under it, the bar.
    private StackPanel ReleaseWords(DeckMonthRow row, bool selected, bool bright)
    {
        var words = new StackPanel();
        var name = row.Shipped ? row.Release.Name : BracketChoice.Bracketed(row.Release.Name, selected);
        var title = Widgets.Text(name, "TextBody", bright ? "Ink" : "Muted", FontWeights.Normal);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.ToolTip = row.Release.Name;
        if (row.Shipped)
        {
            // A shipped release has the sign of done, as its card rows do.
            var head = new DockPanel();
            var sign = SignMark.Create(Aiko.Core.Series.StateSign.Done, "TextBody");
            sign.Width = double.NaN;
            sign.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(sign, Dock.Left);
            head.Children.Add(sign);
            head.Children.Add(title);
            words.Children.Add(head);
        }
        else
        {
            words.Children.Add(title);
        }
        var line = row.Shipped
            ? string.Format(CultureInfo.CurrentCulture, Strings.DeckReleaseShipped, row.ShippedOn is { } day ? DashLook.LongDate(day) : "")
            : string.Format(CultureInfo.CurrentCulture, Strings.DeckReleaseLine, row.Ticked, row.Criteria, row.CardsDone, row.Cards);
        var quiet = PlanLook.Small(line, "QuietText");
        quiet.TextWrapping = TextWrapping.Wrap;
        quiet.Margin = new Thickness(0, 4, 0, 0);
        words.Children.Add(quiet);
        if (row.Bar.Count > 0)
        {
            var bar = new FlatBar { Height = row.Ticked == 0 ? FlatBar.EmptyLine : FlatBar.Thin, Margin = new Thickness(0, 8, 0, 0), Background = Brushes.Transparent };
            var colour = OfficeLook.DeckBrush(_board?.Deck.Color);
            // The veil of the row covers the bar too.
            bar.Show(FlatBar.From(row.Bar, _ => colour, null));
            words.Children.Add(bar);
        }

        return words;
    }

    /// A release was let go in a month: it takes that month, above the release it was let go before.
    /// Let go where it was, nothing changes. The owner moves it.
    private void DroppedRelease(int id, int column, int? beforeId)
    {
        var row = _shownReleases[id];
        var before = beforeId is { } at ? _shownReleases[at].Release.Number : (int?)null;
        if (DeckMonths.ColumnOf(row.Release, OfficeStore.Today) == (DeckMonth)column && before == _months[column].Next(row.Release.Number))
        {
            return;
        }

        Scene.Change(Store, office => OfficeReleases.Plan(office, row.Release.Number, OfficePlan.Months[column], OfficeStore.Today, OfficeActor.Owner, before));
        _redrawAfterDrag = true;
    }
}
