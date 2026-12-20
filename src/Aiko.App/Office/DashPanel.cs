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

/// The panel at the right of the dashboard (D-550, D-595): it comes with a selection only, a day or a
/// month, or a deck, its list grouped by deck; a card or a release stands in the panel as itself
/// (OfficeDocumentPage, D-579). In Spend the panel has the cuts of the spend.
sealed class DashPanel(PlanLook look, IReadOnlyList<DashOffice> offices, Action<DashPick> select)
{

    public FrameworkElement Show(DashBoard board, DashPick pick)
    {
        var panel = new StackPanel { Margin = OfficeParts.PanelInset };
        var parts = pick.Kind switch
        {
            DashPickKind.Column => Column(board, pick.Column),
            DashPickKind.Deck => Deck(board, pick.Deck!),
            _ => [],
        };
        Fill(panel, parts);
        return panel;
    }

    /// The panel of Spend (D-595, mock-sp): the environments, a click picks one and turns the numbers
    /// into its shares, and under each the limits of its agents (AIKO-716); then the agents, the decks,
    /// the releases, the skills and the subagents.
    public static FrameworkElement Spend(string title, IReadOnlyList<(string Environment, IReadOnlyList<AccountView> Accounts)> environments, SpendView? view, PlanLook look, Func<SpendRow, string> release, Action<string> pickEnvironment)
    {
        var panel = new StackPanel { Margin = OfficeParts.PanelInset };
        IEnumerable<FrameworkElement> Parts()
        {
            yield return Title(title);
            yield return PlanLook.Label(Strings.DashSpendEnvironments);
            foreach (var (environment, accounts) in environments)
            {
                var weight = view?.Environments.FirstOrDefault(e => e.Name == environment)?.Weight;
                var name = BracketChoice.Bracketed(environment, view?.Environment == environment);
                var pair = (Grid)PlanLook.Pair(name, weight is { } w && view is not null ? SpendBoard.Words(w, view with { Environment = null }) : "");
                pair.Children.OfType<TextBlock>().Last().TextWrapping = TextWrapping.Wrap;
                pair.Cursor = System.Windows.Input.Cursors.Hand;
                pair.Background = Brushes.Transparent;
                pair.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    pickEnvironment(environment);
                };
                yield return pair;
                yield return Accounts(accounts);
            }

            if (view is null || view.Empty)
            {
                yield break;
            }

            var unit = " · " + (view.Environment is null ? Strings.SpendUnitTokens : Strings.SpendUnitShare);

            // One agent is the whole sum: its number would only repeat it.
            if (view.Providers.Count > 1)
            {
                yield return PlanLook.Label(Strings.SpendHeadProviders + unit);
                foreach (var agent in view.Providers)
                {
                    yield return PlanLook.Pair(AgentCatalog.Find(agent.Name)?.Name ?? agent.Name, SpendBoard.Short(agent.Weight, view), wordWidth: 200);
                }
            }

            yield return PlanLook.Label(Strings.SpendHeadDecks + unit);
            // The names are cut, not the numbers: a long deck name ends in «…».
            foreach (var deck in view.Decks)
            {
                yield return PlanLook.Pair(look.DeckName(deck.Deck ?? ""), SpendBoard.Short(deck.Weight, view), wordWidth: 200);
            }

            // The unit stands in the head of the decks; the rows carry only the number.
            foreach (var (head, rows, name) in new (string, IReadOnlyList<SpendRow>, Func<SpendRow, string>)[]
            {
                (Strings.SpendHeadReleases, view.Releases, release),
                (Strings.SpendHeadSkills, view.Skills, row => row.Name),
                (Strings.SpendHeadAgents, view.Agents, row => row.Name),
            })
            {
                if (rows.Count == 0)
                {
                    continue;
                }

                yield return PlanLook.Label(head);
                foreach (var row in rows)
                {
                    yield return PlanLook.Pair(name(row), SpendBoard.Short(row.Weight, view), wordWidth: 200);
                }
            }
        }

        Fill(panel, Parts());
        return panel;
    }

    /// The limits of the agents of one environment: «Claude  5ч  31%  2ч 10м», the week under it. The
    /// numbers stand at the right, one under another.
    private static Grid Accounts(IReadOnlyList<AccountView> accounts)
    {
        var grid = new Grid { Margin = new Thickness(0, 2, 0, 4) };
        foreach (var width in new[] { new GridLength(18), new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        void Put(FrameworkElement element, int column, int span = 1)
        {
            Grid.SetRow(element, grid.RowDefinitions.Count - 1);
            Grid.SetColumn(element, column);
            Grid.SetColumnSpan(element, span);
            grid.Children.Add(element);
        }

        void Number(string text, string tone, int column, int span = 1)
        {
            var number = PlanLook.Small(text, tone);
            number.HorizontalAlignment = HorizontalAlignment.Right;
            number.Margin = new Thickness(8, 0, 0, 0);
            Put(number, column, span);
        }

        foreach (var account in accounts)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (AgentSign.Draw(account.Agent, "Muted") is { } sign)
            {
                sign.HorizontalAlignment = HorizontalAlignment.Left;
                Put(sign, 0);
            }

            Put(PlanLook.Small(AgentCatalog.Find(account.Agent)?.Name ?? account.Agent, "Muted"), 1);
            for (var at = 0; at < account.Windows.Count; at++)
            {
                if (at > 0)
                {
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                }

                var window = account.Windows[at];
                Number(window.Name, "QuietText", 2);
                Number(window.Percent, account.Note.Length > 0 ? "QuietText" : window.Step == LimitStep.Plain ? "Muted" : LimitSteps.Token(window.Step), 3);
                Number(window.Resets, "QuietText", 4);
            }

            if (account.Note.Length > 0)
            {
                if (account.Windows.Count > 0)
                {
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                }

                Number(account.Note, "QuietText", 2, 3);
            }
        }

        return grid;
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
        if (item.Changed is { } changed)
        {
            text.Inlines.Add(new LineBreak());
            text.Inlines.Add(new Run(changed) { Foreground = Tokens.Brush("QuietText") });
        }

        var holder = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 6, 0, 0), Child = text };
        var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush("Muted")).Color);
        title.Foreground = ink;
        Widgets.FadeOnHover(holder, ink, "Muted", "Ink");
        PlanLook.OnClick(holder, () => select(DashPick.OfItem(item.Key)));
        return holder;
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
}
