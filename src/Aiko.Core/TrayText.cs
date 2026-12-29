using Aiko.Core.Terminal;

namespace Aiko.Core;

/// The line shown when the mouse rests on the icon by the clock or in the menu bar.
///
/// It used to say "Aiko" and nothing else, which wasted the one surface that always works.
/// Windows 11 hides the icon of a new app behind the arrow, so the tooltip is the only thing some
/// people will ever read. A screen reader reads it too, and a face says nothing to one. The percent is the one
/// on the button of the environment, so it explains a tired face.
///
/// The twin of TrayText.swift, including the length: Windows keeps 128 characters with the closing
/// zero, macOS has no such limit, and one text for both is one text to read and translate.
public static class TrayText
{
    public const int Room = 127;

    /// sessions: who waits for the person is said first, so a long line is never cut there. The icon says
    /// it with a number and a colour alone. Agents that work are no news.
    public static string Tooltip(
        IReadOnlyList<CardState> cards, SessionCounts? sessions = null, string? newerVersion = null, TimeZoneInfo? zone = null)
    {
        var parts = cards
            .Select(card => card.Fullest is { } row ? $"{card.Environment} {row.Percent}%" : $"{card.Environment}: {Strings.CardNoDataYet}")
            .ToList();

        if (parts.Count == 0)
        {
            parts.Add("Aiko");
        }

        if (sessions is not null && BranchChips.Row(sessions with { Working = 0 }) is { Length: > 0 } waiting)
        {
            parts.Insert(0, waiting);
        }

        if (cards.Count > 0 && cards.All(card => card.Freshness == DataFreshness.None))
        {
            parts.Add(Strings.TrayOpenClaudeCode);
        }
        else if (cards.Any(card => card.Freshness == DataFreshness.Stale))
        {
            var newest = cards.Where(card => card.UpdatedAt is not null).Max(card => card.UpdatedAt);
            parts.Add(CardText.Format(Strings.TrayLastSeen, CardText.Clock(newest, zone)));
        }

        if (newerVersion is not null)
        {
            parts.Add(CardText.Format(Strings.TrayUpdateOut, newerVersion));
        }

        var text = string.Join(" · ", parts);
        return text.Length <= Room ? text : text[..Room];
    }
}
