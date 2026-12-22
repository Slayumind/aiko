using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

public partial class EnvironmentPage : UserControl, IKeyedPage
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
    private readonly TextBlock _recycleWhy = PageLines.Under(Strings.RecycleWhy);
    private readonly SettingsQuestion _unbind;

    /// The bound folder chosen in the list: Del unbinds it.
    private string? _chosen;

    public EnvironmentPage(EnvironmentsEditor editor, string folder)
    {
        InitializeComponent();
        _editor = editor;
        _folder = folder;
        _recycle = PageLines.Tick(Strings.MoveToRecycleBin, _recycleWhy);
        _recycleWhy.Visibility = Visibility.Collapsed;
        _recycle.Checked += (_, _) => _recycleWhy.Visibility = Visibility.Visible;
        _recycle.Unchecked += (_, _) => _recycleWhy.Visibility = Visibility.Collapsed;
        _remove = new SettingsQuestion(Keys, Strings.SettingsKeyRemoveEnvironment, "");
        _remove.Add(_recycle);
        _remove.Opening += () => _recycle.IsChecked = false;
        _remove.Confirmed += RemoveConfirmed;
        _unbind = new SettingsQuestion(Keys, Strings.SettingsKeyRemoveBinding, "");
        _unbind.Confirmed += UnbindChosen;
        UnbindHost.Content = _unbind;
        SetUpPair.Content = Keys.Pair(SettingsKeys.SetUpCommands, () => ChecklistRequested?.Invoke(ChecklistItem.Commands));
        ClaudeLabel.Text = string.Format(Strings.SectionAccountOf, AgentCatalog.Claude.Name);
        foreach (var agent in AgentCatalog.All.Where(agent => agent.Account is not null))
        {
            var block = new AgentAccountBlock(agent, Keys, _editor, () => Current);
            _agents.Add(block);
            AgentAccounts.Children.Add(block);
        }

        _editor.Changed += Fill;
        Fill();
    }

    public PageKeys Keys { get; } = new();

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

        Title.Text = environment.Name;
        TitlePlan.Text = account.PlanLabel;
        TitleChip.Visibility = account.PlanLabel.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        DefaultMark.Visibility = isDefault && two ? Visibility.Visible : Visibility.Collapsed;

        Email.Text = account.Email ?? "—";
        PlanText.Text = account.PlanLabel.Length > 0 ? account.PlanLabel : "—";
        // The state is a sign, as in every row (D-552): [x] signed in, [ ] not yet.
        StateSign.Content = SignMark.Create(signedIn ? Aiko.Core.Series.StateSign.Done : Aiko.Core.Series.StateSign.Open);
        StateText.Text = signedIn ? Strings.StateConnected : Strings.StateSignInNeeded;
        FolderLine.Text = PageLines.ShortPath(_folder);
        SignInPair.Content = Keys.Pair(SettingsKeys.SignIn(signedIn), SignIn);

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

    /// The agent of the conversations that start from a card, a release or a deck. With Claude alone
    /// there is nothing to choose.
    private void FillDefaultAgent(AikoEnvironment environment)
    {
        DefaultAgentBlock.Children.Clear();
        var agents = environment.Agents.Select(AgentCatalog.Find).OfType<AgentDescription>().ToList();
        if (agents.Count < 2)
        {
            return;
        }

        var choice = new BracketChoice([.. agents.Select(agent => agent.Name)], agents.FindIndex(agent => agent.Id == environment.DefaultAgent));
        choice.Picked += at => _editor.Commit(
            EnvironmentEdits.SetDefaultAgent(_editor.Current, environment.Name, agents[at].Id), "changed the agent of new conversations");

        DefaultAgentBlock.Children.Add(new TextBlock { Text = Strings.SectionNewConversations, Style = (Style)FindResource("SectionLabel"), Margin = new Thickness(0, 0, 0, 6) });
        DefaultAgentBlock.Children.Add(PageLines.Line(
            new TextBlock { Text = Strings.DefaultAgentTitle, Style = (Style)FindResource("RowName") }, choice));
        DefaultAgentBlock.Children.Add(new TextBlock { Text = Strings.DefaultAgentWhat, Style = (Style)FindResource("RowHint"), Margin = new Thickness(0, 2, 0, 0) });
    }

    private void FillBound(AikoEnvironment environment, bool two)
    {
        BoundList.Children.Clear();

        // The Office folder is always first and stays: Aiko made it, and it cannot be unbound (D-496).
        if (environment.OfficeFolder is { } office)
        {
            BoundList.Children.Add(OfficeFolderRow(office));
        }

        if (!two)
        {
            return;
        }

        var others = environment.ProjectFolders
            .Where(f => environment.OfficeFolder is not { } office || !RealClaude.SameFolder(f, office))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
        // The first folder is chosen until another one is: Del always has a folder to name.
        if (!others.Any(f => _chosen is not null && RealClaude.SameFolder(f, _chosen)))
        {
            _chosen = others.FirstOrDefault();
        }

        foreach (var folder in others)
        {
            BoundList.Children.Add(FolderRow(folder, _chosen is not null && RealClaude.SameFolder(folder, _chosen)));
        }

        if (_chosen is not null)
        {
            _unbind.SetWords(Strings.SettingsUnbindAsk, _chosen, environment.Name);
        }

        if (others.Count == 0 && environment.OfficeFolder is null)
        {
            BoundList.Children.Add(new TextBlock { Text = Strings.NoneBound, Style = (Style)FindResource("RowHint"), Margin = new Thickness(0, 0, 0, 6) });
        }
    }

    /// One bound folder: its path, raised when chosen; a click chooses it, and Del unbinds the
    /// chosen one. Under a folder that just came from another environment, a line that says from which.
    private Border FolderRow(string folder, bool chosen)
    {
        var path = new TextBlock
        {
            Text = PageLines.ShortPath(folder),
            Style = (Style)FindResource("RowNote"),
            Foreground = Tokens.Brush("Ink"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = folder,
        };

        var inside = new StackPanel();
        inside.Children.Add(path);
        if (_moved is { } moved && RealClaude.SameFolder(moved.Folder, folder))
        {
            inside.Children.Add(new TextBlock { Text = string.Format(Strings.FolderMovedFrom, moved.From), Style = (Style)FindResource("RowHint"), Margin = new Thickness(0, 2, 0, 0) });
        }

        var row = new Border
        {
            Background = Tokens.Brush(chosen ? "Raised" : "SoftFill"),
            Padding = new Thickness(10, 6, 10, 6),
            Margin = new Thickness(0, 0, 0, 4),
            Cursor = Cursors.Hand,
            Child = inside,
        };
        row.MouseLeftButtonUp += (_, _) =>
        {
            _chosen = folder;
            Fill();
        };
        return row;
    }

    /// «A add» and, with a folder to unbind, the red «Del unbind» under the list.
    private StackPanel FolderKeys(AikoEnvironment environment)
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
        environment.ProjectFolders.Any(f => _chosen is not null && RealClaude.SameFolder(f, _chosen));

    /// The question before a folder leaves this environment.
    private void UnbindChosen()
    {
        if (_chosen is not { } folder)
        {
            return;
        }

        _chosen = null;
        _editor.Commit(EnvironmentEdits.Unbind(_editor.Current, folder), "unbound a folder");
    }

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
        OpenedLine.Text = opened ? Strings.ClaudeOpened : Strings.ClaudeDidNotOpen;
        OpenedPanel.IsOpen = true;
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
        CommandNote.Foreground = Tokens.Brush(problem == CommandProblem.None ? "Muted" : "Caution");
    }


    // ---- removing: a red question, and the Recycle Bin only when ticked ----

    /// The line at the end of the page: why .claude stays, or the red pair that removes the
    /// environment, with its question under it.
    private void FillEnd(AikoEnvironment environment, bool removable)
    {
        EndBlock.Children.Clear();
        var note = new TextBlock { Text = removable ? "" : Strings.KeepClaude, Style = SettingsStyles.Of("RowHint") };
        EndBlock.Children.Add(removable
            ? PageLines.Line(note, Keys.Pair(Unbinding(environment) ? SettingsKeys.RemoveEnvironment with { Tone = KeyTone.Closed } : SettingsKeys.RemoveEnvironment, _remove.Ask))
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
