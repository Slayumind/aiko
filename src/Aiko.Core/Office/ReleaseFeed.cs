using System.Text;

namespace Aiko.Core.Office;

/// A line of the feed of a release: the day a card was done, its title and what it changed for the
/// person, when the one who closed it said so.
public sealed record FeedLine(int Card, DateOnly Day, string Title, string? Changed);

/// The feed of a release (D-553, AIKO-626): what each done card gave, in the order they were done,
/// and the draft of the notes of the release made from it. Cases: spec/cases/release-feed.
public static class ReleaseFeed
{
    /// The done cards of the release, the first done first. A day is the day on the clock of the
    /// offset given.
    public static IReadOnlyList<FeedLine> Lines(OfficeData office, int number, TimeSpan offset) =>
        [.. office.Cards
            .Where(card => card.Release == number && card.Done && card.DoneAt is not null)
            .OrderBy(card => card.DoneAt)
            .ThenBy(card => card.Number)
            .Select(card => new FeedLine(
                card.Number,
                DateOnly.FromDateTime(card.DoneAt!.Value.ToOffset(offset).DateTime),
                card.Title,
                card.Changed))];

    /// The draft of the notes: the name of the release as a heading, then a point per card, its line
    /// of what changed or, without one, its title. Empty when nothing is done.
    public static string Draft(string name, IReadOnlyList<FeedLine> lines)
    {
        if (lines.Count == 0)
        {
            return "";
        }

        var text = new StringBuilder("## ").Append(name).Append('\n').Append('\n');
        foreach (var line in lines)
        {
            text.Append("- ").Append(line.Changed ?? line.Title).Append('\n');
        }

        return text.ToString();
    }
}
