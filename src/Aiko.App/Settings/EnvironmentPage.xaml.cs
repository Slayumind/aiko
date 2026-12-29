using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

public partial class EnvironmentPage : UserControl, IKeyedPage, IHeadedPage
{
    private static string Home => ThisComputer.Home;

    private readonly EnvironmentsEditor _editor;

    /// The page follows the account folder, not the name: the name is what changes on this page.
    private readonly string _folder;

    private string? _suggestion;
    private bool _filling;
    private Waiter? _signIn;

    private readonly List<AgentAccountBlock> _agents = [];

    private readonly SettingsQuestion _remove;
    private readonly CheckBox _recycle;
    private readonly SettingsQuestion _unbind;

    private readonly TextBlock _email;
    private readonly TextBlock _plan;
    private readonly TextBlock _folderLine;

    /// The bound folder chosen in the list: Del unbinds it. None until one is chosen, and then Del
    /// asks about the environment.
    private string? _chosen;

    /// The last bound folder has just left the list. A Del pressed once more was meant for a folder, so
    /// it asks nothing until the person goes to another part of the page.
    private bool _emptied;

    public EnvironmentPage(EnvironmentsEditor editor, string folder)
    {
        InitializeComponent();
        _editor = editor;
        _folder = folder;
        _recycle = PageLines.Tick(Strings.MoveToRecycleBin, PageLines.Under(Strings.RecycleWhy));
        _remove = new SettingsQuestion(Keys, Strings.SettingsKeyRemoveEnvironment, "");
        _remove.Add(_recycle);
        _remove.Opening += () => _recycle.IsChecked = false;
        _remove.Confirmed += RemoveConfirmed;
        _unbind = new SettingsQuestion(Keys, Strings.SettingsKeyRemoveBinding, "");
        _unbind.Confirmed += UnbindChosen;
        UnbindHost.Content = _unbind;
        SetUpPair.Content = Keys.Pair(SettingsKeys.SetUpCommands, () => ChecklistRequested?.Invoke(ChecklistItem.Commands));
        Claude.Agent = AgentCatalog.Claude;
        _email = Claude.Row(Strings.EmailLabel);
        _plan = Claude.Row(Strings.PlanLabel);
        Claude.StateRow(Strings.AccountStateLabel);
        _folderLine = Claude.Row(Strings.AccountFolderLabel);
        foreach (var agent in AgentCatalog.All.Where(agent => agent.Account is not null))
        {
            // Asked for again by the folder: the name may have changed while the person was in the browser.
            var account = new AgentConnection(agent, () => _editor.Current, () => Current, (environment, kept) =>
                _editor.Commit(EnvironmentEdits.Connect(_editor.Current, environment.Name, agent.Id, kept), $"connected an account of {agent.Id}"));
            var block = new AgentAccountBlock(account, Keys);
            account.Look();
            _agents.Add(block);
            AgentAccounts.Children.Add(block);
        }

        _editor.Changed += Fill;
        Fill();
        PreviewMouseDown += (_, _) => LeaveList();
        PreviewGotKeyboardFocus += (_, _) => LeaveList();
    }

    public PageKeys Keys { get; } = new();

    Head IHeadedPage.Head => Heading;

    /// Opens the checklist at the item that sets up what this page is missing.
    public event Action<ChecklistItem>? ChecklistRequested;

    /// A folder that came here from another environment, and the name of that one: the row says so
    /// until the page is left.
    private (string Folder, string From)? _moved;

    /// Raised after the environment is gone, with the words to show on the page that comes next.
    public event Action<string>? Removed;

    /// Called when the page is left or the window closes. A name typed and not yet confirmed is
    /// applied, the way leaving the field applies it.
    public void Leave()
    {
        CommitName();
        CommitCommand();
        CommitNorm();
        _editor.Changed -= Fill;
        _signIn?.Dispose();
        _agents.ForEach(block => block.Leave());
    }

    public void ShowNote(string text)
    {
        NoteText.Text = text;
        NotePanel.IsOpen = true;
    }

    private AikoEnvironment? Current => _editor.Current.Environments.FirstOrDefault(e => e.Holds(_folder));

    private void Fill()
    {
        if (Current is not { } environment)
        {
            return;
        }

        _filling = true;

        var settings = _editor.Current;
        var account = ClaudeAccounts.Read(_folder);
        var signedIn = File.Exists(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, _folder));
        var two = settings.Environments.Count > 1;
        var isDefault = settings.Default(Home)?.Name == environment.Name;

        Heading.Text = environment.Name;
        TitleWords.Text = string.Join(" · ", new[] { account.PlanLabel, isDefault && two ? Strings.ByDefault : "" }.Where(word => word.Length > 0));

