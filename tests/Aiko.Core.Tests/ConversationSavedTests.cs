using System.Text.Json;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// Whether an agent saved a conversation, by the rows of spec/cases/conversation-saved.
public class ConversationSavedTests
{
    private static JsonElement Cases => SpecCases.Json("conversation-saved");

    private static FolderLook? Look(string path) =>
        Cases.GetProperty("folders").TryGetProperty(path, out var shown)
            ? shown.ValueKind == JsonValueKind.Array
                ? new FolderLook([.. shown.EnumerateArray().Select(name => name.GetString()!)])
                : FolderLook.Unreadable
            : null;

    [Fact]
    public void Every_row_finds_the_conversation_as_the_cases_say()
    {
        foreach (var row in Cases.GetProperty("rows").EnumerateArray())
        {
            var saved = ConversationSaved.OnDisk(row[0].GetString()!, row[1].GetString()!, row[2].GetString()!, Look);
            Assert.True(saved == row[3].GetBoolean(), row.GetRawText());
        }
    }
}
