using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The environment checklist (D-165), a page of the settings window (D-177).
///
/// The page only gathers facts and draws them. Which item is ready, blocked or done, and which one
/// opens next, is decided by WizardChecklist in the core. Nothing outside Aiko's own settings is
/// written before Finish, except the one thing the person asks for right away: signing in, which
/// happens in Claude Code.
public partial class ChecklistPage : UserControl, IKeyedPage
{
    /// The answers of the items, pairs at the right of their blocks (AIKO-664). On the first run they
    /// stand in the keys line instead, and this has none.
    public PageKeys Keys { get; } = new();

    private readonly BracketChoice _placeChoice = new([Strings.PlaceTray, Strings.PlaceIsland], 0);
    private readonly BracketChoice _meetWhere = new(["", ""], 0);
    private bool _creating;

    /// The commands have no problem and can be added.
    private bool _commandsGood = true;

    /// The word of the copy pair: what the last copy came to, until another step opens.
    private string _copyWord = Strings.InstallCopy;

    private const string InstallCommandText = "irm https://claude.ai/install.ps1 | iex";

    /// The official page on installing Claude Code, for when the command did not work.
    private const string InstallPage = "https://code.claude.com/docs/en/setup";

    private static string Home => ThisComputer.Home;
    private static string FirstFolder => Path.Combine(Home, ClaudeConfigFolder.DefaultFolderName);

    private readonly List<ChecklistRow> _rows;

    /// The chibi of «Meet Aiko»: it answers the person and is still otherwise (D-656).
    private readonly ChibiFace _meetFace = new(44);

    /// The crimson mass of the last page, the only one of the first run.
    private readonly Mass _allSet = Mass.With(new Head { Text = Strings.ChecklistAllSet, Small = true });
    private readonly List<string> _projectFolders = [];
    private readonly List<(PowerShellProfiles.Found Profile, ProfileFunction Function, ToggleButtonHolder Toggle)> _functions = [];
    private readonly Dictionary<int, CommandField> _commandFields = [];
    private EnvironmentSettings _existing = SettingsStore.LoadEnvironments();

    private bool _claudeInstalled;
    private bool _firstSignedIn;
    private string? _secondFolder;
    private bool _secondSignedIn;
    private bool _secondSkipped;
    private bool? _accessGranted;
    private bool? _commandsWanted;
    private bool _foldersVisited;
    private bool? _personaWanted;
    private bool? _statsWanted;
    private bool? _officeWanted;
    private bool _placeSeen;

    /// "Meet Aiko" was answered with environment 2 rather than environment 1.
    private bool _personaSecond;

    private Waiter? _waiter;
    private ChecklistItem? _opened;

    /// The item to open first: the second environment when the person asked to add one, and any item
    /// for a snapshot. Null opens the next item that needs an answer. steps: one item at a time, as
    /// the first run in the terminal window shows it (D-391).
    internal ChecklistPage(ChecklistItem? openFirst, bool steps = false, ChecklistAnswers? answers = null)
    {
        InitializeComponent();
        _steps = steps;
        FollowFields();

        // The order of WizardChecklist.Order: the dots, Next and the next open item agree (D-421).
        _rows = [InstallRow, FirstRow, SecondRow, AccessRow, CommandsRow, FoldersRow, MeetRow, OfficeRow, PrivacyRow, PlaceRow];
        foreach (var row in _rows)
        {
            row.HeaderClicked += OnRowClicked;
            if (steps)
            {
                row.ShowAsStep();
            }
        }

        InstallHow.Text = string.Format(InputMap.Fill(Strings.InstallHowButton), InstallCommandText);
        PlaceChoices();
        if (steps)
        {
            SummaryTitle.Text = Strings.ChecklistFirst;
            ShowLanguage();
            DonePage.SizeChanged += (_, _) => FitMass();
        }

        MeetFace.Content = _meetFace;
        AllSetHost.Content = _allSet;
        NewName.Text = "";

        GatherFacts();
        FillFromExisting();
        if (answers is not null)
        {
            Take(answers);
        }

        FillCandidates();
        Refresh();
        if (answers is { Opened: var open })
        {
            Open(open);
        }
        else
        {
            Open(openFirst ?? WizardChecklist.NextToOpen(Facts()));
        }

        // The page lives on while the person looks at other pages of the window. Hidden, it stops
        // asking the disk every two seconds; shown again, it asks again for the open item.
        Unloaded += (_, _) => Wait(null);
        Loaded += (_, _) => WaitForInstall();

        // In the settings the items stand under each other: the open one comes into sight, also while
        // it unfolds, as it may be the question the page was opened for.
        if (!steps)
        {
            Loaded += (_, _) => Dispatcher.BeginInvoke(ShowOpened, System.Windows.Threading.DispatcherPriority.Loaded);
            foreach (var row in _rows)
            {
                row.SizeChanged += (_, _) =>
                {
                    if (row.Item == _opened)
                    {
                        ShowOpened();
                    }
                };
            }
        }
    }

    private void ShowOpened() => _rows.FirstOrDefault(row => row.Item == _opened)?.BringIntoView();

    /// Raised after Finish wrote the environments, with the words for the page that comes next.
    public event Action<string>? Finished;

    /// Opens one item, for "Add a second environment" and the like.
    public void OpenItem(ChecklistItem item) => Open(item);

    /// Stops waiting for Claude Code or a sign-in, when the window closes.
    public void Close() => Wait(null);

    // ---- facts ----

    private void GatherFacts()
    {
        _claudeInstalled = ClaudeLauncher.FindClaude() is not null;
        InstallFound.Visibility = _claudeInstalled ? Visibility.Visible : Visibility.Collapsed;
        InstallNeeded.Visibility = _claudeInstalled ? Visibility.Collapsed : Visibility.Visible;
        _firstSignedIn = File.Exists(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, FirstFolder));