        Claude.Fill(_email, account.Email ?? "");
        Claude.Fill(_plan, account.PlanLabel);
        _folderLine.Text = PageLines.ShortPath(_folder);
        Claude.ShowState(signedIn, signedIn ? Strings.StateConnected : Strings.StateSignInNeeded);
        Claude.Offer = Keys.Pair(SettingsKeys.SignIn(signedIn), SignIn);

        DirectToggle.IsChecked = environment.DirectMode;
        Ticks.SetWhat(DirectToggle, account.Plan is ClaudePlan.Team or ClaudePlan.Enterprise
            ? Strings.DirectModeWhat + " " + Strings.DirectModeAsk
            : Strings.DirectModeWhat);

        // A field somebody is typing in keeps what they typed.
        if (!NameBox.IsKeyboardFocusWithin)
        {
            NameBox.Text = environment.Name;
        }

        if (!CommandBox.IsKeyboardFocusWithin)
        {
            CommandBox.Text = environment.Command;
        }

        ShowCommandNote(CommandProblem.None);
        _agents.ForEach(block => block.ShowFolder());
        FillDefaultAgent(environment);
        FillBound(environment, two);
        FillOffice(environment, settings);
        NeedCommandsPanel.IsOpen = two && !CommandFolder.IsSetUp;
        FolderPairs.Content = two ? FolderKeys(environment) : null;
        DefaultToggle.Visibility = two ? Visibility.Visible : Visibility.Collapsed;
        DefaultToggle.IsChecked = isDefault;
        OneEnvironmentNote.Text = string.Format(Strings.FoldersOneEnvironment, environment.Name);
        OneEnvironmentNote.Visibility = two ? Visibility.Collapsed : Visibility.Visible;

        FillEnd(environment, EnvironmentEdits.CanRemove(settings, environment.Name, Home));

