using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The account of one agent beside Claude Code on the page of an environment: its state, the pair
/// that connects it and a quiet line about where the sign-in stays. What it says at each stage is
/// in AccountLine.
sealed class AgentAccountBlock : StackPanel
{
    private readonly AgentDescription _agent;
    private readonly PageKeys _keys;
    private readonly EnvironmentsEditor _editor;
    private readonly Func<AikoEnvironment?> _environment;

    private readonly ContentControl _sign = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Focusable = false };
    private readonly TextBlock _state = new() { Style = SettingsStyles.Of("RowHint"), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _hint = new() { Style = SettingsStyles.Of("RowHint"), Margin = new Thickness(0, 8, 0, 0) };
    private readonly ContentControl _pair = new() { Focusable = false, VerticalAlignment = VerticalAlignment.Center };

    private readonly TextBlock _folder = new() { Style = SettingsStyles.Of("RowNote"), Margin = new Thickness(2, 0, 12, 0), TextTrimming = TextTrimming.CharacterEllipsis };

    private CancellationTokenSource? _waiting;
    private Waiter? _install;
    private bool _left;

    public AgentAccountBlock(AgentDescription agent, PageKeys keys, EnvironmentsEditor editor, Func<AikoEnvironment?> environment)
    {
        _agent = agent;
        _keys = keys;
        _editor = editor;
        _environment = environment;
        Margin = new Thickness(0, 20, 0, 0);

        var state = new DockPanel();
        DockPanel.SetDock(_sign, Dock.Left);
        state.Children.Add(_sign);
        state.Children.Add(_state);
        var inside = new StackPanel();
        inside.Children.Add(state);
        inside.Children.Add(_hint);

        // The folder and the pair under the frame, as under the account of Claude.
        var under = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(_pair, Dock.Right);
        under.Children.Add(_pair);
        under.Children.Add(_folder);

        Children.Add(new TextBlock { Text = string.Format(Strings.SectionAccountOf, agent.Name), Style = SettingsStyles.Of("SectionLabel"), Margin = new Thickness(0, 0, 0, 6) });
        Children.Add(new PixelBorder
        {
            Background = Tokens.Brush("BlockFill"),
            BorderBrush = Tokens.Brush("Hairline"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 10, 12, 10),
            Child = inside,
        });
        Children.Add(under);
        Children.Add(new TextBlock { Text = string.Format(Strings.AccountKept, agent.Name), Style = SettingsStyles.Of("RowHint"), Margin = new Thickness(0, 6, 0, 0) });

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
        _folder.Text = _environment() is { } environment ? PageLines.ShortPath(FolderOf(environment)) : "";
        _sign.Content = SignMark.Create(stage == AccountStage.Connected ? StateSign.Done : StateSign.Open);
        _state.Text = line.State;
        _hint.Text = line.Hint;
        _hint.Visibility = line.Hint.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _pair.Content = line.Pair is { } pair ? _keys.Pair(pair, () => Act(line.Action)) : null;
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
