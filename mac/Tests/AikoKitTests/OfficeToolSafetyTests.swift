import Foundation
import Testing

/// One call of an Office tool must never stop the whole server of the bridge. Swift cannot catch a
/// force unwrap, as C# catches a null reference, so the tools take a value they expect through
/// sure(), which throws, and the call answers with words.
struct OfficeToolSafetyTests {
    @Test
    func theOfficeToolsUnwrapNothingByForce() throws {
        var folder = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
        while !FileManager.default.fileExists(atPath: folder.appendingPathComponent("Aiko.slnx").path) {
            folder.deleteLastPathComponent()
        }
        let file = folder.appendingPathComponent("mac/Sources/AikoKit/Office/OfficeTools.swift")
        let text = try String(contentsOf: file, encoding: .utf8)

        let code = text.split(separator: "\n", omittingEmptySubsequences: false)
            .map { line in line.range(of: "//").map { String(line[..<$0.lowerBound]) } ?? String(line) }
            .map { line in line.replacingOccurrences(of: #""(?:[^"\\]|\\.)*""#, with: "\"\"", options: .regularExpression) }
        let forced = code.enumerated().filter { _, line in
            line.range(of: #"[\w)\]]!(?!=)"#, options: .regularExpression) != nil || line.contains("try!")
        }

        #expect(forced.isEmpty, "\(forced.map { "\($0.offset + 1): \($0.element)" })")
    }
}