        _filling = false;
    }

    private void FillDefaultAgent(AikoEnvironment environment)
    {
        var agents = environment.Agents.Select(AgentCatalog.Find).OfType<AgentDescription>().ToList();
        DefaultAgentBlock.Visibility = agents.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        var chosen = agents.FindIndex(agent => agent.Id == environment.DefaultAgent);
        string[] names = [.. agents.Select(agent => agent.Name)];

        // The choice that is there already shows it: drawn anew it would lose the keyboard.
        if (DefaultAgent.Content is BracketChoice shown && shown.Chosen == chosen && shown.Words.SequenceEqual(names))
        {
            return;
        }

        var choice = new BracketChoice(names, chosen) { TakesKeyboard = true, Sign = (at, tone) => AgentSign.BeforeName(agents[at].Id, tone) };
        choice.Picked += at => _editor.Commit(
            EnvironmentEdits.SetDefaultAgent(_editor.Current, Current?.Name ?? environment.Name, agents[at].Id), "changed the agent of new conversations");
        DefaultAgent.Content = choice;
    }

    private void FillBound(AikoEnvironment environment, bool two)
    {
        // The Office folder is always first and stays: Aiko made it, and it cannot be unbound (D-496).
        var rows = new List<EdgeRow>();
        if (environment.OfficeFolder is { } office)
        {
            rows.Add(new EdgeRow(PageLines.ShortPath(office), aside: Strings.Office) { ToolTip = Strings.OfficeSettingsPinnedTip });
        }

        var others = two ? Others(environment) : [];
        if (!others.Any(IsChosen))
        {
            _chosen = null;
        }

        rows.AddRange(others.Select(FolderRow));
        BoundList.Put(rows);
        NoneBound.Visibility = two && others.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_chosen is not null)
        {
            _unbind.SetWords(Strings.SettingsUnbindAsk, _chosen, environment.Name);
        }
    }

    private bool IsChosen(string folder) => _chosen is not null && RealClaude.SameFolder(folder, _chosen);

    /// One bound folder: a click, Space or Enter chooses it, and once more lets it go. Under a folder
    /// that just came from another environment, a line that says from which.
    private EdgeRow FolderRow(string folder)
    {
        var from = _moved is { } moved && RealClaude.SameFolder(moved.Folder, folder) ? string.Format(Strings.FolderMovedFrom, moved.From) : null;
        return new EdgeRow(PageLines.ShortPath(folder), under: from, chosen: IsChosen(folder), pick: () =>
        {
            Keys.Cancel();
            _chosen = IsChosen(folder) ? null : folder;
            Fill();
        })
        { ToolTip = folder };
    }

    /// «A add» and, with a folder to unbind, the red «Del unbind» under the list.
    private WrapPanel FolderKeys(AikoEnvironment environment)
    {
        var add = Keys.Pair(SettingsKeys.AddFolder, PickFolder);
        if (!Unbinding(environment))
        {
            return PageLines.Pairs(add);
        }

        return PageLines.Pairs(add, Keys.Pair(SettingsKeys.Unbind, _unbind.Ask));
    }

    /// A bound folder is chosen: Del unbinds it, and the removal of the environment waits (D-567).
    private bool Unbinding(AikoEnvironment environment) =>
        environment.ProjectFolders.Any(IsChosen);

    /// The question before a folder leaves this environment.
    private void UnbindChosen()
    {
        if (_chosen is not { } folder)
        {
            return;
        }

        // The next folder is chosen, or the one before the last: a Del pressed once more asks about a
        // folder again and never about the whole environment.
        var folders = Current is { } environment ? Others(environment) : [];
        var at = folders.FindIndex(IsChosen);
        folders.RemoveAll(IsChosen);
        _chosen = folders.Count > 0 ? folders[Math.Clamp(at, 0, folders.Count - 1)] : null;
        _editor.Commit(EnvironmentEdits.Unbind(_editor.Current, folder), "unbound a folder");
        _emptied = _chosen is null;
        Fill();
    }

    /// The person went to another part of the page after the last folder left: Del asks about the
    /// environment again.
    private void LeaveList()
    {
        if (_emptied && !_filling)
        {
            _emptied = false;
            Fill();
        }
    }

    /// The bound folders without the one of the Office, in the order of the list.
    private static List<string> Others(AikoEnvironment environment) =>
        [.. environment.ProjectFolders
            .Where(f => environment.OfficeFolder is not { } office || !RealClaude.SameFolder(f, office))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)];

    private void PickFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Strings.PickProject };
        if (dialog.ShowDialog() == true)
        {
            AddFolder(dialog.FolderName);
        }
    }

    /// Binds the folder here. A folder of another environment moves here, and its row says from
    /// where (D-398). For --try-settings, which cannot click through the folder dialog.
    internal void AddFolder(string folder)
    {
        if (Current is not { } environment || environment.ProjectFolders.Any(f => RealClaude.SameFolder(f, folder)))
        {
            return;
        }

        var from = EnvironmentEdits.Bindings(_editor.Current).FirstOrDefault(b => RealClaude.SameFolder(b.Folder, folder))?.Environment;
        _moved = from is null ? null : (folder, from);
        _editor.Commit(EnvironmentEdits.Bind(_editor.Current, folder, environment.Name), from is null ? "bound a folder" : "moved a folder to another environment");
    }

    /// On: every folder that is not bound runs here. Off: it runs in the other environment.
    private void OnDefaultChanged(object sender, RoutedEventArgs e)
    {
        if (_filling || Current is not { } environment)
        {
            return;
        }

        var target = DefaultToggle.IsChecked == true
            ? environment.Name
            : _editor.Current.Environments.FirstOrDefault(x => x.Name != environment.Name)?.Name;
        if (target is not null)
        {
            _editor.Commit(EnvironmentEdits.SetDefault(_editor.Current, target), "changed the default environment");
        }
    }

    // ---- the account ----

    private void SignIn()
    {
        var opened = ClaudeLauncher.Open(_folder, Home);
        Claude.Say(opened ? Strings.ClaudeOpened : Strings.ClaudeDidNotOpen, opened ? "Muted" : "Caution");
        if (!opened)
        {
            return;
        }

        // The sign turns to [x] by itself once the sign-in is done in the browser.
        if (!File.Exists(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, _folder)))
        {
            _signIn?.Dispose();
            _signIn = Waiter.ForSignIn(_folder, Fill);
        }
    }

    private void OnDirectChanged(object sender, RoutedEventArgs e)
    {
        if (_filling || Current is not { } environment)
        {
            return;
        }

        var on = DirectToggle.IsChecked == true;
        _editor.Commit(EnvironmentEdits.SetDirectMode(_editor.Current, environment.Name, on), $"direct mode {(on ? "on" : "off")}");
    }

    // ---- name and command: applied on Enter or when the field is left (D-179) ----

    private void OnNameKeyDown(object sender, KeyEventArgs e)
    {
        if (InputKeys.IsKey(e.Key, InputAction.Open))
        {
            CommitName();
            e.Handled = true;
        }
    }

    private void OnNameLeft(object sender, KeyboardFocusChangedEventArgs e) => CommitName();

    private void OnCommandKeyDown(object sender, KeyEventArgs e)
    {
        if (InputKeys.IsKey(e.Key, InputAction.Open))
        {
            CommitCommand();
            e.Handled = true;
        }
    }

    private void OnCommandLeft(object sender, KeyboardFocusChangedEventArgs e) => CommitCommand();

    private void CommitName()
    {
        if (Current is not { } environment)
        {
            return;
        }

        var wanted = NameBox.Text.Trim();
        var problem = wanted == environment.Name
            ? Core.NameProblem.None
            : EnvironmentEdits.CheckName(_editor.Current, environment.Name, wanted);

        NameProblemText.Text = problem switch
        {
            Core.NameProblem.Empty => Strings.NameEmpty,
            Core.NameProblem.TooLong => Strings.NameTooLong,
            Core.NameProblem.Taken => Strings.NameTaken,
            _ => NameProblemText.Text,
        };
        NameProblemPanel.IsOpen = problem != Core.NameProblem.None;

        if (problem != Core.NameProblem.None || wanted == environment.Name)
        {
            return;
        }

        var renamed = EnvironmentEdits.Rename(_editor.Current, environment.Name, wanted, _editor.CommandsInstalled);
        _suggestion = renamed.SuggestedCommand;

        // The sessions of the terminal know their environment by its name: they go with it. An
        // open terminal window does the same when it follows the settings.
        SettingsStore.SaveTerminal(SettingsStore.LoadTerminal().RenameEnvironment(environment.Name, wanted));
        _editor.Commit(renamed.Settings, "renamed an environment");
        ShowSuggestion();
    }

    private void CommitCommand()
    {
        if (Current is not { } environment)
        {
            return;
        }

        var wanted = CommandBox.Text.Trim();
        if (wanted == environment.Command)
        {
            ShowCommandNote(CommandProblem.None);
            return;
        }

        var problem = EnvironmentEdits.CheckCommand(_editor.Current, environment.Name, wanted);
        ShowCommandNote(problem);
        if (problem != CommandProblem.None)
        {
            return;
        }

        _suggestion = null;
        ShowSuggestion();
        _editor.Commit(EnvironmentEdits.SetCommand(_editor.Current, environment.Name, wanted), "changed a command");
    }

    private void TakeSuggestion()
    {
        if (_suggestion is null)
        {
            return;
        }

        CommandBox.Text = _suggestion;
        CommitCommand();
    }

    private void ShowSuggestion()
    {
        SuggestionPanel.IsOpen = _suggestion is not null;
        if (_suggestion is not null)
        {
            SuggestionPair.Content = Keys.Pair(SettingsKeys.Rename(_suggestion), TakeSuggestion);
        }

        CommandNote.Visibility = _suggestion is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowCommandNote(CommandProblem problem)
    {
        CommandNote.Text = problem switch
        {
            CommandProblem.None => Strings.CmdShells,
            CommandProblem.Empty => Strings.CmdEmpty,
            CommandProblem.TooLong => Strings.CmdTooLong,
            CommandProblem.BadCharacters => Strings.CmdBadCharacters,
            CommandProblem.Reserved => Strings.CmdReserved,
            _ => Strings.CmdTaken,
        };
        CommandNote.Foreground = Tokens.Brush(problem == CommandProblem.None ? "QuietText" : "Caution");
    }

    // ---- removing: a red question, and the Recycle Bin only when ticked ----

    /// The line at the end of the page: why .claude stays, or the red pair that removes the
    /// environment, with its question under it.
    private void FillEnd(AikoEnvironment environment, bool removable)
    {
        EndBlock.Children.Clear();
        var note = new TextBlock { Text = removable ? Strings.RemoveEnvironmentWhat : Strings.KeepClaude, Style = SettingsStyles.Of("QuietHint") };
        EndBlock.Children.Add(removable
            ? PageLines.Line(note, Keys.Pair(_emptied || Unbinding(environment) ? SettingsKeys.RemoveEnvironment with { Tone = KeyTone.Closed } : SettingsKeys.RemoveEnvironment, _remove.Ask))
            : note);
        _remove.SetWords(Strings.RemoveEnvironmentLine, environment.Command, environment.Name);
        (_remove.Parent as Panel)?.Children.Remove(_remove);
        EndBlock.Children.Add(_remove);
    }

    private void RemoveConfirmed()
    {
        if (Current is not { } environment)
        {
            return;
        }

        var name = environment.Name;
        var toBin = _recycle.IsChecked == true;
        Leave();
        AskBeforeRemoving(name, () =>
        {
            var recycled = _editor.Remove(name, toBin);
            Removed?.Invoke(string.Format(recycled ? Strings.EnvironmentRemovedToBin : Strings.EnvironmentRemoved, name));
        });
    }

    /// What the window does before the environment goes: while its sessions run it asks, and stops
    /// them after a yes (D-351). With no window of sessions the step runs at once.
    public Action<string, Action> AskBeforeRemoving { get; set; } = (_, step) => step();
}
