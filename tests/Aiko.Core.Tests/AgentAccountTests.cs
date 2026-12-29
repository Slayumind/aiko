using System.Text.Json;
using Aiko.Core.Series;

namespace Aiko.Core.Tests;

/// The account of Codex in an environment: where the program is, which folder keeps the sign-in and
/// what the settings say, by the rows of spec/cases/agent-account.
[Collection(StringsCollection.Name)]
public class AgentAccountTests
{
    private const string WindowsHome = @"C:\Users\me";
    private static readonly JsonElement Cases = SpecCases.Json("agent-account");
    private static readonly AgentDescription Codex = AgentCatalog.Find("codex")!;

    private static string[] Words(JsonElement list) => [.. list.EnumerateArray().Select(one => one.GetString()!)];

    [Fact]
    public void The_program_is_found_on_PATH_and_in_its_usual_places()
    {
        foreach (var row in Cases.GetProperty("programs").EnumerateArray())
        {
            var windows = row.GetProperty("platform").GetString() == "windows";
            var files = Words(row.GetProperty("files"));

            var found = AgentAccounts.FindProgram(
                windows ? PlatformConventions.Windows : PlatformConventions.MacOS,
                Codex.Account!,
                row.GetProperty("path").GetString()!,
                windows ? WindowsHome : "/Users/me",
                WindowsHome + @"\AppData\Local",
                files.Contains,
                place => place == WindowsHome + @"\AppData\Local\OpenAI\Codex\bin" ? Words(row.GetProperty("versions")) : []);

            Assert.Equal(row.GetProperty("found").GetString(), found);
        }
    }

    [Fact]
    public void Every_environment_has_a_folder_of_its_own()
    {
        foreach (var row in Cases.GetProperty("folders").EnumerateArray())
        {
            static string At(string name) => WindowsHome + @"\" + name;
            var settings = new EnvironmentSettings([.. row.GetProperty("environments").EnumerateArray().Select(one =>
                new AikoEnvironment(one.GetProperty("name").GetString()!, [At(one.GetProperty("folder").GetString()!)])
                {
                    AgentFolders = one.TryGetProperty("kept", out var kept)
                        ? new Dictionary<string, string> { [Codex.Id] = At(kept.GetString()!) }
                        : AikoEnvironment.NoFolders,
                })]);
            var environment = settings.Environments.Single(one => one.Name == row.GetProperty("of").GetString());

            Assert.Equal(
                At(row.GetProperty("gets").GetString()!),
                AgentAccounts.FolderFor(PlatformConventions.Windows, Codex, settings, environment, WindowsHome));
        }
    }

    [Fact]
    public void Every_stage_has_its_words_and_its_pair()
    {
        var rows = Cases.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(Enum.GetValues<AccountStage>().Length, rows.Count);
        using var _ = TestLanguage.Speak(StringLanguage.English);
        foreach (var row in rows)
        {
            var line = AccountLine.Of(Enum.Parse<AccountStage>(row.GetProperty("stage").GetString()!, ignoreCase: true), Codex);

            Assert.Equal(row.GetProperty("state").GetString(), line.State);
            Assert.Equal(row.GetProperty("hint").GetString(), line.Hint);
            Assert.Equal(row.GetProperty("action").GetString(), line.Action.ToString(), ignoreCase: true);
            Assert.Equal(row.GetProperty("key").GetString(), line.Pair?.Key);
            Assert.Equal(row.GetProperty("key").GetString(), line.Named?.Key);
            Assert.Equal(row.GetProperty("named").GetString(), line.Named?.Verb);
        }
    }

    [Fact]
    public void Connecting_keeps_the_folder_through_the_file_and_changes_nothing_else()
    {
        var before = new EnvironmentSettings([new AikoEnvironment("Home", [@"C:\h\.claude"]), new AikoEnvironment("Work", [@"C:\h\.claude-work"])]);

        var after = EnvironmentEdits.Connect(before, "Work", Codex.Id, @"C:\h\.codex-work");
        var read = EnvironmentSettings.FromJson(after.ToJson());

        Assert.DoesNotContain("agents", before.ToJson());
        Assert.Equal(["claude"], read.Environments[0].Agents);
        Assert.Equal(["claude", "codex"], read.Environments[1].Agents);
        Assert.Equal(@"C:\h\.codex-work", read.Environments[1].AgentFolders["codex"]);
        Assert.Same(before, EnvironmentEdits.Connect(before, "Nobody", Codex.Id, @"C:\x"));
    }

