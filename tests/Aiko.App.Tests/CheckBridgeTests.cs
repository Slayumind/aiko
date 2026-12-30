using System.Diagnostics;
using System.IO;
using Aiko.Checks;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The bridge the checks start keeps its files in the home of the check, and works nowhere else.
public sealed class CheckBridgeTests : IDisposable
{
    private const string Hook = """{ "session_id": "check-probe", "hook_event_name": "UserPromptSubmit", "prompt": "go on" }""";

    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_hook_of_a_check_writes_into_its_home()
    {
        Assert.Equal(0, Run(_home.Root).Code);
        Assert.Contains(_home.Files(), file => file.Contains("activity", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Without_a_home_it_stops_before_it_writes() => Assert.Equal(2, Run(null).Code);

    /// The hook of a message tells the agent about the dictation once: the next message was typed.
    [Fact]
    public void A_dictated_message_is_told_to_the_agent_once()
    {
        const string session = "5f0c8f5e-0000-4000-8000-000000000002";
        var hook = $"{MemoryBridge.Argument} {MemoryBridge.ArgumentFor(MemoryBridgeMode.Prompt)}";
        Assert.DoesNotContain("Aiko voice:", Run(_home.Root, hook, session).Said);

        DictatedMarks.Write(session);
        Assert.Contains("Aiko voice: this message", Run(_home.Root, hook, session).Said);
        Assert.DoesNotContain("Aiko voice:", Run(_home.Root, hook, session).Said);

        // The mark of one session is not for another.
        DictatedMarks.Write(session);
        Assert.DoesNotContain("Aiko voice:", Run(_home.Root, hook, "5f0c8f5e-0000-4000-8000-000000000003").Said);
    }

    private (int Code, string Said) Run(string? home, string arguments = "hook", string? session = null)
    {
        var start = new ProcessStartInfo(CheckBridge.Find()!, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.Environment.Remove(TerminalEvent.SessionVariable);
        if (session is not null)
        {
            start.Environment[TerminalEvent.SessionVariable] = session;
        }

        start.Environment["CLAUDE_CONFIG_DIR"] = Path.Combine(_home.Root, ".claude");
        start.Environment.Remove(CheckBridge.HomeVariable);
        if (home is not null)
        {
            start.Environment[CheckBridge.HomeVariable] = home;
        }

        using var bridge = Process.Start(start)!;
        bridge.StandardInput.Write(Hook);
        bridge.StandardInput.Close();
        var said = bridge.StandardOutput.ReadToEnd();
        Assert.True(bridge.WaitForExit(20_000));
        return (bridge.ExitCode, said);
    }
}
