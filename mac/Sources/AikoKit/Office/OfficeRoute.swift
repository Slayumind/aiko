import Foundation

/// The decks of one environment, for the route of a tool call, and the numbers of its releases and
/// cards: a number is known only inside its environment. The twin of OfficeRouteEnvironment.
public struct OfficeRouteEnvironment: Sendable, Equatable {
    public let name: String
    public let decks: [String]
    public let releases: [Int]
    public let cards: [Int]

    public init(_ name: String, _ decks: [String], releases: [Int] = [], cards: [Int] = []) {
        self.name = name
        self.decks = decks
        self.releases = releases
        self.cards = cards
    }
}

/// Where a tool call of the Office works (D-563). The agent of any environment reads and changes
/// the whole Office: a deck code is one in all environments (D-529), so the deck a call names
/// leads to its environment. A release or a card is known by its number only inside its
/// environment: a call that names neither an environment nor a deck goes where the number is, and
/// a number of more than one environment asks the agent to name one. A list of decks, and a list or the day without
/// a deck, answer from every environment. The tools of the session and the plan of the day stay
/// in the environment of the session. The twin of OfficeRoute.cs.
public enum OfficeRoute {
    /// The argument that names an environment.
    public static let environmentArgument = "environment"

    /// The tools that work in the environment of the session only: the session is there, and the
    /// plan of the day reads both environments itself.
    public static let local: Set<String> = [
        OfficeToolList.sessionLink, OfficeToolList.sessionNext, OfficeToolList.sessionUnlink, OfficeToolList.planDay,
    ]

    /// The environment a call works in: the one it names, else the one of the decks it names, else
    /// the environment of the session. Decks of two environments in one call, or a name nobody
    /// knows, leave it in the environment of the session, where the call says what it did not find.
    public static func target(
        _ tool: String?, _ arguments: JsonObject?, _ environments: [OfficeRouteEnvironment], here: String
    ) -> String {
        guard let tool, !local.contains(tool) else {
            return here
        }

        if let named = McpWire.text(arguments, environmentArgument)?.trimmingCharacters(in: .whitespaces),
           let asked = environments.first(where: { $0.name.lowercased() == named.lowercased() }) {
            return asked.name
        }

        var owners: [String] = []
        for deck in decksNamed(arguments) {
            if let owner = environments.first(where: { $0.decks.contains { $0.uppercased() == deck } })?.name,
               !owners.contains(owner) {
                owners.append(owner)
            }
        }
        if owners.count == 1 {
            return owners[0]
        }
        let holding = holding(arguments, environments, here: here)
        return owners.isEmpty && holding.count == 1 ? holding[0] : here
    }

    /// The environments a call could mean, when it names a number of more than one environment and
    /// neither an environment nor a deck. Empty when the call goes to one place.
    public static func choices(
        _ tool: String?, _ arguments: JsonObject?, _ environments: [OfficeRouteEnvironment], here: String
    ) -> [String] {
        guard let tool, !local.contains(tool), (McpWire.text(arguments, environmentArgument) ?? "").isEmpty,
              decksNamed(arguments).isEmpty else {
            return []
        }
        let holding = holding(arguments, environments, here: here)
        return holding.count > 1 ? holding : []
    }

    /// The answer to a call that could mean more than one environment: the agent names one.
    public static func askWords(_ choices: [String]) -> String {
        "This number is in more than one environment: \(choices.joined(separator: ", ")). Call again with environment set to one of them."
    }

    /// An answer from another environment, a read or a change, starts with its name: a number may
    /// have led the call there.
    public static func labelled(_ text: String, _ environment: String, here: String) -> String {
        environment == here ? text : "In the environment \(environment):\n\(text)"
    }

    /// The environments that hold the number a call names: its release, else its cards without a deck.
    /// The environment of the session alone when it holds it: each environment counts from one, so
    /// the same number elsewhere is no reason to ask.
    private static func holding(_ arguments: JsonObject?, _ environments: [OfficeRouteEnvironment], here: String) -> [String] {
        let holding = holders(arguments, environments)
        return holding.contains(here) ? [here] : holding
    }

    private static func holders(_ arguments: JsonObject?, _ environments: [OfficeRouteEnvironment]) -> [String] {
        let args = OfficeArgs(arguments)
        if let release = args.number("release"), release > 0 {
            return environments.filter { $0.releases.contains(release) }.map(\.name)
        }
        let cards = (args.list("refs") + [args.text("ref") ?? ""]).compactMap(OfficeRefs.parse).filter { $0.deck == nil }.map(\.number)
        return cards.isEmpty ? [] : environments.filter { environment in cards.allSatisfy(environment.cards.contains) }.map(\.name)
    }

    /// The call answers from every environment: the list of decks, and a list, the day or the
    /// roadmap that names neither a deck nor an environment.
    public static func spans(_ tool: String?, _ arguments: JsonObject?) -> Bool {
        if let named = McpWire.text(arguments, environmentArgument), !named.isEmpty {
            return false
        }

        switch tool {
        case OfficeToolList.decks:
            return true
        // A list of one release answers from its environment: the same number is another release elsewhere.
        case OfficeToolList.list:
            return (McpWire.text(arguments, "deck") ?? "").isEmpty && OfficeArgs(arguments).number("release") == nil
        case OfficeToolList.focus, OfficeToolList.roadmap:
            return (McpWire.text(arguments, "deck") ?? "").isEmpty
        default:
            return false
        }
    }

    /// One answer from the answers of every environment, each under the name of its environment.
    /// It is an error only when every environment refused.
    public static func join(_ answers: [(environment: String, text: String, isError: Bool)]) -> (text: String, isError: Bool) {
        (answers.map { "Environment \($0.environment):\n\($0.text)" }.joined(separator: "\n\n"),
         !answers.isEmpty && answers.allSatisfy(\.isError))
    }

    /// The deck codes a call names: in "deck", and as the deck part of "ref" and "refs".
    private static func decksNamed(_ arguments: JsonObject?) -> [String] {
        let args = OfficeArgs(arguments)
        var decks: [String] = []
        if let deck = args.text("deck")?.trimmingCharacters(in: .whitespaces), deck.lowercased() != "inbox" {
            decks.append(deck.uppercased())
        }

        for reference in args.list("refs") + [args.text("ref") ?? ""] {
            if let named = OfficeRefs.parse(reference)?.deck {
                decks.append(named)
            }
        }
        return decks
    }
}
