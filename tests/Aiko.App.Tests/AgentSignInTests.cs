using System.Diagnostics;
using System.IO;
using Aiko.Core;

namespace Aiko.App.Tests;

/// The program of an agent signs in by itself: Aiko gives it the folder and reads its exit code.
/// cmd.exe stands in for the program.
public sealed class AgentSignInTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "aiko-sign-in-" + Guid.NewGuid().ToString("N"));

    private static AgentDescription Agent(string signIn) => AgentCatalog.Find("codex")! with
    {
        Account = new AgentAccount(
            "cmd", [Environment.SystemDirectory], [], ["/c", signIn], ["/c", @"if exist %CODEX_HOME%\in (exit 0) else (exit 1)"],
            "Somebody", "https://example.com"),
    };

    [Fact]
    public async Task The_program_gets_the_folder_and_its_exit_code_is_the_answer()
    {
        var agent = Agent(@"echo x> %CODEX_HOME%\in");

        Assert.False(await AgentSignIn.IsSignedIn(agent, _folder));
        Assert.False(Directory.Exists(_folder));
        Assert.True(await AgentSignIn.SignIn(agent, _folder, CancellationToken.None));
        Assert.True(await AgentSignIn.IsSignedIn(agent, _folder));
        Assert.False(await AgentSignIn.SignIn(Agent("exit 1"), _folder, CancellationToken.None));
    }

    [Fact]
    public async Task A_cancelled_sign_in_stops_at_once()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var watch = Stopwatch.StartNew();

        // A loop that never ends.
        Assert.False(await AgentSignIn.SignIn(Agent("for /l %i in (0,0,1) do @rem"), _folder, cancel.Token));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
