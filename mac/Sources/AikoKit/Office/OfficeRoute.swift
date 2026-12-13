import Foundation

/// The decks of one environment, for the route of a tool call. The twin of OfficeRouteEnvironment.
public struct OfficeRouteEnvironment: Sendable, Equatable {
    public let name: String
    public let decks: [String]

    public init(_ name: String, _ decks: [String]) {
        self.name = name
        self.decks = decks
    }
}

/// Where a tool call of the Office works (D-563). The agent of any environment reads and changes
/// the whole Office: a deck code is one in all environments (D-529), so the deck a call names
/// leads to its environment. A release is known by its number only inside its environment, so a
/// call may name the environment in so many words. A list of decks, and a list or the day without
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
        return owners.count == 1 ? owners[0] : here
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
        case OfficeToolList.list, OfficeToolList.focus, OfficeToolList.roadmap:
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