    [Fact]
    public void New_conversations_start_with_the_chosen_agent_while_its_account_is_there()
    {
        var two = new EnvironmentSettings([new AikoEnvironment("Work", [@"C:\h\.claude-work"])]);
        var chosen = EnvironmentEdits.SetDefaultAgent(EnvironmentEdits.Connect(two, "Work", Codex.Id, @"C:\h\.codex-work"), "Work", Codex.Id);

        Assert.Equal("claude", two.Environments[0].DefaultAgent);
        Assert.Equal("codex", EnvironmentSettings.FromJson(chosen.ToJson()).Environments[0].DefaultAgent);
        Assert.Equal("claude", EnvironmentEdits.SetDefaultAgent(two, "Work", Codex.Id).Environments[0].DefaultAgent);
        Assert.DoesNotContain("defaultAgent", EnvironmentEdits.SetDefaultAgent(chosen, "Work", "claude").ToJson());
    }

    /// The setup once made an environment anew field by field, and a field it did not name was lost.
    [Fact]
    public void Going_through_the_setup_again_keeps_the_accounts_and_the_Office()
    {
        var before = new AikoEnvironment("Work", [@"C:\h\.claude-work"])
        {
            AgentFolders = new Dictionary<string, string> { [Codex.Id] = @"C:\h\.codex-work" },
            ChosenAgent = Codex.Id,
            OfficeFolder = @"C:\h\office",
            DirectMode = true,
            Persona = true,
        };

        var after = EnvironmentEdits.FromSetup(before, "Job", @"C:\h\.claude-work", "job", [@"C:\p"], meetsAiko: false);

        Assert.Equal(("Job", "job", "codex", @"C:\h\office"), (after.Name, after.Command, after.DefaultAgent, after.OfficeFolder));
        Assert.True(after.DirectMode && after.Persona);
        Assert.Equal([@"C:\p"], after.ProjectFolders);
        Assert.True(EnvironmentEdits.FromSetup(null, "New", @"C:\n", null, [], meetsAiko: true).Persona);
    }

    /// The first run writes nothing before its last page, so an account connected there comes with the
    /// other answers.
    [Fact]
    public void An_account_connected_in_the_setup_is_kept_beside_the_ones_that_were_there()
    {
        var before = new AikoEnvironment("Work", [@"C:\h\.claude"]) { AgentFolders = new Dictionary<string, string> { ["somebody"] = @"C:\s" } };
        var connected = new Dictionary<string, string> { [Codex.Id] = @"C:\h\.codex-work" };

        var after = EnvironmentEdits.FromSetup(before, "Work", @"C:\h\.claude", null, [], meetsAiko: false, connected);
        var fresh = EnvironmentEdits.FromSetup(null, "Work", @"C:\h\.claude", null, [], meetsAiko: false, connected);

        Assert.Equal((@"C:\s", @"C:\h\.codex-work"), (after.AgentFolders["somebody"], after.AgentFolders[Codex.Id]));
        Assert.Equal(["claude", "codex"], fresh.Agents);
    }

    [Fact]
    public void Esc_of_the_keys_line_cancels_while_there_is_something_to_cancel()
    {
        Assert.Equal(KeyPairs.Cancel, Assert.Single(SettingsKeys.Line(null, canCancel: true)));
        Assert.Equal(2, SettingsKeys.Line("x", canCancel: true).Count);
    }

    /// A folder of an agent a later Aiko knows is kept, not dropped, when this one writes the file.
    [Fact]
    public void An_agent_this_version_does_not_know_stays_in_the_file_and_is_not_offered()
    {
        var read = EnvironmentSettings.FromJson("""{ "environments": [ { "name": "Work", "configDirectories": ["C:\\c"], "agents": { "somebody": "C:\\s" } } ] }""");

        Assert.Equal(["claude"], read.Environments[0].Agents);
        Assert.Contains("somebody", read.ToJson());
    }
}
