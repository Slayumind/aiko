using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The panel at the right of the dashboard (D-550, D-595): it comes with a selection only, a day or a
/// month, or a deck, its list grouped by deck; a card or a release stands in the panel as itself
/// (OfficeDocumentPage, D-579). In Spend the panel has the cuts of the spend.
sealed class DashPanel(PlanLook look, IReadOnlyList<DashOffice> offices, Action<DashPick> select)
{
    /// The inside of the panel of the series, as on the mockups: 16 at the sides, 18 above and below.
    private const double Side = 16;
    private const double Top = 18;

    public FrameworkElement Show(DashBoard board, DashPick pick)
    {
        var panel = new StackPanel { Margin = new Thickness(Side, Top, Side, Top) };
        var parts = pick.Kind switch
        {
            DashPickKind.Column => Column(board, pick.Column),
            DashPickKind.Deck => Deck(board, pick.Deck!),
            _ => [],
        };
        Fill(panel, parts);
        return panel;
    }

    /// The panel of Spend (D-595): its title and the limits of the environments, the one spend Aiko
    /// knows until it keeps a journal (AIKO-602). The cuts of releases, skills and subagents come
    /// with the journal.
    public static FrameworkElement Spend(string title, IReadOnlyList<DashLimit> limits)
    {
        var panel = new StackPanel { Margin = new Thickness(Side, Top, Side, Top) };
        IEnumerable<FrameworkElement> Parts()
        {
            yield return Title(title);
            yield return PlanLook.Label(Strings.DashSpendEnvironments);
            foreach (var limit in limits)
            {
                yield return Limit(limit);
            }
        }

        Fill(panel, Parts());
        return panel;
    }

    private static void Fill(StackPanel panel, IEnumerable<FrameworkElement> parts)
    {
        foreach (var part in parts)
        {
            if (panel.Children.Count > 0 && part.Margin == default)
            {
                part.Margin = new Thickness(0, 4, 0, 0);
            }

            panel.Children.Add(part);
        }
    }

    /// «Aiko  42% · сброс через 2 ч 23 м» in ink.
    private static FrameworkElement Limit(DashLimit limit)
    {
        var pair = (Grid)PlanLook.Pair(limit.Environment, limit.Text);
        pair.Children.OfType<TextBlock>().Last().TextWrapping = TextWrapping.Wrap;
        return pair;
    }

    /// A day or a month: «вс, 6 декабря · закрыто 16» or «декабрь · 2 выпуска», and its list by
    /// deck.
    private IEnumerable<FrameworkElement> Column(DashBoard board, int index)
    {
        var column = board.Columns[index];
        var week = board.Scale == DashScale.Week;
        var title = week
            ? string.Format(CultureInfo.CurrentCulture, Strings.DashDayClosed, DashLook.Weekday(column.Day), DashLook.LongDate(column.Day), column.Count)
            : DashLook.Month(column.Day) + " · " + OfficeLook.Counted(column.Count, Strings.DashShippedOne, Strings.DashShippedFew, Strings.DashShippedMany);
        yield return PlanLook.Label(title, first: true);
        if (column.Count == 0)
        {
            yield return Note(week ? Strings.DashEmptyDay : Strings.DashEmptyMonth);
        }

        // One deck closed the whole day: the title already says its count.
        var counted = column.Groups.Count(group => group.Items.Count > 0) > 1;
        foreach (var line in ByDeck(column.Groups, board.Scale, null, counted))
        {
            yield return line;
        }
    }

    /// A deck: «Aiko за 7 дней» and what it did in the window.
    private IEnumerable<FrameworkElement> Deck(DashBoard board, string deck)
    {
        var format = board.Scale == DashScale.Week ? Strings.DashDeckWeek : Strings.DashDeckQuarter;
        yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, format, look.DeckName(deck)), first: true);
        var items = board.Items.Where(item => item.Deck == deck).OrderBy(item => item.At).ToList();
        foreach (var line in ByDeck([new DashGroup(deck, items)], board.Scale, deck, counted: true))
        {
            yield return line;
        }
    }

    /// The groups of a list: the head of each deck, a click selects the deck, then its lines.
    private IEnumerable<FrameworkElement> ByDeck(IReadOnlyList<DashGroup> groups, DashScale scale, string? picked, bool counted)
    {
        foreach (var group in groups.Where(group => group.Items.Count > 0))
        {
            yield return look.DeckHead(group.Deck, counted ? group.Items.Count : null, group.Deck == picked, () => select(DashPick.OfDeck(group.Deck)));
            foreach (var item in group.Items)
            {
                yield return Line(item, scale);
            }
        }
    }

    /// A line of a list: the title muted, ink under the mouse, and quiet when it was done: the time
    /// of a card, the day and the cards of a release. A click selects it.
    private FrameworkElement Line(DashItem item, DashScale scale)
    {
        var text = PlanLook.Small("", "Muted");
        text.TextWrapping = TextWrapping.Wrap;
        var title = new Run(scale == DashScale.Week ? item.Title : ReleaseTitle(item.Key, " "));
        text.Inlines.Add(title);
        var when = scale == DashScale.Week
            ? DashLook.Time(item.At)
            : DashLook.LongDate(DateOnly.FromDateTime(item.At.ToLocalTime().DateTime)) + " · " + OfficeLook.Cards(Cards(item.Key).Count);
        text.Inlines.Add(new Run(" " + when) { Foreground = Tokens.Brush("QuietText") });
        var holder = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 6, 0, 0), Child = text };
        var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush("Muted")).Color);
        title.Foreground = ink;
        Widgets.FadeOnHover(holder, ink, "Muted", "Ink");
        PlanLook.OnClick(holder, () => select(DashPick.OfItem(item.Key)));
        return holder;
    }

    /// The head of a selected card or release: the icon of its deck, quiet words, and when at the
    /// right.
    private FrameworkElement Group(string deck, string words, string when)
    {
        var row = new DockPanel();
        var icon = look.DeckIcon(deck);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        var right = PlanLook.Small(when, "QuietText");
        right.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        var text = PlanLook.Small(words, "Muted");
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(text);
        return row;
    }

    private static TextBlock Title(string title)
    {
        var text = PlanLook.Small(title, "Ink");
        text.TextWrapping = TextWrapping.Wrap;
        text.Margin = new Thickness(0, 6, 0, 4);
        return text;
    }

    private static TextBlock Note(string words)
    {
        var text = PlanLook.Small(words, "Muted");
        text.TextWrapping = TextWrapping.Wrap;
        return text;
    }

    /// The name of a release with its version when it has one.
    private string ReleaseTitle(PlanKey key, string between) =>
        Office(key)?.Office.FindRelease(key.Number) is { } release
            ? release.ToVersion is { Length: > 0 } version ? release.Name + between + version : release.Name
            : "";

    private IReadOnlyList<OfficeCard> Cards(PlanKey release) =>
        Office(release) is { } office ? OfficeDashboard.CardsOf(office, release.Number) : [];

    private DashOffice? Office(PlanKey key) => offices.FirstOrDefault(office => office.Environment == key.Environment);

    private static OfficeCard? FindCard(DashOffice office, int number) =>
        office.Office.FindCard(number) ?? office.Archive.Cards.FirstOrDefault(card => card.Number == number);

    private static void Brighten(UIElement over, TextBlock text)
    {
        var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush("Muted")).Color);
        text.Foreground = ink;
        Widgets.FadeOnHover(over, ink, "Muted", "Ink");
    }
}
