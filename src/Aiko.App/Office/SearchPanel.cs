using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The panel at the right of the search (D-555): without a selection, how many each group found;
/// with one, the selected: a card of the archive with its checklist and last comment, a card, a
/// release or a conversation. The red strip of a delete stands at the archived card, under its
/// pairs. The words are the words of the mockup.
sealed class SearchPanel(SearchLook look, IReadOnlyList<OfficeStore> stores)
{
    private const double Side = 16;
    private const double Top = 18;

    /// The column of the words of the pairs, 7.5em of the panel type as on the mockup. A language
    /// with a longer word, as "Conversations", widens it, so every value keeps its gap.
    private const double MockWordWidth = 108;

    /// The room between the longest word and its value.
    private const double WordGap = 14;

    private static double WordWidth => Math.Max(MockWordWidth, Math.Ceiling(LongestWord()) + WordGap);

    public FrameworkElement Show(SearchFound found, SearchItem? item, SearchConversation? conversation, SearchReturn? returned, HoldStrip? strip, bool both)
    {
        var panel = new StackPanel { Margin = new Thickness(Side, Top, Side, Top) };
        var parts = item?.Group switch
        {
            null when returned is not null && found.Groups.All(group => group.Items.All(i => i.Key != returned.Key)) => Returned(returned),
            null => found.Groups.Count == 0 ? [] : Summary(found, both),
            SearchGroup.Archive => Archived(item, strip),
            SearchGroup.Cards when returned?.Key == item.Key => Returned(returned),
            SearchGroup.Cards => Card(item),
            SearchGroup.Releases => Release(item),
            _ => Conversation(item, conversation),
        };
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

    /// «Найдено 4 · обе среды» and the count of each group; without a query «Недавние и архив 12».
    private static IEnumerable<FrameworkElement> Summary(SearchFound found, bool both)
    {
        var words = found.Empty
            ? Capital(string.Format(CultureInfo.CurrentCulture, Strings.SearchRecent, found.Count))
            : string.Format(CultureInfo.CurrentCulture, Strings.SearchFoundTitle, found.Count);
        yield return PlanLook.Label(both ? words + " · " + Strings.PlanBothEnvironments : words, first: true);
        foreach (var group in found.Empty ? [SearchGroup.Conversations, SearchGroup.Archive] : Enum.GetValues<SearchGroup>())
        {
            yield return Pair(SearchLook.GroupName(group), found.CountOf(group).ToString(CultureInfo.CurrentCulture));
        }
    }

    /// A card of the archive: «Garden Planner App · архив», when it was archived, its column, its
    /// comments, the red strip when asked, the checklist and the last comment.
    private IEnumerable<FrameworkElement> Archived(SearchItem item, HoldStrip? strip)
    {
        var store = Store(item.Key.Environment);
        if (store?.Archive.Cards.FirstOrDefault(card => card.Number == item.Key.Number) is not { } card)
        {
            yield break;
        }

        yield return Group(card.Deck, string.Format(CultureInfo.CurrentCulture, Strings.SearchArchivedHead, look.DeckName(card.Deck)));
        yield return Title(card.Title);
        foreach (var part in CardBody(card, card, strip))
        {
            yield return part;
        }
    }

    /// A card just returned: where it is now and the words of its return, then the same as in the
    /// archive.
    private IEnumerable<FrameworkElement> Returned(SearchReturn returned)
    {
        var store = Store(returned.Key.Environment);
        if (store?.Office.FindCard(returned.Key.Number) is not { } card)
        {
            yield break;
        }

        var column = SearchLook.ColumnName(card.Status);
        yield return Group(card.Deck, look.DeckName(card.Deck) + " · " + column);
        yield return Title(card.Title);
        var time = returned.At.ToLocalTime().ToString("t", OfficeLook.Culture);
        var words = store.Office.FindDeck(card.Deck) is { } deck
            ? string.Format(CultureInfo.CurrentCulture, Strings.SearchReturned, column, deck.Name, time)
            : string.Format(CultureInfo.CurrentCulture, Strings.SearchReturnedNoDeck, column, time);
        var said = PlanLook.Small(words, "QuietText");
        said.TextWrapping = TextWrapping.Wrap;
        said.Margin = new Thickness(0, 0, 0, 6);
        yield return said;
        foreach (var part in CardBody(card, returned.Archived, null))
        {
            yield return part;
        }
    }

    /// The pairs, the strip, the checklist and the last comment of a card of the archive.
    private static IEnumerable<FrameworkElement> CardBody(OfficeCard card, OfficeCard archived, HoldStrip? strip)
    {
        if (archived.ArchivedAt is { } at)
        {
            yield return Pair(Strings.SearchRemoved, SearchLook.Day(at));
        }

        yield return Pair(Strings.SearchColumn, SearchLook.ColumnName(card.Status));
        yield return Pair(Strings.SearchComments, card.Comments.Count.ToString(CultureInfo.CurrentCulture));
        if (strip is not null)
        {
            // The strip lives as long as the question, so a panel drawn again takes it from the old one.
            (strip.Parent as Panel)?.Children.Remove(strip);
            strip.Margin = new Thickness(0, 14, 0, 0);
            yield return strip;
        }

        foreach (var part in Checklist(card))
        {
            yield return part;
        }

        if (card.Comments.OrderBy(comment => comment.At).LastOrDefault() is { } last)
        {
            yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, Strings.SearchLastComment, SearchLook.Day(last.At)));
            yield return Prose(last.Body);
        }
    }

    /// A card: its deck and release, its title, its status and its checklist.
    private IEnumerable<FrameworkElement> Card(SearchItem item)
    {
        var office = Store(item.Key.Environment)?.Office;
        if (office?.FindCard(item.Key.Number) is not { } card)
        {
            yield break;
        }

        var release = card.Release is { } number ? office.FindRelease(number)?.Name : null;
        var deck = look.DeckName(card.Deck);
        yield return Group(card.Deck, release is null ? deck : deck + " · " + release);
        yield return Title(card.Title);
        yield return Pair(Strings.SearchStatus, SearchLook.StatusWord(card.Status));
        foreach (var part in Checklist(card))
        {
            yield return part;
        }
    }

    /// A release or a goal: «Small Projects · релиз · декабрь», its name and goal, its criteria and
    /// cards.
    private IEnumerable<FrameworkElement> Release(SearchItem item)
    {
        var office = Store(item.Key.Environment)?.Office;
        if (office?.FindRelease(item.Key.Number) is not { } release)
        {
            yield break;
        }

        var goal = office.FindDeck(release.Deck)?.Kind == DeckKind.Area;
        var head = string.Format(CultureInfo.CurrentCulture, goal ? Strings.SearchGoalHead : Strings.SearchReleaseHead, look.DeckName(release.Deck), SearchLook.MonthWord(item.Month));
        yield return Group(release.Deck, head);
        yield return Title(release.Name);
        if (release.Goal.Length > 0)
        {
            var words = Prose(release.Goal);
            words.Margin = new Thickness(0, 0, 0, 6);
            yield return words;
        }

        var (done, all) = OfficeReleases.Progress(office, release.Number);
        yield return Pair(Strings.PlanCriteria, PlanLook.CountOf(release.Criteria.Count(c => c.Done), release.Criteria.Count));
        yield return Pair(Strings.PlanCards, PlanLook.CountOf(done, all));
    }

    /// A conversation: «Work · kodiaks · разговор», its name, when it was used last, the state of
    /// its session, where it was started when not in Aiko, the place of the first message that
    /// matched, and what Enter does.
    private static IEnumerable<FrameworkElement> Conversation(SearchItem item, SearchConversation? found)
    {
        var head = PlanLook.Small(string.Format(CultureInfo.CurrentCulture, Strings.SearchConversationHead, item.Key.Environment, item.Folder), "Muted");
        head.TextWrapping = TextWrapping.Wrap;
        head.Margin = new Thickness(0, 8, 0, 0);
        yield return head;
        yield return Title(string.Concat(item.Title.Select(part => part.Text)));
        if (item.When is { } when)
        {
            yield return Pair(Strings.SearchLast, SearchLook.Day(when));
        }

        if (item.Sign is { } sign)
        {
            yield return Pair(Strings.SearchState, StateSigns.Word(sign));
        }

        if (found?.Hit.Source is { } source)
        {
            yield return Pair(Strings.SearchStarted, SourceWord(source));
        }

        if (found?.Hit.Snippet is { Count: > 0 } snippet)
        {
            yield return PlanLook.Label(Strings.SearchFirstMessage);
            var words = SearchLook.Title(snippet, "QuietText");
            words.TextTrimming = TextTrimming.None;
            words.TextWrapping = TextWrapping.Wrap;
            yield return words;
        }

        var enter = Prose(Strings.SearchContinue);
        enter.Margin = new Thickness(0, 8, 0, 0);
        yield return enter;
    }

    private static string SourceWord(ConversationSource source) => source switch
    {
        ConversationSource.Terminal => Strings.TerminalSourceTerminal,
        ConversationSource.VsCode => "VS Code",
        ConversationSource.Desktop => "Claude Desktop",
        _ => Strings.TerminalSourceOther,
    };

    /// «Чек-лист · 0 из 5» and the items; nothing for a card without a checklist.
    private static IEnumerable<FrameworkElement> Checklist(OfficeCard card)
    {
        var items = Aiko.Core.Office.Checklist.Items(card.Description);
        if (items.Count == 0)
        {
            yield break;
        }

        yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, Strings.SearchChecklist, items.Count(i => i.Done), items.Count));
        foreach (var checklistItem in items)
        {
            var line = PlanLook.Item(checklistItem.Done, checklistItem.Text);
            line.Margin = new Thickness(0, 3, 0, 0);
            yield return line;
        }
    }

    /// The head of a selected card or release: the icon of its deck and muted words.
    private FrameworkElement Group(string? deck, string words)
    {
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var icon = look.Plan.DeckIcon(deck ?? "");
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(icon.Margin.Left, 1, icon.Margin.Right, 0);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        var text = PlanLook.Small(words, "Muted");
        text.TextWrapping = TextWrapping.Wrap;
        row.Children.Add(text);
        return row;
    }

    private static TextBlock Title(string title)
    {
        var text = PlanLook.Small(title, "Ink");
        text.TextWrapping = TextWrapping.Wrap;
        text.Margin = new Thickness(0, 7, 0, 4);
        return text;
    }

    private static TextBlock Prose(string words)
    {
        var text = PlanLook.Small(words, "QuietText");
        text.TextWrapping = TextWrapping.Wrap;
        return text;
    }

    private static FrameworkElement Pair(string word, string value) => PlanLook.Pair(word, value, wordWidth: WordWidth);

    /// The widest word of the pairs of the panel in the panel type.
    private static double LongestWord()
    {
        string[] words =
        [
            .. Enum.GetValues<SearchGroup>().Select(SearchLook.GroupName),
            Strings.SearchRemoved, Strings.SearchColumn, Strings.SearchComments, Strings.PlanCriteria,
            Strings.PlanCards, Strings.SearchLast, Strings.SearchState, Strings.SearchStatus,
        ];
        var typeface = new Typeface(Tokens.Mono, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var size = Tokens.Get<double>("TextBody");
        return words.Max(word => new FormattedText(word, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, System.Windows.Media.Brushes.Black, 1.0).WidthIncludingTrailingWhitespace);
    }

    private static string Capital(string words) => words.Length == 0 ? words : char.ToUpper(words[0], OfficeLook.Culture) + words[1..];

    private OfficeStore? Store(string environment) => stores.FirstOrDefault(store => store.Environment.Name == environment);
}
