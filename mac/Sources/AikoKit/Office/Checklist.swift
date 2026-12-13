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

    /// Every item open again, for the next time of a repeating card (D-518). The rest of the text
    /// stays as it was.
    public static func reset(_ description: String) -> String {
        items(description).filter(\.done).reduce(description) { text, item in set(text, item.index, false) }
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

    /// The description without its checklist lines: the text a card window gives to edit, while the
    /// checklist is drawn on its own.
    public static func prose(_ description: String) -> String {
        lines(description).filter { !itemLine.matches($0) }.joined(separator: "\n").trimmedText
    }

    /// The description with new prose in place of the old one. The checklist lines are kept, each
    /// where it was among the prose lines: before the prose, after it, or after the prose line it
    /// followed while that line is still there or only reworded. Lines are matched as a diff does.
    public static func withProse(_ description: String, _ prose: String) -> String {
        let all = lines(description)
        let items = all.filter { itemLine.matches($0) }
        let text = prose.trimmedText
        let fresh = text.isEmpty
            ? [] : text.replacingOccurrences(of: "\r\n", with: "\n").split(separator: "\n", omittingEmptySubsequences: false).map(String.init)
        if items.isEmpty || fresh.isEmpty {
            return items.isEmpty ? text : items.joined(separator: "\n")
        }

        // The prose lines the window showed: from the first line with text to the last one.
        var shown = all.indices.filter { !itemLine.matches(all[$0]) }
        guard let first = shown.firstIndex(where: { !all[$0].isBlankText }) else {
            return (fresh + [""] + items).joined(separator: "\n")
        }

        let last = shown.lastIndex { !all[$0].isBlankText }!
        shown = Array(shown[first...last])
        let map = align(shown.map { all[$0] }, fresh)

        // Each item between the shown lines goes after the new line of the line it followed; when
        // that line is gone, after the nearest line above that is still there.
        var after = [[String]](repeating: [], count: fresh.count + 1)
        var anchor = -1
        for index in shown[0]...shown[shown.count - 1] {
            if !itemLine.matches(all[index]) {
                anchor += 1
                continue
            }

            let target = (0...anchor).reversed().lazy.compactMap { map[$0] }.first
            after[target.map { $0 + 1 } ?? 0].append(all[index])
        }

        var result = Array(all[..<shown[0]])
        for j in 0...fresh.count {
            result += after[j]
            if j < fresh.count {
                result.append(fresh[j])
            }
        }

        result += all[(shown[shown.count - 1] + 1)...]
        return result.joined(separator: "\n")
    }

    /// Where each old line went in the new text, or nil when it was removed: the lines both texts
    /// share (the longest common run), and between two of them the reworded lines one to one.
    private static func align(_ old: [String], _ fresh: [String]) -> [Int?] {
        var common = [[Int]](repeating: [Int](repeating: 0, count: fresh.count + 1), count: old.count + 1)
        for i in stride(from: old.count - 1, through: 0, by: -1) {
            for j in stride(from: fresh.count - 1, through: 0, by: -1) {
                common[i][j] = old[i] == fresh[j] ? common[i + 1][j + 1] + 1 : max(common[i + 1][j], common[i][j + 1])
            }
        }

        var map = [Int?](repeating: nil, count: old.count)
        var (a, b, gapOld, gapNew) = (0, 0, 0, 0)
        while a < old.count && b < fresh.count {
            if old[a] == fresh[b] {
                pair(&map, gapOld, a, gapNew, b)
                map[a] = b
                (a, b) = (a + 1, b + 1)
                (gapOld, gapNew) = (a, b)
            } else if common[a + 1][b] >= common[a][b + 1] {
                a += 1
            } else {
                b += 1
            }
        }

        pair(&map, gapOld, old.count, gapNew, fresh.count)
        return map
    }

    /// The lines between two shared ones were reworded: the first old one became the first new one.
    private static func pair(_ map: inout [Int?], _ oldFrom: Int, _ oldTo: Int, _ newFrom: Int, _ newTo: Int) {
        for k in 0..<max(0, min(oldTo - oldFrom, newTo - newFrom)) {
            map[oldFrom + k] = newFrom + k
        }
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
