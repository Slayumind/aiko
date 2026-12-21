import Foundation
import Testing

@testable import AikoKit

/// Whether an agent saved a conversation, by the rows of spec/cases/conversation-saved. The twin of
/// ConversationSavedTests.cs.
struct ConversationSavedTests {
    private static var cases: JsonObject { SpecCases.json("conversation-saved") }

    private static func look(_ path: String) -> FolderLook? {
        guard let shown = cases["folders"]?.objectValue?[path] else { return nil }
        if let names = shown.arrayValue {
            return FolderLook(names.compactMap(\.stringValue))
        }
        return .unreadable
    }

    @Test
    func everyRowFindsTheConversationAsTheCasesSay() {
        let rows = Self.cases["rows"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let parts = row.arrayValue ?? []
            let saved = ConversationSaved.onDisk(
                parts[0].stringValue ?? "", parts[1].stringValue ?? "", parts[2].stringValue ?? "", look: Self.look)
            #expect(saved == parts[3].boolValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }
}
