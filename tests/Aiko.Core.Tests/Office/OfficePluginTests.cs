using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The aiko-office plugin: the server and the hook it brings, where it is installed, its permission
/// rule, and how the bridge finds the Office of a session.
public class OfficePluginTests
{
    private const string Bridge = @"C:\Users\Саша Иванов\AppData\Local\Slayumind.Aiko\current\Aiko.Bridge.exe";

    private const string Home = @"C:\Users\someone\.claude";

    private const string Work = @"C:\Users\someone\.claude-work";

    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1));

    private static string[] Args(JsonElement element) =>
        element.GetProperty("args").EnumerateArray().Select(a => a.GetString()!).ToArray();

    // ---- the plugin files ----

    private static readonly string[] Skill = ["skills/office/SKILL.md", "skills/office/references/frameworks.md", "skills/office/references/weekly-review.md"];

    /// The office skill comes with the tools, whole: its front matter names it, and every file it
    /// points to is in the plugin. The repository copy is the one that is built in.
    [Fact]
    public void The_plugin_brings_the_office_skill_with_its_references()
    {
        var files = OfficePlugin.Files(Bridge, Home);
        var skill = files["skills/office/SKILL.md"];

        Assert.StartsWith("---\nname: office\ndescription: ", skill);
        foreach (var reference in System.Text.RegularExpressions.Regex.Matches(skill, @"(references/[\w-]+\.md)").Select(m => m.Groups[1].Value))
        {
            Assert.Contains("skills/office/" + reference, files.Keys);
        }

        var folder = Path.Combine(SpecCases.Repository(), "src", "Aiko.Core", "Office", "OfficeSkill");
        foreach (var path in Skill)
        {
            Assert.Equal(File.ReadAllText(Path.Combine(folder, path["skills/office/".Length..])).Replace("\r\n", "\n"), files[path]);
        }
    }

    [Fact]
    public void The_plugin_brings_the_server_and_the_hook_at_session_start()
    {
        var files = OfficePlugin.Files(Bridge, Home);

        Assert.Equal([".claude-plugin/plugin.json", ".mcp.json", "hooks/hooks.json", .. Skill], files.Keys.Order(StringComparer.Ordinal));

        var server = JsonDocument.Parse(files[".mcp.json"]).RootElement.GetProperty("mcpServers").GetProperty("office");
        Assert.Equal(Bridge, server.GetProperty("command").GetString());
        Assert.Equal(OfficeBridgeMode.Serve, OfficeBridge.ModeFor(Args(server)));

        // The folder of the environment rides in the arguments: Claude Code may not pass
        // CLAUDE_CONFIG_DIR on to a server of a plugin.
        Assert.Equal(Home, OfficeBridge.ConfigDirectoryFrom(Args(server)));
        Assert.Null(OfficeBridge.ConfigDirectoryFrom([OfficeBridge.ServeArgument]));

        var hooks = JsonDocument.Parse(files["hooks/hooks.json"]).RootElement.GetProperty("hooks");
        Assert.Equal(["SessionStart", "Stop"], hooks.EnumerateObject().Select(p => p.Name));

        // The judge of done at the end of a turn (D-603): the bridge takes it as its own job.
        var judge = Assert.Single(hooks.GetProperty("Stop")[0].GetProperty("hooks").EnumerateArray());
        Assert.Equal(BridgeJob.Judge, BridgeWork.JobFor(Args(judge)));
        Assert.Equal(Home, OfficeJudge.ConfigDirectoryFrom(Args(judge)));
        var start = Assert.Single(hooks.GetProperty("SessionStart")[0].GetProperty("hooks").EnumerateArray());
        Assert.Equal(OfficeBridgeMode.SessionStart, OfficeBridge.ModeFor(Args(start)));
        Assert.Equal(Home, OfficeBridge.ConfigDirectoryFrom(Args(start)));
        Assert.False(start.TryGetProperty("async", out _));

        Assert.Equal("aiko-office", JsonDocument.Parse(files[".claude-plugin/plugin.json"]).RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public void The_plugin_folder_sits_beside_the_persona_versions_under_a_name_that_is_no_hash()
    {
        var folders = AikoFolders.Windows(@"C:\Users\someone\AppData\Roaming", @"C:\Users\someone\AppData\Local");

        var folder = OfficePlugin.VersionFolder(folders, Home, "0123456789ab");

        Assert.Equal(Path.Combine(PersonaPluginOutput.EnvironmentFolder(folders, Home), "office", "0123456789ab"), folder);
        Assert.Empty(PersonaPluginOutput.StaleFolders([("office", Now.AddDays(-9))], "ffffffffffff", Now));
    }

    [Fact]
    public void The_bridge_knows_the_plugin_request_and_the_two_office_jobs()
    {
        Assert.Equal(BridgeJob.OfficePlugin, BridgeWork.JobFor(["plugin", "aiko-office"]));
        Assert.Equal(BridgeJob.Office, BridgeWork.JobFor(["--office-serve"]));
        Assert.Equal(BridgeJob.Office, BridgeWork.JobFor(["--office-start"]));
        Assert.Equal(BridgeJob.PersonaPlugin, BridgeWork.JobFor(["plugin", "aiko-persona"]));
    }

    // ---- where it goes ----

    [Fact]
    public void An_environment_with_an_Office_wants_the_plugin_with_the_persona_off_too()
    {
        var off = new AikoEnvironment("home", [Home]) { OfficeFolder = @"C:\Users\someone\Aiko\office-home" };

        Assert.Equal(["aiko-office@aiko"], PluginPlan.Desired(off, ["copy"]));
        Assert.Contains("aiko-office@aiko", PluginPlan.Desired(off with { Persona = true }, ["copy"]));
        Assert.False(PluginPlan.IsRetired("aiko-office@aiko"));
    }

    [Fact]
    public void The_marketplace_offers_the_office_plugin_from_the_bridge()
    {
        var folders = AikoFolders.Windows(@"C:\Users\someone\AppData\Roaming", @"C:\Users\someone\AppData\Local");
        var bridge = Path.Combine(folders.InstalledAppFolder, "Aiko.Bridge.exe");

        var command = AikoMarketplace.OfficeCommand(PlatformConventions.Windows, bridge, folders);
        var plugins = JsonDocument.Parse(AikoMarketplace.Json("\"x.exe\" plugin aiko-persona", null, command)).RootElement.GetProperty("plugins");

        Assert.Equal(@"""%LOCALAPPDATA%\Slayumind.Aiko\current\Aiko.Bridge.exe"" plugin aiko-office", command);
        Assert.Equal(["aiko-persona", "aiko-office"], plugins.EnumerateArray().Select(p => p.GetProperty("name").GetString()));
        Assert.Equal(command, plugins[1].GetProperty("source").GetProperty("command").GetString());
    }

    [Fact]
    public void The_permission_rule_covers_the_office_server_and_goes_with_the_other_rules()
    {
        Assert.Equal("mcp__plugin_aiko-office_office", OfficePlugin.Permission);

        Assert.True(SettingsJsonPatch.TrySetMemoryPermission("{}", allowed: true, out var memory));
        Assert.True(SettingsJsonPatch.TrySetOfficePermission(memory, allowed: true, out var both));
        Assert.False(SettingsJsonPatch.TrySetOfficePermission(both, allowed: true, out _));
        Assert.True(SettingsJsonPatch.HasOfficePermission(both));
        Assert.True(SettingsJsonPatch.HasMemoryPermission(both));

        Assert.True(SettingsJsonPatch.TrySetMemoryPermission(both, allowed: false, out var officeOnly));
        Assert.True(SettingsJsonPatch.HasAnyAikoEntries(PlatformConventions.Windows, officeOnly));
        Assert.True(SettingsJsonPatch.TrySetOfficePermission(officeOnly, allowed: false, out var none));
        Assert.False(SettingsJsonPatch.HasAnyAikoEntries(PlatformConventions.Windows, none));
    }

    [Fact]
    public void Removing_Aiko_takes_the_office_rule_out_too()
    {
        var files = new FakeFiles();
        var editor = new ClaudeSettingsEditor(files, PlatformConventions.Windows);
        editor.SetOfficePermission(Home, allowed: true);

        editor.Remove(Home);

        Assert.False(files.Exists(ClaudeSettingsEditor.PathIn(Home)) && SettingsJsonPatch.HasOfficePermission(files.Read(ClaudeSettingsEditor.PathIn(Home))));
    }

    // ---- the environment of a session ----

    /// The window and the agent tools count "both environments" from one list (D-491): every other
    /// environment with an Office, and not one that shares the folder of this Office.
    [Fact]
    public void The_other_Offices_leave_out_this_one_and_a_shared_folder()
    {
        var home = new AikoEnvironment("home", [Home]) { OfficeFolder = @"C:\o\home" };
        var settings = new EnvironmentSettings(
        [
            home,
            new AikoEnvironment("work", [Work]) { OfficeFolder = @"C:\o\work\" },
            new AikoEnvironment("copy", [@"C:\Users\me\.claude-copy"]) { OfficeFolder = @"c:\O\Home" },
            new AikoEnvironment("bare", [@"C:\Users\me\.claude-bare"]),
        ]);

        Assert.Equal(["work"], OfficeFolders.Others(settings, home).Select(e => e.Name));
        Assert.Equal(["home", "copy"], OfficeFolders.Others(settings, settings.Environments[1]).Select(e => e.Name));
    }

    [Fact]
    public void The_bridge_finds_the_environment_by_its_folder_and_the_other_Offices()
    {
        var settings = new EnvironmentSettings(
        [
            new AikoEnvironment("home", [Home]) { OfficeFolder = @"C:\o\home" },
            new AikoEnvironment("work", [Work]) { OfficeFolder = @"C:\o\work" },
            new AikoEnvironment("side", [@"C:\Users\me\.claude-side"]) { OfficeFolder = @"C:\o\side" },
        ]);

        var found = OfficeBridge.Locate(settings, Work + @"\");

        Assert.Equal("work", found!.Here.Name);
        Assert.Equal(["home", "side"], found.Others.Select(e => e.Name));
        Assert.Null(OfficeBridge.Locate(settings, @"C:\elsewhere\.claude"));
        Assert.Null(OfficeBridge.Locate(new EnvironmentSettings([new AikoEnvironment("home", [Home])]), Home));
    }

    [Theory]
    [InlineData("3f2a-77", "3f2a-77")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("../../etc", null)]
    public void Only_a_session_id_of_Aikos_form_is_taken(string? variable, string? expected)
    {
        Assert.Equal(expected, OfficeBridge.SessionId(variable));
    }

    // ---- the start of a session ----

    [Fact]
    public void The_start_names_the_focus_of_the_deck_of_this_folder()
    {
        var office = OfficeServerTests.Sample();
        office = OfficeCards.Move(office, 2, Horizon.Today, Now).Office;
        office = OfficeCards.Move(office, 1, Horizon.Week, Now).Office;

        var text = OfficeBridge.StartText(office, new OfficeStart("home", OfficeBridge.FolderIn("""{"cwd":"C:\\Users\\someone\\projects\\aiko\\src"}""")));

        Assert.Contains("do we work from the Office or on something new?", text);
        Assert.Contains("This folder is the deck AIKO · Aiko. Its cards for today: AIKO-2 Second.", text);
        Assert.Contains("ownerAsked: true", text);
        Assert.Contains("Only the owner ships a release.", text);
    }

    [Fact]
    public void The_start_asks_what_to_take_when_the_focus_is_empty_or_the_folder_has_no_deck()
    {
        var office = OfficeServerTests.Sample();

        Assert.Contains("Nothing in it is for today", OfficeBridge.StartText(office, new OfficeStart("home", @"C:\Users\someone\projects\aiko")));
        Assert.Contains("This folder belongs to no deck.", OfficeBridge.StartText(office, new OfficeStart("home", @"C:\Temp")));
    }

    [Fact]
    public void The_start_is_a_session_start_hook_output()
    {
        var output = JsonDocument.Parse(OfficeBridge.StartOutput(OfficeData.Empty, new OfficeStart("home"))).RootElement.GetProperty("hookSpecificOutput");

        Assert.Equal("SessionStart", output.GetProperty("hookEventName").GetString());
        Assert.StartsWith("Aiko Office:", output.GetProperty("additionalContext").GetString());
    }
}
