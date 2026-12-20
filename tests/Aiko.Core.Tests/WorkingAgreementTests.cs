using System.Text.Json;
using Aiko.Core;

namespace Aiko.Core.Tests;

/// The working agreement: a hook of the persona plugin at the start of a session, with the text
/// built into the core. The twin of WorkingAgreementTests.swift.
public class WorkingAgreementTests
{
    private const string Bridge = @"C:\Users\Саша Иванов\AppData\Local\Slayumind.Aiko\current\Aiko.Bridge.exe";

    private static string[] Args(JsonElement hook) =>
        hook.GetProperty("args").EnumerateArray().Select(a => a.GetString()!).ToArray();

    [Fact]
    public void The_rules_plugin_gives_the_agreement_at_the_start_of_a_session()
    {
        var files = RulesPlugin.Files(Bridge);
        var start = JsonDocument.Parse(files["hooks/hooks.json"]).RootElement
            .GetProperty("hooks").GetProperty("SessionStart")[0].GetProperty("hooks");
        var hook = start.EnumerateArray().Single(h => Args(h) is [WorkingAgreement.Argument]);

        Assert.Equal("command", hook.GetProperty("type").GetString());
        Assert.Equal(Bridge, hook.GetProperty("command").GetString());
        Assert.False(hook.TryGetProperty("async", out _));
        Assert.Equal(BridgeJob.WorkingAgreement, BridgeWork.JobFor(Args(hook)));
    }

    [Theory]
    [InlineData(new[] { "agreement" }, BridgeJob.WorkingAgreement)]
    [InlineData(new[] { "agreement", "ignored" }, BridgeJob.WorkingAgreement)]
    [InlineData(new[] { "agreements" }, BridgeJob.StatusLine)]
    [InlineData(new[] { "memory", "agreement" }, BridgeJob.StatusLine)]
    public void The_bridge_argument_maps_to_the_agreement_job(string[] arguments, BridgeJob job)
    {
        Assert.Equal(job, BridgeWork.JobFor(arguments));
    }

    [Fact]
    public void The_output_is_a_session_start_hook_answer_with_the_whole_text()
    {
        var output = JsonDocument.Parse(AgentPersona.HookOutput(false, Temperament.Normal)).RootElement.GetProperty("hookSpecificOutput");

        Assert.Equal("SessionStart", output.GetProperty("hookEventName").GetString());
        Assert.Equal(WorkingAgreement.Text, output.GetProperty("additionalContext").GetString());
        Assert.StartsWith("# Working agreement (Aiko)\n", WorkingAgreement.Text);
        Assert.DoesNotContain("\r", WorkingAgreement.Text);
    }

    /// Claude Code cuts a longer hook output, and the model would read only a preview.
    [Fact]
    public void The_text_fits_under_the_hook_limit()
    {
        Assert.True(WorkingAgreement.Text.Length < MemoryBridge.HookLimit, $"{WorkingAgreement.Text.Length} characters");
    }

    /// The work-cycle skill holds when each stage is done. The agreement only names the stages, so
    /// that a session without the skill still knows their order.
    [Fact]
    public void The_text_names_the_stages_and_leaves_their_conditions_to_the_skill()
    {
        string line = string.Join(' ', WorkingAgreement.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        Assert.Contains("goal, questions, mockups, development, testing, polish, release check, release.", line);
        Assert.Contains("Load the work-cycle skill before you plan or start one", line);
        Assert.DoesNotContain("| # | Stage |", line);
    }

    [Fact]
    public void The_text_is_the_file_in_the_repository()
    {
        var file = File.ReadAllText(Path.Combine(SpecCases.Repository(), "src", "Aiko.Core", "WorkingAgreement.md"));

        Assert.Equal(file.Replace("\r\n", "\n").TrimEnd('\n'), WorkingAgreement.Text);
    }

    /// SwiftPM cannot read files outside mac/, so both cores keep a copy. They must not drift.
    [Theory]
    [InlineData("WorkingAgreement.md")]
    [InlineData("Office/OfficeSkill/SKILL.md")]
    [InlineData("Office/OfficeSkill/references/frameworks.md")]
    [InlineData("Office/OfficeSkill/references/weekly-review.md")]
    public void The_mac_copy_is_byte_for_byte_the_windows_one(string path)
    {
        var root = SpecCases.Repository();

        Assert.Equal(
            File.ReadAllBytes(Path.Combine(root, "src", "Aiko.Core", path)),
            File.ReadAllBytes(Path.Combine(root, "mac", "Sources", "AikoKit", path)));
    }
}
