using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// A decision in the panel, opened from the words of a card (D-644): the quiet line «Aiko · решение
/// D-12» with the deck of the decision, its title as a small head in its own case as a card and a
/// release have it (Cyberlution), its day and what the log says. Its words lead on as those of a card do. It is read only: the log
/// is a file of the project.
sealed class OfficeDecisionPage : OfficeDocumentPage
{
    private readonly OfficeStore _store;
    private readonly OfficeDeck? _deck;
    private readonly string _id;

    public OfficeDecisionPage(IDocumentHost host, OfficeStore store, OfficeDeck? deck, string id, Action close)
        : base(host, close)
    {
        (_store, _deck, _id) = (store, deck, id);
        Where(Place(deck?.Name, store.Environment.Name, id));
        Refresh();
    }

    public override bool Shows(OfficeStore store, int? number) => false;

    /// «Aiko · решение D-12»: the deck of the decision, or its environment without one.
    internal static string Place(string? deck, string environment, string id) =>
        (deck ?? environment) + " · " + string.Format(OfficeLook.Culture, Strings.OfficeWindowDecision, id);

    /// The title of the decision as a small head in its own case, through the one part of a card and
    /// a release. The log is read only, so the field under the head never takes the keys.
    internal static FrameworkElement Title(string title)
    {
        var field = new TextBox { Text = title, IsReadOnly = true, Focusable = false, IsHitTestVisible = false };
        return DocumentParts.Headed(field, field);
    }

    public override void Refresh()
    {
        var sources = DeckProjects.Get(_deck, Refresh);
        if (sources.Decision(_id) is not { } decision)
        {
            return;
        }

        Body.Children.Clear();
        Body.Children.Add(Title(decision.Title));
        if (decision.Date is { } date && DateOnly.TryParseExact(date, "yyyy-MM-dd", out var day))
        {
            var line = DocumentParts.Line(DateWords.DayMonth(day.ToDateTime(TimeOnly.MinValue)), "QuietText");
            line.Margin = new Thickness(0, 10, 0, 0);
            Body.Children.Add(line);
        }

        foreach (var paragraph in decision.Body.Split('\n'))
        {
            var words = DocumentParts.Linked(CardLinks.Split(paragraph, _store.Office, null, sources), "Muted", Open);
            words.Margin = new Thickness(0, 10, 0, 0);
            Body.Children.Add(words);
        }
    }

    protected override IReadOnlyList<DocumentKey> Keys() => DocumentKeys.Decision;

    protected override void Do(DocumentAction action)
    {
    }

    protected override (string Text, string Name)? StripWords() => null;

    protected override void DeleteForever()
    {
    }

    private void Open(CardLink link)
    {
        if (link.Kind != CardLinkKind.Decision || link.Target != _id)
        {
            OpenLink(_store, _deck, link);
        }
    }
}
