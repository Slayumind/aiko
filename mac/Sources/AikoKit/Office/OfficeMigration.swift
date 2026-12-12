import Foundation

/// Turns an Office file of schema 1 into schema 2 (D-588), on the JSON before it is read, so the
/// model knows only horizons. Schema 1 had a status (Backlog, Todo, Done), a focus (Today,
/// Tomorrow, Week with an order and a must mark) and a place in the status column. Nothing is
/// lost: a card in focus keeps its day and its order there; Backlog and To do without a day go to
/// Later, the cards of To do first, each kind in its old place; a done card stays done and keeps
/// its order in Today, so a card done today still stands there with its tick. The must mark is gone:
/// Today is a promise by itself. The twin of OfficeMigration.cs.
enum OfficeMigration {
    static let horizonSchema = 2

    /// The JSON of an Office or an archive in schema 2, or the same when it already is.
    static func toHorizons(_ root: JsonObject) -> JsonObject {
        let schema = root["schema"]?.int64Value ?? 1
        guard schema < horizonSchema, let cards = root["cards"]?.arrayValue else {
            return root
        }

        // A card that already has its horizon is of schema 2: a file without the schema key may be
        // either, and only what is old is turned.
        let old = cards.enumerated().compactMap { index, node in
            node.objectValue.flatMap { card in (card["when"] ?? .null) == .null ? (index: index, card: card) : nil }
        }
        let later = old
            .filter { $0.card["status"]?.stringValue != "Done" && focus($0.card) == nil }
            .stableSorted { left, right in queue(left.card) < queue(right.card) }
        var places: [Int: Int] = [:]
        for (place, each) in later.enumerated() {
            places[each.index] = place
        }

        var turned = cards
        for (index, card) in old {
            let focus = focus(card)
            let when = card["status"]?.stringValue == "Done" ? "Done" : focus?.list ?? "Later"
            let order = places[index].map(Double.init) ?? focus?.order ?? number(card, "position")
            var changed = card
            changed.remove("status")
            changed.remove("focus")
            changed.remove("position")
            changed["when"] = .string(when)
            changed["order"] = .number(OfficeNumber.text(order))
            turned[index] = .object(changed)
        }

        var result = root
        result["cards"] = .array(turned)
        result["schema"] = .number(String(horizonSchema))
        return result
    }

    /// To do before Backlog, then the place in the column, then the number.
    private static func queue(_ card: JsonObject) -> (Int, Double, Double) {
        (card["status"]?.stringValue == "Todo" ? 0 : 1, number(card, "position"), number(card, "number"))
    }

    private static func focus(_ card: JsonObject) -> (list: String, order: Double)? {
        guard let focus = card["focus"]?.objectValue, let list = focus["list"]?.stringValue,
              ["Today", "Tomorrow", "Week"].contains(list) else {
            return nil
        }
        return (list, number(focus, "order"))
    }

    private static func number(_ node: JsonObject, _ key: String) -> Double {
        node[key]?.doubleValue ?? 0
    }
}
