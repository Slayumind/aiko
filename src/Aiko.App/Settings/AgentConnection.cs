using System.Diagnostics;
using System.IO;
using Aiko.Core;

namespace Aiko.App;

/// Where the account of one agent beside Claude Code stands in one environment, and the sign-in that
/// runs. The page of an environment and the first run share it: each says which environment it is and
/// writes down the folder of a finished sign-in, and draws what AccountLine says of the stage.
sealed class AgentConnection : IDisposable
{
    private readonly Func<EnvironmentSettings> _settings;
    private readonly Func<AikoEnvironment?> _environment;
    private readonly Action<AikoEnvironment, string> _connected;

    /// The folder of the sign-in that runs now. The name of the environment may change meanwhile, and
    /// the folder made by the name with it.
    private string? _signing;
    private CancellationTokenSource? _waiting;
    private Waiter? _install;
    private bool _installAsked;
    private bool _left;

    /// connected: the person signed in; the page keeps the folder for this environment.
    public AgentConnection(
        AgentDescription agent, Func<EnvironmentSettings> settings, Func<AikoEnvironment?> environment, Action<AikoEnvironment, string> connected)
    {
        Agent = agent;
        _settings = settings;
        _environment = environment;
        _connected = connected;

        // What the file says, until the program itself is asked.
        Stage = SettingsScene.AgentStage ?? (Kept is null ? AccountStage.NotConnected : AccountStage.Connected);
    }

    public AgentDescription Agent { get; }

    public AccountStage Stage { get; private set; }

    /// The words and the pairs of the stage.
    public AccountLine Line => AccountLine.Of(Stage, Agent);

    /// Connected, or connected before and being asked about again.
    public bool IsConnected => Stage == AccountStage.Connected || (Stage == AccountStage.Checking && _signing is null && Kept is not null);

    /// The folder that keeps the sign-in, or would.
    public string Folder =>
        _signing ?? (_environment() is { } environment
            ? AgentAccounts.FolderFor(ThisComputer.Platform, Agent, _settings(), environment, ThisComputer.Home)
            : "");

    /// The stage changed.
    public event Action? Changed;

    private string? Kept => _environment()?.AgentFolders.GetValueOrDefault(Agent.Id);

    /// How the account stands now. A folder that was connected is asked about again: the sign-in may
    /// be gone since. A sign-in that runs is left alone.
    public async void Look()
    {
        if (SettingsScene.AgentStage is { } made)
        {
            Show(made);
            return;
        }

        if (_signing is not null || Stage == AccountStage.Checking)
        {
            return;
        }

        var kept = Kept;
        if (SettingsScene.EnvironmentsFile is not null)
        {
            Show(kept is null ? AccountStage.NotConnected : AccountStage.Connected);
        }
        else if (AgentSignIn.Find(Agent) is null)
        {
            Show(AccountStage.NotInstalled);
            WaitForProgram();
        }
        else if (kept is null)
        {
            Show(AccountStage.NotConnected);
        }
        else
        {
            Show(AccountStage.Checking);
            Show(await AgentSignIn.IsSignedIn(Agent, kept) ? AccountStage.Connected : AccountStage.SignedOut);
        }
    }

    /// The account is out of sight: nothing asks the disk for its program. Look starts it again.
    public void StopLooking()
    {
        _install?.Dispose();
        _install = null;
    }

    /// What the pair of the stage does.
    public void Act()
    {
        switch (Line.Action)
        {
            case AccountAction.Install:
                Process.Start(new ProcessStartInfo(Agent.Account!.InstallPage) { UseShellExecute = true })?.Dispose();
                _installAsked = true;
                WaitForProgram();
                break;
            case AccountAction.SignIn:
                SignIn();
                break;
            case AccountAction.Cancel:
                Cancel();
                break;
        }
    }

    public void Cancel() => _waiting?.Cancel();

    /// The page is left: a sign-in that is not finished stops with it.
    public void Dispose()
    {
        _left = true;
        StopLooking();
        Cancel();
    }

    private void WaitForProgram()
    {
        if (_installAsked && !_left)
        {
            _install ??= Waiter.ForAgent(Agent, Look);
        }
    }

    /// A folder that is signed in already is connected at once, with no page in the browser.
    private async void SignIn()
    {
        if (SettingsScene.EnvironmentsFile is not null || SettingsScene.AgentStage is not null || _environment() is null)
        {
            return;
        }

        var folder = _signing = Folder;
        Show(AccountStage.Checking);
        var signedIn = await AgentSignIn.IsSignedIn(Agent, folder);
        if (!signedIn && !_left)
        {
            signedIn = await WaitForBrowser(folder);
        }

        // Asked for again: the environment may have a new name since.
        if (signedIn && !_left && _environment() is { } now)
        {
            _connected(now, folder);
        }

        _signing = null;
        Show(signedIn ? AccountStage.Connected : AccountStage.NotFinished);
    }

    private async Task<bool> WaitForBrowser(string folder)
    {
        using var waiting = _waiting = new CancellationTokenSource();
        Show(AccountStage.Waiting);
        try
        {
            return await AgentSignIn.SignIn(Agent, folder, waiting.Token);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write($"sign-in: no folder for {Agent.Id} ({e.GetType().Name})");
            return false;
        }
        finally
        {
            _waiting = null;
        }
    }

    private void Show(AccountStage stage)
    {
        if (_left)
        {
            return;
        }

        Stage = stage;
        Changed?.Invoke();
    }
}
