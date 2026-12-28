using System.IO;
using System.Windows.Threading;
using Aiko.Core;

namespace Aiko.App.Tests;

/// The account of an agent while its page is open: the stages it goes through and the folder it keeps.
/// cmd.exe stands in for the program of the agent, as in AgentSignInTests.
public sealed class AgentConnectionTests : IDisposable
{
    private readonly TestHome _home = new();
    private readonly List<AccountStage> _stages = [];
    private readonly List<string> _kept = [];
    private EnvironmentSettings _settings;

    public AgentConnectionTests() =>
        _settings = new EnvironmentSettings([new AikoEnvironment("Studio", [Path.Combine(_home.Root, ClaudeConfigFolder.DefaultFolderName)])]);

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_sign_in_goes_through_the_browser_and_keeps_the_folder() => Window.Run(() =>
    {
        using var account = Of(@"echo x> %CODEX_HOME%\in");
        account.Look();
        Assert.Equal(AccountStage.NotConnected, account.Stage);

        account.Act();
        Until(() => account.Stage == AccountStage.Connected);

        Assert.Equal([AccountStage.NotConnected, AccountStage.Checking, AccountStage.Waiting, AccountStage.Connected], _stages);
        Assert.Equal([Path.Combine(_home.Root, ".codex-studio")], _kept);

        // Asked for again, a folder that is signed in needs no browser.
        _stages.Clear();
        using var again = Of("exit 1");
        again.Act();
        Until(() => again.Stage == AccountStage.Connected);
        Assert.DoesNotContain(AccountStage.Waiting, _stages);
    });

    /// The person may go on, rename the environment and come back while the browser is open.
    [Fact]
    public void A_sign_in_that_runs_is_left_alone_and_keeps_its_own_folder() => Window.Run(() =>
    {
        using var account = Of("for /l %i in (0,0,1) do @rem");
        account.Act();
        Until(() => account.Stage == AccountStage.Waiting);

        _settings = new EnvironmentSettings([_settings.Environments[0] with { Name = "Garden" }]);
        account.StopLooking();
        account.Look();
        Assert.Equal(AccountStage.Waiting, account.Stage);
        Assert.EndsWith(".codex-studio", account.Folder);

        account.Act();
        Until(() => account.Stage == AccountStage.NotFinished);
        Assert.Empty(_kept);
        Assert.EndsWith(".codex-garden", account.Folder);
    });

    [Fact]
    public void A_connected_folder_is_asked_about_again() => Window.Run(() =>
    {
        _settings = EnvironmentEdits.Connect(_settings, "Studio", "codex", Directory.CreateDirectory(Path.Combine(_home.Root, ".codex-studio")).FullName);
        using var account = Of("exit 0");

        // What the file says stands until the program has answered.
        Assert.Equal(AccountStage.Connected, account.Stage);
        account.Look();
        Assert.True(account.IsConnected);
        Until(() => account.Stage == AccountStage.SignedOut);
        Assert.False(account.IsConnected);
    });

    private AgentConnection Of(string signIn)
    {
        var agent = AgentCatalog.Find("codex")! with
        {
            Account = new AgentAccount(
                "cmd", [Environment.SystemDirectory], [], ["/c", signIn], ["/c", @"if exist %CODEX_HOME%\in (exit 0) else (exit 1)"],
                "Somebody", "https://example.com"),
        };
        var account = new AgentConnection(agent, () => _settings, () => _settings.Environments[0], (_, folder) => _kept.Add(folder));
        account.Changed += () => _stages.Add(account.Stage);
        return account;
    }

    private static void Until(Func<bool> done)
    {
        var frame = new DispatcherFrame();
        var end = DateTime.UtcNow.AddSeconds(15);
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Background, (_, _) => frame.Continue = !done() && DateTime.UtcNow < end, Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        timer.Stop();
        Assert.True(done());
    }
}
