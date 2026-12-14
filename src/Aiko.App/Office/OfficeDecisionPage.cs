using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// A decision in the panel, opened from the words of a card (D-644): «Aiko · решение D-12», its title,
/// its day and what the log says. Its words lead on as those of a card do. It is read only: the log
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
        Where(store.Environment.Name + " · " + string.Format(OfficeLook.Culture, Strings.OfficeWindowDecision, id));
        Refresh();
    }

    public override bool Shows(OfficeStore store, int? number) => false;

    public override void Refresh()
    {
        var sources = DeckProjects.Get(_deck, Refresh);
        if (sources.Decision(_id) is not { } decision)
        {
            return;
        }

        Body.Children.Clear();
        var title = DocumentParts.Line(decision.Title, "Ink", "TextTitle");
        title.FontWeight = FontWeights.Medium;
        Body.Children.Add(title);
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
