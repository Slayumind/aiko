using System.IO;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The step of the accounts (AIKO-721): Claude Code, which Aiko needs, and once it is signed in, the
/// agents beside it, which can wait, and the name of the environment. Each account has the same frame as
/// on the page of an environment.
public partial class ChecklistPage
{
    private readonly List<AgentAccountBlock> _agents = [];

    /// The folders of the agents connected on this page, by agent, until the environments are written.
    private readonly Dictionary<string, string> _agentFolders = [];

    private TextBlock _firstEmail = null!;
    private string _claudeEmail = "";

    /// Claude Code was opened for the sign-in, or did not open. Null before that.
    private bool? _claudeOpened;

    /// connected: the folders of the page made before this one in another language.
    private void MakeAccounts(IReadOnlyDictionary<string, string> connected)
    {
        foreach (var (agent, folder) in connected)
        {
            _agentFolders[agent] = folder;
        }

        FirstClaude.Agent = AgentCatalog.Claude;
        FirstClaude.StateRow(Strings.AccountStateLabel);
        _firstEmail = FirstClaude.Row(Strings.EmailLabel);
        foreach (var agent in AgentCatalog.All.Where(agent => agent.Account is not null))
        {
            var account = new AgentConnection(
                agent, () => new EnvironmentSettings(BuildEnvironments()), () => BuildEnvironments()[0], (_, folder) => KeepAccount(agent.Id, folder));
            var block = new AgentAccountBlock(account, _steps ? null : Keys);
            account.Changed += Refresh;
            _agents.Add(block);
            FirstAgents.Children.Add(block);
        }
    }

    private void ShowAccounts()
    {
        FirstClaude.ShowState(_firstSignedIn, _firstSignedIn ? Strings.StateConnected : Strings.StateSignInNeeded);
        FirstClaude.Fill(_firstEmail, _firstSignedIn ? _claudeEmail : "");
        FirstSignedIn.Visibility = _firstSignedIn ? Visibility.Visible : Visibility.Collapsed;
        if (_firstSignedIn)
        {
            FirstClaude.Say("");
        }
        else if (_claudeOpened is { } opened)
        {
            FirstClaude.Say(opened ? Strings.LoginHow : Strings.ClaudeDidNotOpen, opened ? "Muted" : "Caution");
        }
        else
        {
            FirstClaude.Say(Strings.LoginNever);
        }

        _agents.ForEach(block => block.ShowFolder());
        FirstRow.Note = ChecklistKeys.AccountsNote(_firstSignedIn, Agents(connected: false));
    }

    private List<AgentDescription> Agents(bool connected) =>
        [.. _agents.Select(block => block.Account).Where(account => account.IsConnected == connected).Select(account => account.Agent)];

    /// The step came to the page: the accounts are looked at again, as the person may have signed in
    /// meanwhile.
    private void LookAtAccounts()
    {
        _claudeOpened = null;
        GatherFacts();
        Refresh();
        LookAtAgents();
    }

    private void LookAtAgents()
    {
        if (_opened == ChecklistItem.FirstAccount && _firstSignedIn)
        {
            _agents.ForEach(block => block.Account.Look());
        }
    }

    private void SignInFirst()
    {
        // A Claude Code that did not open is said in the frame, never left in silence.
        _claudeOpened = ClaudeLauncher.Open(FirstFolder, Home);
        ShowAccounts();
        if (_claudeOpened == true)
        {
            Wait(Waiter.ForSignIn(FirstFolder, ClaudeSignedIn));
        }
    }

    /// The step stays: the name and the other agents have just come to it, and Enter leads on.
    internal void ClaudeSignedIn() => LookAtAccounts();

    /// The person signed in to an agent beside Claude Code. The first run keeps the folder among the
    /// answers until its last page; somebody who is set up has it written at once.
    internal void KeepAccount(string agent, string folder)
    {
        _agentFolders[agent] = folder;
        SaveAnswers();
        Refresh();
    }

    /// The pairs of the step. In the settings the pair of an agent stands in its own frame.
    private IReadOnlyList<KeyAction> AccountAnswers()
    {
        if (!_firstSignedIn)
        {
            return [new(ChecklistKeys.Answer(Strings.SignIn), SignInFirst)];
        }

        return _steps
            ? [.. _agents.Select(block => block.Account).Where(account => account.Line.Named is not null).Select(account => new KeyAction(account.Line.Named!, account.Act))]
            : [];
    }
}
