import Foundation

/// The checklist of a card is the lines "- [ ] …" and "- [x] …" of its description. The rest of the
/// description stays as the person wrote it. A table in spec/cases/office-checklist.
public enum Checklist {
    /// One line of a checklist: its place among the checklist lines, its text and its tick.
    /// ChecklistItem on Windows; the name is taken here by the checklist of the wizard.
    public struct Item: Sendable, Equatable {
        public let index: Int
        public let text: String
        public let done: Bool

        public init(_ index: Int, _ text: String, _ done: Bool) {
            self.index = index
            self.text = text
            self.done = done
        }
    }

    private static let itemLine = OfficeRegex(#"^\s*[-*]\s\[(?<tick>[ xX])\]\s?(?<text>.*)$"#, oneLine: true)

    public static func items(_ description: String) -> [Item] {
        var items: [Item] = []
        for line in lines(description) {
            if let match = itemLine.firstMatch(line) {
                let text = OfficeRegex.group(match, "text", in: line) ?? ""
                let tick = OfficeRegex.group(match, "tick", in: line) ?? " "
                items.append(Item(items.count, text.trimmedText, tick != " "))
            }
        }

        return items
    }

    public static func open(_ description: String) -> Int {
        items(description).filter { !$0.done }.count
    }

    /// Ticks or unticks the item with this index. Any other index leaves the text as it was.
    public static func set(_ description: String, _ index: Int, _ done: Bool) -> String {
        rewrite(description, index) { line, match in
            let tick = match.range(withName: "tick")
            return (line as NSString).replacingCharacters(in: tick, with: done ? "x" : " ")
        }
    }

    /// Takes the item out: an item is either ticked or removed before a card is done (D-480).
    public static func remove(_ description: String, _ index: Int) -> String {
        rewrite(description, index) { _, _ in nil }
    }

    /// Puts a new open item after the last one, or at the end of the description.
    public static func add(_ description: String, _ text: String) -> String {
        var all = lines(description)
        let item = "- [ ] " + text.trimmedText
        if let last = all.lastIndex(where: { itemLine.matches($0) }) {
            all.insert(item, at: last + 1)
        } else {
            if let end = all.last, !end.isBlankText {
                all.append("")
            }

            all.append(item)
        }

        return all.joined(separator: "\n")
    }

    private static func rewrite(
        _ description: String, _ index: Int, _ change: (String, NSTextCheckingResult) -> String?
    ) -> String {
        var result: [String] = []
        var seen = 0
        for line in lines(description) {
            if let match = itemLine.firstMatch(line) {
                defer { seen += 1 }
                if seen == index {
                    if let changed = change(line, match) {
                        result.append(changed)
                    }

                    continue
                }
            }

            result.append(line)
        }

        return result.joined(separator: "\n")
    }

    private static func lines(_ description: String) -> [String] {
        description.isEmpty
            ? []
            : description.replacingOccurrences(of: "\r\n", with: "\n")
                .split(separator: "\n", omittingEmptySubsequences: false)
                .map(String.init)
    }
}
