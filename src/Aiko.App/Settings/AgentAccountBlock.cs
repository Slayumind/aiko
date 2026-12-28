using System.Windows;
using System.Windows.Controls;
using Aiko.Core;

namespace Aiko.App;

/// The account of one agent beside Claude Code as a frame: its state, the folder of its sign-in and a
/// quiet line: what to do at this stage, or where the sign-in stays. In the settings the pair of the
/// stage stands in the frame; on the first run it stands in the keys line, and the frame has none.
sealed class AgentAccountBlock : ContentControl
{
    private readonly PageKeys? _keys;
    private readonly AccountFrame _frame = new();
    private readonly TextBlock _folder;

    /// keys: the page that takes the pair, or null on the first run.
    public AgentAccountBlock(AgentConnection account, PageKeys? keys)
    {
        Account = account;
        _keys = keys;
        Focusable = false;
        Margin = new Thickness(0, Tokens.Get<double>("Space20"), 0, 0);
        _frame.Agent = account.Agent;
        _frame.StateRow(Strings.AccountStateLabel);
        _folder = _frame.Row(Strings.AccountFolderLabel);
        Content = _frame;

        account.Changed += Show;
        Show();
    }

    public AgentConnection Account { get; }

    /// The page is left: a sign-in that is not finished stops with it.
    public void Leave() => Account.Dispose();

    /// The folder is made by the name of the environment, so it follows a new name.
    public void ShowFolder() => _folder.Text = PageLines.ShortPath(Account.Folder);

    private void Show()
    {
        var line = Account.Line;
        ShowFolder();
        _frame.ShowState(Account.Stage == AccountStage.Connected, line.State);
        _frame.Say(line.Hint.Length > 0 ? line.Hint : Strings.AccountKept);
        if (_keys is not null)
        {
            _frame.Offer = line.Pair is { } pair ? _keys.Pair(pair, Account.Act) : null;
            _keys.Stop = line.Action == AccountAction.Cancel ? Account.Cancel : null;
        }
    }
}
