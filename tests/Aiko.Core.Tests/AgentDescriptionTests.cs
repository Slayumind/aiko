using System.Text.Json;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// An agent is a description, not code: the made-up agent of spec/cases/agent-description starts,
/// comes back and tells what it does with no word about it in the core.
public class AgentDescriptionTests
{
    private static readonly JsonElement Cases = SpecCases.Json("agent-description");
    private static readonly AgentDescription Other = AgentDescription.Parse(Cases.GetProperty("agent").GetRawText())!;

    [Fact]
    public void An_agent_known_only_by_its_description_starts_and_comes_back()
    {
        foreach (var row in Cases.GetProperty("starts").EnumerateArray())
        {
            string Word(string key) => row.GetProperty(key).GetString()!;
            string[] Words(string key) => row.TryGetProperty(key, out var list) ? [.. list.EnumerateArray().Select(one => one.GetString()!)] : [];

            var request = new LaunchRequest(
                Word("configDirectory"),
                Cases.GetProperty("userProfile").GetString()!,
                "Work",
                Word("sessionId"),
                row.GetProperty("started").GetBoolean(),
                Word("hooksFile"),
                ConversationId: Word("conversationId"),
                FirstPrompt: Word("firstPrompt"),
                Planning: row.GetProperty("planning").GetBoolean());

            var plan = AgentLaunchPlan.For(Other, request, Words("inherited"));

            Assert.Equal(Words("arguments"), plan.Arguments);
            Assert.Equal(row.GetProperty("config").GetString(), plan.Variables.FirstOrDefault(one => one.Name == "OTHER_HOME")?.Value);
            Assert.Equal(Words("removed"), plan.Variables.Where(one => one.Value is null).Select(one => one.Name));
        }
    }

    [Fact]
    public void The_tools_of_an_agent_are_told_by_its_description()
    {
        foreach (var row in Cases.GetProperty("tools").EnumerateArray())
        {
            var hook = JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["hook_event_name"] = "PreToolUse",
                ["tool_name"] = row.GetProperty("tool").GetString()!,
                ["tool_input"] = row.GetProperty("input"),
            });

            var found = TerminalEvent.FromHook(hook, 1, Other);

            Assert.Equal(row.GetProperty("kind").GetString(), found?.Kind.ToString(), ignoreCase: true);
            Assert.Equal(row.GetProperty("detail").GetString(), found?.Detail);
        }
    }

    [Fact]
    public void A_broken_description_reads_as_none()
    {
        foreach (var row in Cases.GetProperty("broken").EnumerateArray())
        {
            Assert.True(AgentDescription.Parse(row.GetProperty("text").GetString()) is null, row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void Claude_is_in_the_catalog_and_an_unknown_agent_is_not()
    {
        Assert.Equal(AgentCatalog.ClaudeId, AgentCatalog.Claude.Id);
        Assert.Same(AgentCatalog.Claude, AgentCatalog.Find("CLAUDE"));
        Assert.Null(AgentCatalog.Find("somebody"));
        Assert.Null(AgentCatalog.Find(null));
    }

    [Fact]
    public void A_session_of_Claude_comes_back_by_its_own_id_until_it_moves_on()
    {
        var session = new TerminalSession("s-1", "Work", "/work", "one");

        Assert.Equal("s-1", session.ResumeId);
        Assert.Equal("c-2", (session with { Conversation = "c-2" }).ResumeId);
        Assert.Equal("", Other.ConversationOf("s-1", ""));
    }

    /// SwiftPM cannot read files outside mac/, so both cores keep a copy of every description.
    [Fact]
    public void The_mac_copies_are_byte_for_byte_the_windows_ones()
    {
        static Dictionary<string, string> Files(params string[] folder) =>
            Directory.GetFiles(Path.Combine([SpecCases.Repository(), .. folder]))
                .ToDictionary(path => Path.GetFileName(path), path => Convert.ToHexString(File.ReadAllBytes(path)));

        Assert.Equal(Files("src", "Aiko.Core", "AgentDescriptions"), Files("mac", "Sources", "AikoKit", "AgentDescriptions"));
    }
}