        if (_secondFolder is not null)
        {
            _secondSignedIn = File.Exists(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, _secondFolder));
        }

        var account = ClaudeAccounts.Read(FirstFolder);
        FirstAccountLine.Text = string.Join(" · ", new[] { account.Email, account.PlanLabel }.Where(s => !string.IsNullOrEmpty(s)));
        FirstSignedOut.Visibility = _firstSignedIn ? Visibility.Collapsed : Visibility.Visible;
        FirstSignedIn.Visibility = _firstSignedIn ? Visibility.Visible : Visibility.Collapsed;

        FillCandidates();
    }

    private WizardFacts Facts() => new()
    {
        ClaudeInstalled = _claudeInstalled,
        FirstSignedIn = _firstSignedIn,
        SecondSignedIn = _secondFolder is not null && _secondSignedIn,
        SecondSkipped = _secondSkipped,
        AccessGranted = _accessGranted,
        CommandsWanted = _commandsWanted,
        FoldersVisited = _foldersVisited,
        BoundFolders = _projectFolders.Count,
        PersonaWanted = _personaWanted,
        OfficeWanted = _officeWanted,
        StatsWanted = _statsWanted,
        PlaceSeen = _placeSeen,
    };

    /// Going through the wizard again starts from what is set up now, not from nothing.
    private void FillFromExisting()
    {
        FirstName.Text = _existing.First(Home)?.Name ?? Strings.EnvironmentPlainName;

        // What is already in place counts as answered, so adding a second environment asks only
        // about the second environment.
        // Somebody who finished the checklist before has seen where Aiko lives.
        _placeSeen = _existing.HasEnvironments;
        if (_existing.HasEnvironments)
        {
            _accessGranted = _existing.Environments.SelectMany(e => e.ConfigDirectories).All(ClaudeSettingsFile.HasOurLine) ? true : null;
            _commandsWanted = CommandFolder.IsSetUp ? true : null;
        }

        if (_existing.Second(Home) is { } second)
        {
            ChooseSecond(second.ConfigDirectories[0], second.Name);
            _projectFolders.AddRange(second.ProjectFolders);

            // The switch starts at the default in use, not at environment 1.
            RestToSecond.IsChecked = _existing.Default(Home) == second;
        }

        var settings = SettingsStore.Load();

        // A persona that is on stays on. Someone who has seen this item before already had their
        // chance to say yes, so it does not ask again by opening itself.
        _personaWanted = _existing.Environments.Any(e => e.Persona) ? true
            : _existing.HasEnvironments && settings.MeetAikoShown ? false
            : null;

        // Answered once is answered: going through the wizard again does not reopen the consent.
        _statsWanted = settings.PrivacyAsked ? settings.SendStats : null;
        _officeWanted = _existing.OfficeWanted;

        _placeChoice.Show(settings.Place == AikoPlace.Island ? 1 : 0);
        // What Windows holds, as on the general page: Finish writes this switch back to Windows.
        RunAtStartup.IsChecked = _existing.HasEnvironments ? Startup.IsEnabled() : settings.RunAtStartup;
        CheckUpdates.IsChecked = settings.CheckUpdates;

        FillCommandFields();
        FillProfileFunctions();
        FillProjectFolders();
    }

    // ---- the rows ----

    private void Refresh()
    {
        var facts = Facts();
        foreach (var row in _rows)
        {
            row.State = WizardChecklist.StateOf(row.Item, facts);
            row.Status = StatusOf(row.Item, row.State);
        }

        var (done, total) = WizardChecklist.Progress(facts);
        Counter.Text = string.Format(Strings.ChecklistCount, done, total);
        DoneWhere.Text = Island ? Strings.WizardDoneWindowIsland : Strings.WizardDoneTray;
        DoneOverflow.Visibility = Island ? Visibility.Collapsed : Visibility.Visible;
        MeetChoice(facts.SecondSignedIn);
        OfficeFoldersNote.Text = string.Format(Strings.OfficeStepFolders, string.Join(Strings.OfficeStepAnd, OfficeFoldersToBe()));

        // The count rides on the same request only with statistics on, so only then is it said.
        UpdatesWhat.Text = _statsWanted == true
            ? Strings.WizardUpdatesVersion + " " + Strings.WizardUpdatesCount
            : Strings.WizardUpdatesVersion;

        FillSummary();

        FillAccessPreview();
        FillCommandFields();
        FillProjectFolders();
        ShowPairs();
        ShowSteps();
    }

    // ---- one step at a time ----

    private readonly bool _steps;

    /// Only the open item is on the page (AIKO-664), or the last page once every item has an answer.
    /// The list of steps beside it is drawn by the window from StepRows: its signs are the progress,
    /// so the page has no bar (D-616).
    private void ShowSteps()
    {
        var ready = WizardChecklist.CanFinish(Facts());
        DoneView.AtOnce = _steps;
        DoneView.IsOpen = ready && (!_steps || _opened is null);
        if (!_steps)
        {
            return;
        }

        foreach (var child in Checklist.Children.OfType<FrameworkElement>())
        {
            child.Visibility = child is ChecklistRow row && row.Item == _opened ? Visibility.Visible : Visibility.Collapsed;
        }

        // What Aiko is and what an environment is stands over the steps that start with nothing.
        Heading.Visibility = Visibility.Collapsed;
        Welcome.Visibility = _opened is ChecklistItem.Install or ChecklistItem.FirstAccount ? Visibility.Visible : Visibility.Collapsed;
        LanguageHost.Visibility = _opened is null ? Visibility.Collapsed : Visibility.Visible;
        AllSet.Visibility = Visibility.Visible;
        DonePage.Margin = new Thickness(0);
        StartHost.Content = StartAction();
        StepsChanged?.Invoke();
    }

    /// The last page: the one thing left to do, in a frame in the middle of the page and not only in
    /// the line at the bottom (D-616).
    private PixelBorder StartAction()
    {
        var pair = ChecklistKeys.Start(_officeWanted == true);
        var key = Widgets.Text(pair.Key, "TextTitle", "Muted", FontWeights.Medium);
        var verb = Widgets.Text(pair.Verb, "TextTitle", "Ink", FontWeights.Medium);
        key.Margin = new Thickness(0, 0, KeysLine.KeyGap * 2, 0);
        var action = new PixelBorder
        {
            BorderBrush = Tokens.Brush("Ink"),
            BorderThickness = new Thickness(1),
            Background = Tokens.Brush("Background"),
            Padding = new Thickness(20, 12, 20, 12),
            Cursor = System.Windows.Input.Cursors.Hand,
            // In the narrowest window the words go under the key, never cut.
            Child = new WrapPanel { Children = { key, verb } },
        };
        Hover.On(action);
        action.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Finish();
        };
        return action;
    }

    /// One row of the list of steps: its sign, name and quiet answer, and whether it is open.
    public sealed record StepRow(ChecklistItem Item, string Title, string Status, ItemState State, bool Opened);

    public IReadOnlyList<StepRow> StepRows => [.. _rows.Select(row => new StepRow(row.Item, row.Title, row.Status, row.State, row.Item == _opened))];

    /// The steps changed: an answer, another item open.
    public event Action? StepsChanged;

    /// The keys line of the first run (D-616): the answers of the open step, or the one action of the
    /// last page, then the steps and the language.
    internal IReadOnlyList<KeyAction> Line
    {
        get
        {
            if (_opened is not { } item)
            {
                return [new(ChecklistKeys.Start(_officeWanted == true), Finish), new(InputMap.Pair(InputAction.Pick, Strings.KeysChecklistStep), () => StepBy(-1))];
            }

            var answers = AnswersOf(item);
            var line = ChecklistKeys.Line([.. answers.Select(answer => answer.Pair)]);
            if (TypedField() is { } typed)
            {
                line = ChecklistKeys.InField(line, typed.Text.Length == 0);
            }

            return [.. line.Select(pair => new KeyAction(pair, RunOf(pair, answers)))];
        }
    }

    private Action RunOf(KeyPair pair, IReadOnlyList<KeyAction> answers) =>
        answers.FirstOrDefault(answer => answer.Pair.Key == pair.Key) is { } answer ? answer.Run
        : pair.Key == InputMap.Key(InputAction.Language) ? SwitchLanguage
        : () => StepBy(1);

    /// The field of the page somebody types in now, or null.
    private TextBox? TypedField() =>
        System.Windows.Input.Keyboard.FocusedElement is TextBox { IsReadOnly: false } box && IsAncestorOf(box) ? box : null;

    /// The keys line has to be drawn again: a field took or left the keyboard, or its text changed.
    public event Action? LineChanged;

    private void FollowFields()
    {
        AddHandler(System.Windows.Input.Keyboard.GotKeyboardFocusEvent, new System.Windows.Input.KeyboardFocusChangedEventHandler((_, _) => LineChanged?.Invoke()));
        AddHandler(System.Windows.Input.Keyboard.LostKeyboardFocusEvent, new System.Windows.Input.KeyboardFocusChangedEventHandler((_, _) => LineChanged?.Invoke()));
        AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => LineChanged?.Invoke()));
    }

    /// ↑ or ↓, also from a field, which has one line: the item before or after. Down from the install waits
    /// for Claude Code, as every step after it needs it (D-421).
    public bool StepKey(System.Windows.Input.KeyEventArgs e)
    {
        if (!_steps || System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.None)
        {
            return false;
        }

        var way = InputKeys.Step(e.Key);
        if (way == 0)
        {
            return false;
        }

        StepBy(way);
        return true;
    }

    /// The item before or after the open one; past the last, the first still without an answer.
    public void StepBy(int way)
    {
        if (way > 0 && _opened == ChecklistItem.Install && !_claudeInstalled)
        {
            return;
        }

        var at = _rows.FindIndex(row => row.Item == _opened);
        var next = Step(at, way) ?? (way > 0 ? WizardChecklist.NextToOpen(Facts()) : null);
        if (next is not null || way > 0)
        {
            Open(next);
        }
    }

    /// The next or the previous item that can be opened, from the one at this index; from the
    /// page with every answer, back goes to the last item.
    private ChecklistItem? Step(int at, int way)
    {
        var from = at < 0 ? (way < 0 ? _rows.Count : -1) : at;
        for (var next = from + way; next >= 0 && next < _rows.Count; next += way)
        {
            if (_rows[next].State is not ItemState.Locked)
            {
                return _rows[next].Item;
            }
        }

        return null;
    }

    private string StatusOf(ChecklistItem item, ItemState state)
    {
        if (state is ItemState.Locked)
        {
            return item switch
            {
                ChecklistItem.FirstAccount => Strings.StateAfterInstall,
                ChecklistItem.ProjectFolders => Strings.StateAfterSecond,
                _ => Strings.StateAfterSignIn,
            };
        }

        if (state is ItemState.Skipped)
        {
            // "Don't send" is an answer, not a postponement, so this item says so plainly.
            return item switch
            {
                ChecklistItem.Privacy => Strings.StatsStateOff,
                ChecklistItem.Office => Strings.StateNotNow,
                _ => Strings.StateLater,
            };
        }

        return item switch
        {
            ChecklistItem.Install => state is ItemState.Done ? Strings.StateInstalled : Strings.StateWaiting,
            ChecklistItem.FirstAccount => state is ItemState.Done ? Strings.StateConnected : Strings.StateSignInNeeded,
            ChecklistItem.SecondEnvironment => state is ItemState.Done ? SecondNameText() : "",
            ChecklistItem.Access => state is ItemState.Done ? Strings.StateAdded : "",
            ChecklistItem.Commands => state is ItemState.Done ? string.Join(" · ", CommandsInUse()) : "",
            ChecklistItem.ProjectFolders => _projectFolders.Count > 0
                ? string.Format(Strings.StateBound, _projectFolders.Count)
                : Strings.StateOptional,
            ChecklistItem.MeetAiko => state is ItemState.Done ? Strings.StateOn : Strings.StateOptional,
            ChecklistItem.Office => state is ItemState.Done ? Strings.StateOfficeOn : "",
            ChecklistItem.Privacy => state is ItemState.Done ? Strings.StatsStateOn : Strings.StatsStateUnset,
            ChecklistItem.Place => Island ? Strings.StateIsland : Strings.StateTray,
            _ => "",
        };
    }

    private void OnRowClicked(ChecklistRow row)
    {
        // One step at a time has no headers to fold: the dots and the buttons move between steps.
        if (!_steps)
        {
            Open(row.IsOpen ? null : row.Item);
        }
    }

    /// One item open at a time, so the window stays the size of what is being done.
    private void Open(ChecklistItem? item)
    {
        // A field of the item that closes lets the keyboard go, or it would keep the keys unseen.
        if (_steps && item != _opened && TypedField() is not null)
        {
            InputKeys.LeaveField(this);
        }

        // A wait belongs to the item it was started on: another item stops it.
        var another = item != _opened;
        if (another)
        {
            Wait(null);
            _copyWord = Strings.InstallCopy;
        }

        var passedFolders = another && PassFolders();
        _opened = item;
        foreach (var row in _rows)
        {
            row.IsOpen = row.Item == item;
        }

        var seesPlace = item == ChecklistItem.Place && !_placeSeen;
        _placeSeen |= seesPlace;
        if (passedFolders || seesPlace)
        {
            Refresh();
        }

        ShowSteps();
        if (another && IsLoaded)
        {
            Arrive(item);
        }

        WaitForInstall();
    }

    /// The person goes on from the folders: the step has its answer, even with no folder bound.
    private bool PassFolders()
    {
        if (_opened != ChecklistItem.ProjectFolders || _foldersVisited)
        {
            return false;
        }

        _foldersVisited = true;
        return true;
    }

    /// Another step came by the hand of the person: its head is typed, the mass of the last page opens
    /// from its edge, and Aiko looks up. A page made anew, as in another language, is not a new step.
    private void Arrive(ChecklistItem? item)
    {
        if (item == ChecklistItem.MeetAiko)
        {
            _meetFace.Change();
        }

        if (!_steps)
        {
            return;
        }

        if (item is null)
        {
            // The mass opens by its width, so it needs its place first.
            UpdateLayout();
            Spice.Cut(_allSet);
            return;
        }

        _rows.First(row => row.Item == item).TypeHead();
    }

    /// The height the window has for the page; the window sets it.
    internal double Room
    {
        get => _room;
        set
        {
            _room = value;
            FitMass();
        }
    }

    private double _room = double.PositiveInfinity;

    /// The mass has its full height when the whole last page fits with it. In a lower window it is only
    /// as high as its words, and the one action of the page stays in sight.
    private void FitMass()
    {
        if (_allSet.ActualHeight > 0)
        {
            var rest = DonePage.ActualHeight - _allSet.ActualHeight;
            _allSet.Height = rest + Mass.FullHeight <= _room ? Mass.FullHeight : double.NaN;
        }
    }

    /// While the install item is open and Claude Code is not found, the page looks for it.
    private void WaitForInstall()
    {
        if (_opened == ChecklistItem.Install && !_claudeInstalled && _waiter is null)
        {
            Wait(Waiter.ForClaude(() =>
            {
                _claudeInstalled = true;
                MoveOn();
            }));
        }
    }

    /// After an item gets its answer, the next open one unfolds by itself.
    /// Somebody who is set up answers one question in the settings, such as the Office after an
    /// update. The first run writes nothing before its last page.
    private bool KeepsAnswers => !_steps && _existing.HasEnvironments;

    /// An answer in the settings is written at once. «Готово» stands at the foot of the page, out of
    /// sight: in the sandbox of 12.12 the yes to the Office was lost with Esc. A second environment
    /// still waiting for its account is not written before «Готово».
    private void Answered()
    {
        if (KeepsAnswers && (_secondFolder is null || _secondSignedIn))
        {
            Save();
            _existing = SettingsStore.LoadEnvironments();
            AnswerSaved?.Invoke();
        }

        MoveOn();
    }

    /// An answer was written in the settings.
    public event Action? AnswerSaved;

    /// The Office was accepted in the settings and is there to open.
    public event Action? OfficeAccepted;

    private void MoveOn()
    {
        PassFolders();
        GatherFacts();
        Refresh();
        Open(WizardChecklist.NextToOpen(Facts()));
    }

    private void Wait(Waiter? waiter)
    {
        _waiter?.Dispose();
        _waiter = waiter;
    }

    // ---- install ----

    /// A PowerShell window of its own with the command, so the person sees it run and what it says.
    private void RunInstall()
    {
        try
        {
            Process.Start(new ProcessStartInfo("powershell.exe", $"-NoExit -NoProfile -Command \"{InstallCommandText}\"") { UseShellExecute = true });
            Log.Write("checklist: opened PowerShell to install Claude Code");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Log.Write("checklist: PowerShell did not open");
        }
    }

    private static void OpenInstallPage() =>
        Process.Start(new ProcessStartInfo(InstallPage) { UseShellExecute = true });

    private void CopyInstall()
    {
        // The verb of the pair answers: «скопировано», or that it did not work (D-609).
        _copyWord = Copying.Text(InstallCommandText) ? Strings.Copied : Strings.CopyFailed;
        ShowPairs();
        StepsChanged?.Invoke();
    }

    // ---- environment 1 ----

    private void SignInFirst()
    {
        // A Claude Code that did not open is said under the button, never left in silence.
        var opened = ClaudeLauncher.Open(FirstFolder, Home);
        FirstWaiting.Text = opened ? Strings.LoginHow : Strings.ClaudeDidNotOpen;
        FirstWaiting.Visibility = Visibility.Visible;
        if (!opened)
        {
            return;
        }

        Wait(Waiter.ForSignIn(FirstFolder, () =>
        {
            FirstWaiting.Visibility = Visibility.Collapsed;
            MoveOn();
        }));
    }

    // ---- environment 2 ----

    private void FillCandidates()
    {
        var folders = ClaudeFolders.Find()
            .Where(f => !ClaudeConfigFolder.IsDefault(f.FullPath, Home) && f.HasCredentials)
            .OrderByDescending(f => f.LastUsed ?? DateTimeOffset.MinValue)
            .ToList();

        SecondLead.Text = folders.Count > 0 ? Strings.Env2LeadFound : Strings.Env2LeadNew;
        Candidates.Children.Clear();

        foreach (var folder in folders)
        {
            var account = ClaudeAccounts.Read(folder.FullPath);
            var facts = new List<string> { folder.FolderName };
            if (account.PlanLabel.Length > 0)
            {
                facts.Add(account.PlanLabel);
            }

            if (folder.LastUsed is { } used && DateTimeOffset.UtcNow - used > EnvironmentScan.RecentlyUsed)
            {
                facts.Add(string.Format(Strings.LastSession, DateWords.DayMonth(used.LocalDateTime)));
            }

            var path = folder.FullPath;
            var chosen = !_creating && _secondFolder is not null && RealClaude.SameFolder(_secondFolder, path);
            Candidates.Children.Add(ChoiceLine(EnvironmentScan.SuggestName(folder.FolderName, Strings.EnvironmentPlainName), string.Join(" · ", facts), chosen, () =>
            {
                _creating = false;
                ChooseSecond(path, EnvironmentScan.SuggestName(Path.GetFileName(path), Strings.EnvironmentPlainName));
                MoveOn();
            }));
        }

        Candidates.Children.Add(ChoiceLine(Strings.CreateNew, null, _creating, CreateChosen));

        UpdateNewFolderNote();
    }

    private void CreateChosen()
    {
        _creating = true;
        FillCandidates();
        CreatePanel.IsOpen = true;
        ShowPairs();
        StepsChanged?.Invoke();
        NewName.Focus();
    }

    private void OnNewNameChanged(object sender, TextChangedEventArgs e) => UpdateNewFolderNote();

    /// The folder name is shown while typing, so nobody is surprised by .claude-osnovnaya later.
    private void UpdateNewFolderNote()
    {
        var name = NewName.Text.Trim();
        NewNameHint.Visibility = name.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        NewFolderNote.Text = name.Length == 0
            ? ""
            : string.Format(Strings.FolderIs, Path.GetFileName(ClaudeInstall.NewConfigFolder(ThisComputer.Platform, name, Home, Directory.Exists)));
    }

    private void ChooseSecond(string folder, string name)
    {
        _secondFolder = folder;
        _secondSkipped = false;
        CreatePanel.IsOpen = false;
        _secondSignedIn = File.Exists(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, folder));
        SecondName.Text = _existing.Environments.FirstOrDefault(e => e.Holds(folder))?.Name ?? name;
        SecondNamePanel.Visibility = Visibility.Visible;
    }

    private void CreateSecond()
    {
        var name = NewName.Text.Trim();
        if (name.Length == 0)
        {
            NewName.Focus();
            return;
        }

        var folder = ClaudeInstall.NewConfigFolder(ThisComputer.Platform, name, Home, Directory.Exists);
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Write($"wizard: could not create {Path.GetFileName(folder)} ({error.GetType().Name})");
            SecondWaiting.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.FolderNotMade, Path.GetFileName(folder));
            SecondWaiting.Visibility = Visibility.Visible;
            return;
        }

        ChooseSecond(folder, name);
        var opened = ClaudeLauncher.Open(folder, Home);
        SecondWaiting.Text = opened ? Strings.LoginHow : Strings.ClaudeDidNotOpen;
        SecondWaiting.Visibility = Visibility.Visible;
        if (!opened)
        {
            return;
        }

        Wait(Waiter.ForSignIn(folder, () =>
        {
            SecondWaiting.Visibility = Visibility.Collapsed;
            MoveOn();
        }));
        Refresh();
    }

    private void SecondLater()
    {
        _secondSkipped = true;
        _secondFolder = null;
        SecondNamePanel.Visibility = Visibility.Collapsed;
        MoveOn();
    }

    private string SecondNameText() => string.IsNullOrWhiteSpace(SecondName.Text) ? "" : SecondName.Text.Trim();

    // ---- project folders ----

    private void FillProjectFolders()
    {
        var second = SecondNameText();
        FoldersLead.Text = string.Format(Strings.FoldersLead, second);
        BoundList.Children.Clear();

        foreach (var folder in _projectFolders.ToList())
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };

            // The Office folder is bound for good, as on the page of the environment (D-496): it
            // carries the chip «Офис» and no way to take it out.
            FrameworkElement end;
            if (Aiko.Core.Office.OfficeFolders.IsOffice(_existing, folder))
            {
                end = OfficeLook.Chip(Strings.Office);
                end.VerticalAlignment = VerticalAlignment.Center;
            }
            else
            {
                end = RowWord(Strings.Remove, () =>
                {
                    _projectFolders.Remove(folder);
                    Refresh();
                });
            }

            DockPanel.SetDock(end, Dock.Right);
            row.Children.Add(end);
            row.Children.Add(new TextBlock { Text = PageLines.ShortPath(folder), Style = (Style)FindResource("RowNote"), VerticalAlignment = VerticalAlignment.Center });
            BoundList.Children.Add(row);
        }

        NoBinds.Visibility = _projectFolders.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var commands = CommandsInUse();
        ExplicitWins.Text = commands.Count == 2 && second.Length > 0
            ? string.Format(Strings.ExplicitWins, commands[0], FirstNameText())
            : "";
    }

    private void AddProject()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Strings.PickProject };
        if (dialog.ShowDialog() != true || _projectFolders.Any(f => RealClaude.SameFolder(f, dialog.FolderName)))
        {
            return;
        }

        _projectFolders.Add(dialog.FolderName);
        Refresh();
    }

    // ---- access ----

    private void FillAccessPreview()
    {
        var bridge = BridgePath.Current();
        LinePreview.Text = bridge is null ? Strings.WizardBridgeNotFound : ClaudeSettingsFile.LineFor(bridge);
        FilesToChange.ItemsSource = ConfigFolders().Select(ClaudeSettingsFile.PathIn).Select(PageLines.ShortPath).ToList();
    }

    private void AccessAdd()
    {
        if (BridgePath.Current() is null)
        {
            AccessResult.Text = Strings.AccessNoBridge;
            AccessResult.Visibility = Visibility.Visible;
            return;
        }

        _accessGranted = true;
        Answered();
    }

    private void AccessLater()
    {
        _accessGranted = false;
        Answered();
    }

    // ---- commands ----

    private sealed class ToggleButtonHolder(System.Windows.Controls.Primitives.ToggleButton toggle)
    {
        public bool IsOn => toggle.IsChecked == true;

        public void TurnOff() => toggle.IsChecked = false;
    }

    private sealed class CommandField
    {
        public required TextBox Box { get; init; }
        public required TextBlock Note { get; init; }
        public string? Custom { get; set; }
    }

    /// One field per environment. The command follows the name until the person types their own,
    /// and "Use the name" hands it back to the name (D-166).
    private void FillCommandFields()
    {
        var names = new[] { FirstNameText(), SecondNameText() };
        var count = _secondFolder is null ? 1 : 2;

        while (CommandFields.Children.Count > count * 2)
        {
            CommandFields.Children.RemoveAt(CommandFields.Children.Count - 1);
            _commandFields.Remove(_commandFields.Count - 1);
        }

        for (var i = 0; i < count; i++)
        {
            if (!_commandFields.TryGetValue(i, out var field))
            {
                field = NewCommandField(i);
                _commandFields[i] = field;
            }

            var wanted = field.Custom ?? LaunchCommand.FromEnvironmentName(names[i]);
            if (field.Box.Text != wanted)
            {
                field.Box.Text = wanted;
            }

            ((TextBlock)((StackPanel)CommandFields.Children[i * 2]).Children[0]).Text = string.Format(Strings.CmdFor, names[i]);
        }

        CheckCommands();
    }

    private CommandField NewCommandField(int index)
    {
        var label = new TextBlock { Style = (Style)FindResource("SectionLabel"), Margin = new Thickness(0, 12, 0, 4) };
        var box = new TextBox { Style = (Style)FindResource("NameBox"), FontFamily = (System.Windows.Media.FontFamily)FindResource("Mono") };
        var header = new StackPanel();
        header.Children.Add(label);
        header.Children.Add(box);

        var note = new TextBlock { Style = (Style)FindResource("RowNote"), Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.None };
        var byName = RowWord(Strings.CmdByName, () =>
        {
            _commandFields[index].Custom = null;
            FillCommandFields();
        });
        byName.Margin = new Thickness(16, 4, 0, 0);
        byName.Visibility = Visibility.Collapsed;
        var footer = new DockPanel();
        DockPanel.SetDock(byName, Dock.Right);
        footer.Children.Add(byName);
        footer.Children.Add(note);

        CommandFields.Children.Add(header);
        CommandFields.Children.Add(footer);

        // An environment that is already set up brings its command along (D-180).
        var existing = index == 0 ? _existing.First(Home) : _existing.Second(Home);
        var field = new CommandField { Box = box, Note = note, Custom = EnvironmentEdits.StartingCommand(existing, CommandFolder.IsSetUp) };
        byName.Visibility = field.Custom is null ? Visibility.Collapsed : Visibility.Visible;
        box.TextChanged += (_, _) =>
        {
            var byNameText = LaunchCommand.FromEnvironmentName(index == 0 ? FirstNameText() : SecondNameText());
            field.Custom = box.Text == byNameText ? null : box.Text;
            byName.Visibility = field.Custom is null ? Visibility.Collapsed : Visibility.Visible;
            CheckCommands();
        };
        return field;
    }

    private void CheckCommands()
    {
        var allGood = true;
        foreach (var (index, field) in _commandFields)
        {
            var others = _commandFields.Where(f => f.Key != index).Select(f => f.Value.Box.Text);
            var problem = LaunchCommand.Check(field.Box.Text, others);
            allGood &= problem == CommandProblem.None;

            field.Note.Text = problem switch
            {
                CommandProblem.None => field.Custom is null ? Strings.CmdFollows : Strings.CmdOwn,
                CommandProblem.Empty => Strings.CmdEmpty,
                CommandProblem.TooLong => Strings.CmdTooLong,
                CommandProblem.BadCharacters => Strings.CmdBadCharacters,
                CommandProblem.Reserved => Strings.CmdReserved,
                _ => Strings.CmdTaken,
            };
            field.Note.Foreground = (System.Windows.Media.Brush)FindResource(problem == CommandProblem.None ? "Muted" : "Caution");
        }

        // Commands with a problem cannot be added: the pair waits, closed, until they are fixed.
        if (_commandsGood != allGood)
        {
            _commandsGood = allGood;
            ShowPairs();
            StepsChanged?.Invoke();
        }
    }

    private List<string> CommandsInUse() =>
        _commandFields.OrderBy(f => f.Key).Select(f => f.Value.Box.Text).Where(t => t.Length > 0).ToList();

    /// Found functions start ticked (D-167): left in place, they hide Aiko's commands.
    private void FillProfileFunctions()
    {
        ProfileFunctions.Children.Clear();
        _functions.Clear();

        // The same profile often sits in several files: PowerShell 7 loads profile.ps1 and
        // Microsoft.PowerShell_profile.ps1 both, and Windows PowerShell has its own. One switch per
        // function name, and it acts on every file the function is in.
        var byName = PowerShellProfiles.FindSwitchers()
            .SelectMany(profile => profile.Functions.Select(function => (profile, function)))
            .GroupBy(found => found.function.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var group in byName)
        {
            var toggle = new System.Windows.Controls.Primitives.ToggleButton { Style = (Style)FindResource("Switch"), IsChecked = true };
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = string.Format(Strings.FnRemove, group.Key), Style = (Style)FindResource("RowName") });
            Grid.SetColumn(toggle, 1);
            row.Children.Add(toggle);
            ProfileFunctions.Children.Add(row);

            var holder = new ToggleButtonHolder(toggle);
            foreach (var (profile, function) in group)
            {
                _functions.Add((profile, function, holder));
            }
        }

        ProfilePanel.Visibility = _functions.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CommandsAdd()
    {
        _commandsWanted = true;
        Answered();
    }

    private void CommandsLater()
    {
        _commandsWanted = false;
        Answered();
    }

    // ---- meet Aiko ----

    private void MeetTurnOn()
    {
        _personaWanted = true;
        _personaSecond = _meetWhere.Visibility == Visibility.Visible && _meetWhere.Chosen == 1;
        _meetFace.Change();
        Answered();
    }

    private void MeetLater()
    {
        _personaWanted = false;
        Answered();
    }

    // ---- the Office ----

    private void OfficeYes()
    {
        _officeWanted = true;
        Answered();

        // In the settings the yes shows what it was said to, once nothing else is asked.
        if (KeepsAnswers && WizardChecklist.NextToOpen(Facts()) is null)
        {
            OfficeAccepted?.Invoke();
        }
    }

    private void OfficeNotNow()
    {
        _officeWanted = false;
        Answered();
    }

    /// The Office folders «Вести план в Офисе» makes: the one an environment has, or its default.
    private IEnumerable<string> OfficeFoldersToBe() =>
        BuildEnvironments().Select(e => PageLines.PathInText(e.OfficeFolder ?? e.OfficeParked ?? Aiko.Core.Office.OfficeFolders.Default(ThisComputer.Platform, Home, e)));


    // ---- statistics ----

    private void StatsAccept()
    {
        _statsWanted = true;
        Answered();
    }

    private void StatsDecline()
    {
        _statsWanted = false;
        Answered();
    }

    // ---- names and place ----

    private void OnNamesChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
        {
            Refresh();
        }
    }

    private void OnRestChanged(object sender, RoutedEventArgs e)
    {
        if (IsLoaded)
        {
            Refresh();
        }
    }

    private string FirstNameText() =>
        string.IsNullOrWhiteSpace(FirstName.Text) ? Strings.EnvironmentPlainName : FirstName.Text.Trim();

    private IEnumerable<string> ConfigFolders() =>
        _secondFolder is null ? [FirstFolder] : [FirstFolder, _secondFolder];

    // ---- finish ----

    private void Finish()
    {
        if (!WizardChecklist.CanFinish(Facts()))
        {
            return;
        }

        var (settings, problems, commands) = Save();
        Log.Write($"checklist finished: {settings.Environments.Count} environments, access={_accessGranted}, commands={_commandsWanted}, bound={_projectFolders.Count}, persona={_personaWanted}, office={_officeWanted}, stats={_statsWanted}");
        Close();
        Finished?.Invoke(DoneNote(problems, commands));
    }

    /// Writes the answers given so far; a question with no answer changes nothing.
    private (EnvironmentSettings Settings, List<PatchProblem> Problems, string? Commands) Save()
    {
        var built = BuildSettings();
        var settings = SettingsStore.SaveEnvironments(_officeWanted is { } office && office != built.OfficeWanted
            ? Aiko.Core.Office.OfficeConsent.Answer(built, office, ThisComputer.Platform, Home)
            : built);

        var problems = ApplyAccess(settings);
        var commands = ApplyCommands(settings);
        ApplyPlace();

        // Installs the persona plugin when it was turned on here. With the persona off everywhere it
        // only reads a few files.
        PluginSync.Request("checklist finished");
        return (settings, problems, commands);
    }

    /// One short paragraph for the environment page that opens after Finish.
    private string DoneNote(List<PatchProblem> problems, string? commands)
    {
        var parts = new List<string> { Strings.SetupDone };
        if (commands is not null)
        {
            parts.Add(string.Format(Strings.DoneCommands, commands));
        }

        parts.Add(problems.Count > 0
            ? string.Join(" ", problems.Distinct().Select(ClaudeSettingsFile.Words))
            : _accessGranted == true ? Strings.WizardDoneFirstNumbers : Strings.WizardDoneNoAccess);

        return string.Join(" ", parts);
    }

    private EnvironmentSettings BuildSettings()
    {
        var environments = BuildEnvironments();

        // A default that was written down stays written down, under its current name.
        var defaultName = RestToSecond.IsChecked == true && environments.Count > 1 ? environments[1].Name
            : _existing.DefaultEnvironment is null ? null
            : environments[0].Name;
        // The ring keeps the environment the person put there, when it is still in the list.
        var ring = environments.Any(e => e.Name == _existing.RingEnvironment) ? _existing.RingEnvironment : environments[0].Name;
        return new EnvironmentSettings(environments)
        {
            RingEnvironment = ring,
            DefaultEnvironment = defaultName,
            OfficeWanted = _existing.OfficeWanted,
        };
    }

    /// The environments as the answers make them.
    private List<AikoEnvironment> BuildEnvironments()
    {
        AikoEnvironment Keep(string name, string folder, int index, IReadOnlyList<string> projects) => EnvironmentEdits.FromSetup(
            _existing.Environments.FirstOrDefault(e => e.Holds(folder)),
            name,
            folder,
            _commandFields.TryGetValue(index, out var field) ? field.Custom : null,
            projects,
            _personaWanted == true && index == PersonaIndex);

        // The wizard only edits the folders of environment 2. Those of environment 1 stay as they were:
        // a live run lost the personal projects binding here.
        var firstFolders = _existing.First(Home)?.ProjectFolders ?? [];
        var environments = new List<AikoEnvironment> { Keep(FirstNameText(), FirstFolder, 0, firstFolders) };
        if (_secondFolder is not null)
        {
            environments.Add(Keep(SecondNameText(), _secondFolder, 1, _projectFolders.ToList()));
        }

        return environments;
    }

    private List<PatchProblem> ApplyAccess(EnvironmentSettings settings) =>
        _accessGranted == true ? EnvironmentSetup.ApplyAccess(settings) : [];

    private string? ApplyCommands(EnvironmentSettings settings) =>
        _commandsWanted == true
            ? EnvironmentSetup.ApplyCommands(settings, _functions.Where(f => f.Toggle.IsOn).Select(f => (f.Profile.Path, f.Function)))
            : null;

    private void ApplyPlace()
    {
        var runAtStartup = RunAtStartup.IsChecked == true;
        Startup.Set(runAtStartup);

        SettingsStore.Change(settings => settings with
        {
            Place = Island ? AikoPlace.Island : AikoPlace.Tray,
            RunAtStartup = runAtStartup,
            CheckUpdates = CheckUpdates.IsChecked == true,
            SendStats = _statsWanted == true,
            // The question was put, whichever way it was answered. Leaving it unanswered is not
            // possible: the wizard does not finish until the item has a state.
            PrivacyAsked = _statsWanted is not null,
            MeetAikoShown = true,

            // "Meet Aiko" says what the memory does, so whoever finishes the checklist has read it.
            MemoryShown = true,
        });
    }

    /// The environment "Meet Aiko" turns the persona on in: 0 or 1.
    private int PersonaIndex => _personaSecond ? 1 : 0;

    /// What Finish is about to change outside Aiko, one line each, from the answers given (D-421).
    private void FillSummary()
    {
        var lines = new List<string>();
        var names = _secondFolder is null ? FirstNameText() : $"{FirstNameText()}, {SecondNameText()}";
        if (_accessGranted == true)
        {
            lines.Add(string.Format(Strings.WizardSummaryAccess, names));
        }

        if (_commandsWanted == true && CommandsInUse() is { Count: > 0 } commands)
        {
            lines.Add(string.Format(Strings.WizardSummaryCommands, string.Join(", ", commands)));
        }

        if (_secondFolder is not null && _projectFolders.Count > 0)
        {
            lines.Add(string.Format(Strings.WizardSummaryFolders, _projectFolders.Count, SecondNameText()));
        }

        // An Office that is already on is not news.
        if (_officeWanted == true && _existing.OfficeWanted != true)
        {
            lines.Add(string.Format(Strings.WizardSummaryOffice, _secondFolder is null ? FirstNameText() : $"{FirstNameText()}, {SecondNameText()}"));
        }

        // A persona that is already on somewhere is not news.
        if (_personaWanted == true && !_existing.Environments.Any(e => e.Persona))
        {
            lines.Add(string.Format(Strings.WizardSummaryPersona, _personaSecond ? SecondNameText() : FirstNameText()));
        }

        SummaryLines.Children.Clear();
        for (var at = 0; at < lines.Count; at++)
        {
            SummaryLines.Children.Add(new TextBlock
            {
                Text = "· " + lines[at] + (at == lines.Count - 1 ? "." : ";"),
                Style = (Style)FindResource("RowNote"),
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.None,
                Margin = new Thickness(0, 0, 0, 2),
            });
        }

        Summary.Visibility = lines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---- the pairs ----

    /// Where Aiko lives, as the place the person chose: the island or the tray.
    private bool Island => _placeChoice.Chosen == 1;

    /// The two choices in brackets, put at their blocks once.
    private void PlaceChoices()
    {
        PlaceChoice.Content = _placeChoice;
        MeetWhere.Content = _meetWhere;
        _placeChoice.Picked += _ =>
        {
            if (IsLoaded)
            {
                Refresh();
            }
        };
        _meetWhere.Picked += _ =>
        {
            Refresh();
            _meetFace.Change();
        };
    }

    /// The answers of an item as they stand now, the main one on Enter (D-616): the keys line of the
    /// first run and the blocks of the settings draw the same ones.
    private IReadOnlyList<KeyAction> AnswersOf(ChecklistItem item) => item switch
    {
        ChecklistItem.Install when !_claudeInstalled =>
        [
            new(ChecklistKeys.Answer(Strings.InstallRun), RunInstall),
            new(ChecklistKeys.CopyCommand with { Verb = ChecklistKeys.Verb(_copyWord) }, CopyInstall),
            new(ChecklistKeys.InstallPage, OpenInstallPage),
        ],
        ChecklistItem.FirstAccount when !_firstSignedIn => [new(ChecklistKeys.Answer(Strings.SignIn), SignInFirst)],
        ChecklistItem.SecondEnvironment when !(_secondFolder is not null && _secondSignedIn) =>
        [
            // With the caret in an empty name Enter has nothing to create, and the line says so.
            _creating ? new(ChecklistKeys.Answer(Strings.CreateSignIn) with { Tone = _steps && NewName.IsKeyboardFocused && NewName.Text.Trim().Length == 0 ? KeyTone.Closed : KeyTone.Normal }, CreateSecond) : new(ChecklistKeys.Answer(Strings.CreateNew), CreateChosen),
            new(ChecklistKeys.NotNow(Strings.Later), SecondLater),
        ],
        ChecklistItem.Access => [new(ChecklistKeys.Answer(Strings.AccessAdd), AccessAdd), new(ChecklistKeys.NotNow(Strings.NotNow), AccessLater)],
        ChecklistItem.Commands =>
        [
            new(ChecklistKeys.Answer(Strings.PathAdd) with { Tone = _commandsGood ? KeyTone.Normal : KeyTone.Closed }, CommandsAdd),
            new(ChecklistKeys.NotNow(Strings.NoCommands), CommandsLater),
        ],
        ChecklistItem.ProjectFolders => [new(ChecklistKeys.AddFolder, AddProject)],
        ChecklistItem.MeetAiko =>
        [
            new(ChecklistKeys.Answer(string.Format(Strings.MeetAikoTurnOn, _meetWhere.Chosen == 1 ? SecondNameText() : FirstNameText())), MeetTurnOn),
            new(ChecklistKeys.NotNow(Strings.Later), MeetLater),
        ],
        ChecklistItem.Office => [new(ChecklistKeys.Answer(Strings.OfficeStepYes), OfficeYes), new(ChecklistKeys.NotNow(Strings.OfficeStepNotNow), OfficeNotNow)],
        ChecklistItem.Privacy => [new(ChecklistKeys.Answer(Strings.StatsAccept), StatsAccept), new(ChecklistKeys.NotNow(Strings.StatsDecline), StatsDecline)],
        _ => [],
    };

    /// The pairs at the right of the blocks, in the settings. On the first run the blocks have none:
    /// one place for the actions, the line at the bottom, as on every screen.
    private void ShowPairs()
    {
        if (_steps)
        {
            return;
        }

        void Put(ContentControl host, IEnumerable<KeyAction> answers) =>
            host.Content = PageLines.Pairs([.. answers.Select(answer => Keys.Pair(answer.Pair, answer.Run))]);

        Put(InstallPairs, AnswersOf(ChecklistItem.Install));
        Put(FirstPairs, AnswersOf(ChecklistItem.FirstAccount));

        // «Create and sign in» stands at the name of the new environment, «later» at its own words.
        var second = AnswersOf(ChecklistItem.SecondEnvironment);
        Put(CreatePairs, _creating ? second.Take(1) : []);
        Put(SecondPairs, second.Skip(1));
        Put(AccessPairs, AnswersOf(ChecklistItem.Access));
        Put(CommandsPairs, AnswersOf(ChecklistItem.Commands));
        Put(FoldersPairs, AnswersOf(ChecklistItem.ProjectFolders));
        Put(MeetPairs, AnswersOf(ChecklistItem.MeetAiko));
        Put(OfficePairs, AnswersOf(ChecklistItem.Office));
        Put(PrivacyPairs, AnswersOf(ChecklistItem.Privacy));
        Put(FinishPairs, [new(ChecklistKeys.Answer(Strings.Finish) with { Tone = KeyTone.Ready }, Finish)]);
    }

    /// «Познакомься с Aiko»: the environment where she speaks, [first] second once the second is
    /// signed in, and Enter turns her on there.
    private void MeetChoice(bool secondSignedIn)
    {
        _meetWhere.Words = [FirstNameText(), SecondNameText()];
        _meetWhere.Show(secondSignedIn ? Math.Max(0, _meetWhere.Chosen) : 0);
        _meetWhere.Visibility = secondSignedIn ? Visibility.Visible : Visibility.Collapsed;
    }

    /// An action inside one line, as taking a folder off the list: a quiet word that lights under
    /// the mouse, as a word of a bracket choice. The answers of the item are the pairs at its block.
    private static TextBlock RowWord(string words, Action run)
    {
        var text = Widgets.Text(ChecklistKeys.Verb(words), "TextSmall", "Muted", FontWeights.Normal);
        text.VerticalAlignment = VerticalAlignment.Center;
        text.Cursor = System.Windows.Input.Cursors.Hand;
        text.Background = System.Windows.Media.Brushes.Transparent;
        Widgets.FadeOnHover(text, "Muted", "Ink");
        text.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            run();
        };
        return text;
    }

    /// A line of a list to choose from, as the second environment: the chosen one in brackets, a
    /// quiet line of facts under it.
    private FrameworkElement ChoiceLine(string name, string? facts, bool chosen, Action pick)
    {
        var lines = new StackPanel();
        var head = BracketChoice.Option(name, chosen);
        lines.Children.Add(head);
        if (!string.IsNullOrEmpty(facts))
        {
            var under = Widgets.Text(facts, "TextTiny", "QuietText", FontWeights.Normal);
            under.Margin = new Thickness(chosen ? 8 : 0, 2, 0, 0);
            under.TextWrapping = TextWrapping.Wrap;
            lines.Children.Add(under);
        }

        var line = new Border { Background = System.Windows.Media.Brushes.Transparent, Padding = new Thickness(0, 4, 0, 4), Child = lines, Cursor = chosen ? null : System.Windows.Input.Cursors.Hand };
        if (!chosen)
        {
            Hover.On(line);
            line.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                pick();
            };
        }

        return line;
    }

}
