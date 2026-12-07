using System.Text.Json;

namespace Aiko.Core.Office;

/// The decks of one environment, for the route of a tool call.
public sealed record OfficeRouteEnvironment(string Name, IReadOnlyCollection<string> Decks);

/// Where a tool call of the Office works (D-563). The agent of any environment reads and changes
/// the whole Office: a deck code is one in all environments (D-529), so the deck a call names
/// leads to its environment. A release is known by its number only inside its environment, so a
/// call may name the environment in so many words. A list of decks, and a list or the day without
/// a deck, answer from every environment. The tools of the session and the plan of the day stay
/// in the environment of the session.
public static class OfficeRoute
{
    /// The argument that names an environment.
    public const string EnvironmentArgument = "environment";

    /// The tools that work in the environment of the session only: the session is there, and the
    /// plan of the day reads both environments itself.
    public static readonly IReadOnlySet<string> Local = new HashSet<string>
    {
        OfficeToolList.SessionLink, OfficeToolList.SessionNext, OfficeToolList.SessionUnlink, OfficeToolList.PlanDay,
    };

    /// The environment a call works in: the one it names, else the one of the decks it names, else
    /// the environment of the session. Decks of two environments in one call, or a name nobody
    /// knows, leave it in the environment of the session, where the call says what it did not find.
    public static string Target(string? tool, JsonElement arguments, IReadOnlyList<OfficeRouteEnvironment> environments, string here)
    {
        if (tool is null || Local.Contains(tool))
        {
            return here;
        }

        if (McpWire.Text(arguments, EnvironmentArgument) is { } named
            && environments.FirstOrDefault(environment => string.Equals(environment.Name, named.Trim(), StringComparison.OrdinalIgnoreCase)) is { } asked)
        {
            return asked.Name;
        }

        var owners = DecksNamed(arguments)
            .Select(deck => environments.FirstOrDefault(environment => environment.Decks.Contains(deck, StringComparer.OrdinalIgnoreCase))?.Name)
            .Where(owner => owner is not null)
            .Distinct()
            .ToList();
        return owners.Count == 1 ? owners[0]! : here;
    }

    /// The call answers from every environment: the list of decks, and a list, the day or the
    /// roadmap that names neither a deck nor an environment.
    public static bool Spans(string? tool, JsonElement arguments)
    {
        if (McpWire.Text(arguments, EnvironmentArgument) is { Length: > 0 })
        {
            return false;
        }

        return tool switch
        {
            OfficeToolList.Decks => true,
            OfficeToolList.List or OfficeToolList.Focus or OfficeToolList.Roadmap => McpWire.Text(arguments, "deck") is not { Length: > 0 },
            _ => false,
        };
    }

    /// One answer from the answers of every environment, each under the name of its environment.
    /// It is an error only when every environment refused.
    public static (string Text, bool IsError) Join(IReadOnlyList<(string Environment, string Text, bool IsError)> answers) =>
        (string.Join("\n\n", answers.Select(answer => $"Environment {answer.Environment}:\n{answer.Text}")), answers.Count > 0 && answers.All(answer => answer.IsError));

    /// The deck codes a call names: in "deck", and as the deck part of "ref" and "refs".
    private static IEnumerable<string> DecksNamed(JsonElement arguments)
    {
        var args = new OfficeArgs(arguments);
        if (args.Text("deck") is { } deck && !string.Equals(deck.Trim(), "inbox", StringComparison.OrdinalIgnoreCase))
        {
            yield return deck.Trim().ToUpperInvariant();
        }

        foreach (var reference in args.List("refs").Append(args.Text("ref") ?? ""))
        {
            if (OfficeRefs.Parse(reference)?.Deck is { } named)
            {
                yield return named;
            }
        }
    }
}
