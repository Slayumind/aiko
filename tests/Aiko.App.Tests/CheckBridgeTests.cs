using System.Diagnostics;
using System.IO;
using Aiko.Checks;

namespace Aiko.App.Tests;

/// The bridge the checks start keeps its files in the home of the check, and works nowhere else.
public sealed class CheckBridgeTests : IDisposable
{
    private const string Hook = """{ "session_id": "check-probe", "hook_event_name": "UserPromptSubmit" }""";

    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_hook_of_a_check_writes_into_its_home()
    {
        Assert.Equal(0, Run(_home.Root));
        Assert.Contains(_home.Files(), file => file.Contains("activity", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Without_a_home_it_stops_before_it_writes() => Assert.Equal(2, Run(null));

    private int Run(string? home)
    {
        var start = new ProcessStartInfo(CheckBridge.Find()!, "hook")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardError = true,
        };
        start.Environment["CLAUDE_CONFIG_DIR"] = Path.Combine(_home.Root, ".claude");
        start.Environment.Remove(CheckBridge.HomeVariable);
        if (home is not null)
        {
            start.Environment[CheckBridge.HomeVariable] = home;
        }

        using var bridge = Process.Start(start)!;
        bridge.StandardInput.Write(Hook);
        bridge.StandardInput.Close();
        Assert.True(bridge.WaitForExit(20_000));
        return bridge.ExitCode;
    }
}
