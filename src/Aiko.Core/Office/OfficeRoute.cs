using System.Text.Json;

namespace Aiko.Core.Office;

/// The decks of one environment, for the route of a tool call, and the numbers of its releases and
/// cards: a number is known only inside its environment.
public sealed record OfficeRouteEnvironment(string Name, IReadOnlyCollection<string> Decks)
{
    public IReadOnlyCollection<int> Releases { get; init; } = [];

    public IReadOnlyCollection<int> Cards { get; init; } = [];
}

/// Where a tool call of the Office works (D-563). The agent of any environment reads and changes
/// the whole Office: a deck code is one in all environments (D-529), so the deck a call names
/// leads to its environment. A release or a card is known by its number only inside its
/// environment: a call that names neither an environment nor a deck goes where the number is, and
/// a number of more than one environment asks the agent to name one. A list of decks, and a list or the day without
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
        if (owners.Count == 1)
        {
            return owners[0]!;
        }

        return owners.Count == 0 && Holding(arguments, environments, here) is [var only] ? only : here;
    }

    /// The environments a call could mean, when it names a number of more than one environment and
    /// neither an environment nor a deck. Empty when the call goes to one place.
    public static IReadOnlyList<string> Choices(string? tool, JsonElement arguments, IReadOnlyList<OfficeRouteEnvironment> environments, string here)
    {
        if (tool is null || Local.Contains(tool) || McpWire.Text(arguments, EnvironmentArgument) is { Length: > 0 } || DecksNamed(arguments).Any())
        {
            return [];
        }

        return Holding(arguments, environments, here) is { Count: > 1 } holding ? holding : [];
    }

    /// The answer to a call that could mean more than one environment: the agent names one.
    public static string AskWords(IReadOnlyList<string> choices) =>
        $"This number is in more than one environment: {string.Join(", ", choices)}. Call again with environment set to one of them.";

    /// An answer from another environment, a read or a change, starts with its name: a number may
    /// have led the call there.
    public static string Labelled(string text, string environment, string here) =>
        environment == here ? text : $"In the environment {environment}:\n{text}";

    /// The environments that hold the number a call names: its release, else its cards without a deck.
    /// The environment of the session alone when it holds it: each environment counts from one, so
    /// the same number elsewhere is no reason to ask.
    private static List<string> Holding(JsonElement arguments, IReadOnlyList<OfficeRouteEnvironment> environments, string here)
    {
        var holding = Holders(arguments, environments);
        return holding.Contains(here) ? [here] : holding;
    }

    private static List<string> Holders(JsonElement arguments, IReadOnlyList<OfficeRouteEnvironment> environments)
    {
        var args = new OfficeArgs(arguments);
        if (args.Number("release") is > 0 and var release)
        {
            return [.. environments.Where(environment => environment.Releases.Contains(release)).Select(environment => environment.Name)];
        }

        var cards = args.List("refs").Append(args.Text("ref") ?? "")
            .Select(OfficeRefs.Parse).OfType<CardRef>().Where(card => card.Deck is null).Select(card => card.Number).ToList();
        return cards.Count == 0 ? [] : [.. environments.Where(environment => cards.All(environment.Cards.Contains)).Select(environment => environment.Name)];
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
            // A list of one release answers from its environment: the same number is another release elsewhere.
            OfficeToolList.List => McpWire.Text(arguments, "deck") is not { Length: > 0 } && new OfficeArgs(arguments).Number("release") is null,
            OfficeToolList.Focus or OfficeToolList.Roadmap => McpWire.Text(arguments, "deck") is not { Length: > 0 },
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
