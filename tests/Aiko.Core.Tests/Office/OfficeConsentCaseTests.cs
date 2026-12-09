using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The yes to the Office by the rows of spec/cases/office-consent (D-601).
public class OfficeConsentCaseTests
{
    private const string Home = @"C:\Users\me";

    private static JsonElement Cases => SpecCases.Json("office-consent");

    [Fact]
    public void Every_row_gives_its_Offices_and_answer()
    {
        foreach (var row in Cases.GetProperty("rows").EnumerateArray())
        {
            var name = row.GetProperty("name").GetString()!;
            var before = Settings(row.GetProperty("before"));
            var after = row.GetProperty("do").GetString() switch
            {
                "ensure" => OfficeFolders.Ensure(before, PlatformConventions.Windows, Home).Settings,
                "answer" => OfficeConsent.Answer(before, row.GetProperty("yes").GetBoolean(), PlatformConventions.Windows, Home),
                "turn" => OfficeConsent.Turn(before, row.GetProperty("environment").GetString()!, row.GetProperty("on").GetBoolean(), PlatformConventions.Windows, Home),
                "migrate" => OfficeConsent.Migrate(before, folder => row.GetProperty("holdsWork").EnumerateArray().Any(f => f.GetString() == folder)).Settings,
                var other => throw new InvalidOperationException(other),
            };

            var want = row.GetProperty("after");
            Assert.True(Wanted(want) == after.OfficeWanted, name);
            var environments = want.GetProperty("environments").EnumerateArray().ToList();
            Assert.True(environments.Count == after.Environments.Count, name);
            for (var at = 0; at < environments.Count; at++)
            {
                var e = after.Environments[at];
                Assert.True(Text(environments[at], "folder") == e.OfficeFolder, $"{name}: folder {e.OfficeFolder}");
                Assert.True(Text(environments[at], "parked") == e.OfficeParked, $"{name}: parked {e.OfficeParked}");
                Assert.True(Folders(environments[at]).SequenceEqual(e.ProjectFolders), $"{name}: projects {string.Join(", ", e.ProjectFolders)}");
            }

            Assert.True(row.GetProperty("opens").GetBoolean() == OfficeConsent.OpensOnStart(after), name);

            // What is written reads back the same.
            var read = EnvironmentSettings.FromJson(after.ToJson());
            Assert.True(read.OfficeWanted == after.OfficeWanted, name);
            Assert.True(read.Environments.Select(e => e.OfficeParked).SequenceEqual(after.Environments.Select(e => e.OfficeParked)), name);
        }
    }

    private static EnvironmentSettings Settings(JsonElement before) =>
        new([.. before.GetProperty("environments").EnumerateArray().Select(e => new AikoEnvironment(e.GetProperty("name").GetString()!, [e.GetProperty("config").GetString()!])
        {
            CustomCommand = e.TryGetProperty("command", out var command) ? command.GetString() : null,
            OfficeFolder = Text(e, "folder"),
            OfficeParked = Text(e, "parked"),
            ProjectFolders = Folders(e),
        })])
        { OfficeWanted = Wanted(before) };

    private static bool? Wanted(JsonElement element) =>
        element.GetProperty("wanted").ValueKind == JsonValueKind.Null ? null : element.GetProperty("wanted").GetBoolean();

    private static string? Text(JsonElement element, string name) =>
        element.GetProperty(name).ValueKind == JsonValueKind.Null ? null : element.GetProperty(name).GetString();

    private static List<string> Folders(JsonElement element) =>
        [.. element.GetProperty("projects").EnumerateArray().Select(f => f.GetString()!)];
}
