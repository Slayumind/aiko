using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;

namespace Aiko.App;

/// The account of one agent beside Claude Code on the page of an environment: its state, the folder of
/// its sign-in, the pair that connects it and a quiet line: what to do at this stage, or where the
/// sign-in stays. What it says at each stage is in AccountLine.
sealed class AgentAccountBlock : ContentControl
{
    private readonly AgentDescription _agent;
    private readonly PageKeys _keys;
    private readonly EnvironmentsEditor _editor;
    private readonly Func<AikoEnvironment?> _environment;

    private readonly AccountFrame _frame = new();
    private readonly TextBlock _folder;

    private CancellationTokenSource? _waiting;
    private Waiter? _install;
    private bool _left;

    public AgentAccountBlock(AgentDescription agent, PageKeys keys, EnvironmentsEditor editor, Func<AikoEnvironment?> environment)
    {
        _agent = agent;
        _keys = keys;
        _editor = editor;
        _environment = environment;
        Focusable = false;
        Margin = new Thickness(0, Tokens.Get<double>("Space20"), 0, 0);
        _frame.Caption = string.Format(Strings.SectionAccountOf, agent.Name);
        _frame.StateRow(Strings.AccountStateLabel);
        _folder = _frame.Row(Strings.AccountFolderLabel);
        Content = _frame;

        Look();
    }

    /// The page is left: a sign-in that is not finished stops with it.
    public void Leave()
    {
        _left = true;
        _install?.Dispose();
        _waiting?.Cancel();
    }

    /// How the account stands now. A folder that was connected is asked about again: the sign-in may
    /// be gone since.
    private async void Look()
    {
        if (SettingsScene.AgentStage is { } made)
        {
            Show(made);
            return;
        }

        var kept = _environment()?.AgentFolders.GetValueOrDefault(_agent.Id);
        if (SettingsScene.EnvironmentsFile is not null)
        {
            Show(kept is null ? AccountStage.NotConnected : AccountStage.Connected);
        }
        else if (AgentSignIn.Find(_agent) is null)
        {
            Show(AccountStage.NotInstalled);
        }
        else if (kept is null)
        {
            Show(AccountStage.NotConnected);
        }
        else
        {
            Show(AccountStage.Checking);
            Show(await AgentSignIn.IsSignedIn(_agent, kept) ? AccountStage.Connected : AccountStage.SignedOut);
        }
    }

    private void Show(AccountStage stage)
    {
        if (_left)
        {
            return;
        }

        var line = AccountLine.Of(stage, _agent);
        var folder = _environment() is { } environment ? FolderOf(environment) : "";
        _folder.Text = PageLines.ShortPath(folder);
        _frame.ShowState(stage == AccountStage.Connected, line.State);
        _frame.Say(line.Hint.Length > 0 ? line.Hint : string.Format(Strings.AccountKept, PageLines.PathInText(folder)));
        _frame.Offer = line.Pair is { } pair ? _keys.Pair(pair, () => Act(line.Action)) : null;
        _keys.Stop = line.Action == AccountAction.Cancel ? Cancel : null;
    }

    private void Act(AccountAction action)
    {
        switch (action)
        {
            case AccountAction.Install:
                Process.Start(new ProcessStartInfo(_agent.Account!.InstallPage) { UseShellExecute = true })?.Dispose();
                _install ??= Waiter.ForAgent(_agent, Look);
                break;
            case AccountAction.SignIn:
                SignIn();
                break;
            case AccountAction.Cancel:
                Cancel();
                break;
        }
    }

    private string FolderOf(AikoEnvironment environment) =>
        AgentAccounts.FolderFor(ThisComputer.Platform, _agent, _editor.Current, environment, ThisComputer.Home);

    private void Cancel() => _waiting?.Cancel();

    /// A folder that is signed in already is connected at once, with no page in the browser.
    private async void SignIn()
    {
        if (SettingsScene.EnvironmentsFile is not null || _environment() is not { } environment)
        {
            return;
        }

        var folder = FolderOf(environment);
        Show(AccountStage.Checking);
        var signedIn = await AgentSignIn.IsSignedIn(_agent, folder);
        if (!signedIn && !_left)
        {
            signedIn = await WaitForBrowser(folder);
        }

        // Asked again by the folder: the name may have changed while the person was in the browser.
        if (signedIn && !_left && _environment() is { } now)
        {
            _editor.Commit(EnvironmentEdits.Connect(_editor.Current, now.Name, _agent.Id, folder), $"connected an account of {_agent.Id}");
        }

        Show(signedIn ? AccountStage.Connected : AccountStage.NotFinished);
    }

    private async Task<bool> WaitForBrowser(string folder)
    {
        using var waiting = _waiting = new CancellationTokenSource();
        Show(AccountStage.Waiting);
        try
        {
            return await AgentSignIn.SignIn(_agent, folder, waiting.Token);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Write($"sign-in: no folder for {_agent.Id} ({e.GetType().Name})");
            return false;
        }
        finally
        {
            _waiting = null;
        }
    }
}
