using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

public partial class SettingsPanel : UserControl
{
    public const string GeneralPageKey = "general";
    public const string PersonalityPageKey = "personality";
    public const string PrivacyPageKey = "privacy";
    public const string TerminalPageKey = "terminal";
    public const string ChecklistPageKey = "setup";
    private const string EnvironmentPagePrefix = "env:";

    private static string Home => ThisComputer.Home;

    private readonly EnvironmentsEditor _editor = new();
    private readonly Dictionary<string, string> _plans = new(StringComparer.OrdinalIgnoreCase);
    private readonly KeysLine _keysLine = new();
    private string _page;

    /// The keys of the page open now, when it has any (D-558).
    private PageKeys? _pageKeys;

    /// The checklist keeps its answers while the person looks at other pages, until Finish or until
    /// the window closes.
    private ChecklistPage? _checklist;
    private bool _buildingNav;

    public SettingsPanel() : this(null)
    {
    }

    /// The page to open: "general", "personality", "terminal", "privacy", "setup" or "env:" and an account folder. Null opens the
    /// first environment, or the checklist when nothing is set up yet. In the window the panel stands
    /// on the place of the list and the terminal (D-374) instead of in a window of its own.
    public SettingsPanel(string? page, bool firstRun = false)
        : this(page, firstRun, null)
    {
    }

    /// answers: the first run goes on in another language with what was answered so far (D-616).
    internal SettingsPanel(string? page, bool firstRun, ChecklistAnswers? answers)
    {
        InitializeComponent();

        _answers = answers;
        _firstRun = firstRun;
        FitInWindow();
        AddKeysLine();

        VersionLine.Text = $"Aiko {AppVersion.WithCommit()}";
        IconsCredit.Text = Strings.IconsCredit;

        _editor.Changed += OnEnvironmentsChanged;
        _page = page ?? EnvironmentPage(0) ?? ChecklistPageKey;
        // The page first: opening the checklist adds its item to the menu.
        ShowPage(_page, animate: false);
        BuildNav();
    }

    private readonly ChecklistAnswers? _answers;

    /// The first run goes on in another language: the window makes the panel again with the answers.
    internal event Action<ChecklistAnswers>? LanguagePicked;

    public event Action? QuitRequested;

    /// «Esc close settings» clicked in the keys line: the window goes back to the sessions.
    public event Action? CloseRequested;

    /// What the window does before a step that stops every session: it asks while programs run
    /// and runs the step after a yes (D-351). With no window of sessions the step runs at once.
    public Action<StopReason, Action> AskBeforeStopping { get; set; } = (_, step) => step();

    /// The same before an environment goes: only its own sessions are asked about.
    public Action<string, Action> AskBeforeRemovingEnvironment { get; set; } = (_, step) => step();

    /// Raised when the window has to come back in another language.
    public event Action? ReopenRequested;

    /// Raised after any change, so the tray, the island and direct mode follow it at once.
    public event Action? SettingsChanged;

    public string CurrentPage => _page;

    /// The key of the n-th environment's page: environment 1 is always the one in .claude.
    public string? EnvironmentPage(int index) =>
        Ordered(_editor.Current).ElementAtOrDefault(index) is { } environment
            ? EnvironmentPagePrefix + environment.ConfigDirectories[0]
            : null;

    /// Applies a name or a command still being typed, and stops the checklist waiting for anything.
    /// Called when the window closes.
    public void Leave()
    {
        LeaveCurrentPage();
        _checklist?.Close();
    }

    /// Opens the checklist page, at one item when asked. Answers already given stay.
    public void OpenChecklist(ChecklistItem? item = null)
    {
        if (_checklist is null)
        {
            _checklist = NewChecklist(item);
        }
        else if (item is { } open)
        {
            _checklist.OpenItem(open);
        }

        Navigate(ChecklistPageKey);
    }

    /// Another page asked for while the panel is open, from the tray menu or the editor.
    public void Open(string page) => Navigate(page);

    internal static IEnumerable<AikoEnvironment> Ordered(EnvironmentSettings settings)
    {
        var first = settings.First(Home);
        return first is null
            ? settings.Environments
            : settings.Environments.Where(e => e != first).Prepend(first);
    }

    /// Where the icon credit leads: the page of the icon set (D-504).
    private const string IconsPage = "https://www.flaticon.com/uicons";

    private void OnIconsCredit(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(IconsPage) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // No browser to open the page with: the credit stays readable as text.
        }
    }

    // ---- the frame ----

    /// The width of the page column in the window with its margins: a column wider than this makes
    /// lines too long to read (D-391); the blocks of a page are 620 wide (D-558).
    private const double PageWidth = 668;

    /// The first run in the terminal window (D-394): the checklist alone, one step at a time in a
    /// column in the middle, with no menu. Finish hands the window over to the terminal.
    private readonly bool _firstRun;

    /// The first run is done: the environments are written, and the terminal can take the window.
    /// Finish of the first run, with the note of the checklist: "" when all went well.
    public event Action<string>? FirstRunFinished;

    /// The Office was accepted in the checklist of the settings: the window opens it.
    public event Action? OfficeAccepted;

    public bool IsFirstRun => _firstRun;

    /// The panel fills the place under the title bar of the terminal window. The page keeps a
    /// readable column on the left; the first run has one column in the middle and no menu.
    private void FitInWindow()
    {
        // The first run has the steps of the checklist in the place of the menu (AIKO-664).
        if (_firstRun)
        {
            VersionLine.Visibility = Visibility.Collapsed;
            IconsCredit.Visibility = Visibility.Collapsed;
            PageScroll.SizeChanged += (_, _) => GiveRoom(_checklist);
        }

        PageScroll.Content = null;
        var column = new Grid();
        column.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = PageWidth });
        column.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        column.Children.Add(PageHost);
        PageScroll.Content = column;
    }

    // ---- the keys ----

    /// The keys line under the menu and the page.
    private void AddKeysLine()
    {
        Grid.SetRow(_keysLine, 1);
        Grid.SetColumnSpan(_keysLine, 2);
        Body.Children.Add(_keysLine);
    }

    /// A key went down in the window: the page takes its own keys, and Enter and Esc while it asks.
    /// On the first run ↑↓ step through the checklist. In a field the line has only the keys that act
    /// there (ChecklistKeys.InField), so the letters go into the field.
    public bool KeyDownInWindow(System.Windows.Input.KeyEventArgs e) =>
        _firstRun && PageHost.Content is ChecklistPage checklist
            ? checklist.StepKey(e) || (!e.IsRepeat && _keysLine.Press(e))
            : _pageKeys?.KeyDown(e) == true;

    public bool KeyUpInWindow(System.Windows.Input.KeyEventArgs e) => _pageKeys?.KeyUp(e) == true;

    /// The keys of a page that came: the line follows its questions.
    private void UseKeys(PageKeys? keys)
    {
        if (_pageKeys is not null)
        {
            _pageKeys.Cancel();
            _pageKeys.Changed -= ShowKeys;
        }

        _pageKeys = keys;
        if (keys is not null)
        {
            keys.Changed += ShowKeys;
        }

        ShowKeys();
    }

    /// «Esc close settings»; while a question is open, the held answer in red and «Esc cancel».
    private void ShowKeys()
    {
        // The first run has no settings to close: its line has the answers of the open step (D-616).
        if (_firstRun && PageHost.Content is ChecklistPage checklist)
        {
            _keysLine.Show(checklist.Line);
            return;
        }

        var asking = _pageKeys?.Asking;
        var pairs = SettingsKeys.Line(asking?.Verb, _pageKeys?.Stop is not null);
        if (asking is null && _pageKeys?.Stop is { } stop)
        {
            _keysLine.Show([new KeyAction(pairs[0], stop)]);
            return;
        }

        if (asking is null || _pageKeys is not { } keys)
        {
            _keysLine.Show([new KeyAction(pairs[0], () => CloseRequested?.Invoke())]);
            return;
        }

        _keysLine.Show([new KeyAction(pairs[0], keys.Press, keys.Release), new KeyAction(pairs[1], keys.Cancel)]);
    }

    // ---- the menu ----

    /// The room between the groups of the menu: an empty line (D-558).
    private const double GroupGap = 14;

    private void BuildNav()
    {
        _buildingNav = true;
        Nav.Children.Clear();
        if (_firstRun && _checklist is { } steps)
        {
            BuildSteps(steps);
            _buildingNav = false;
            return;
        }

        // The order of D-374: General, the environments, Terminal, Personality, Privacy.
        Nav.Children.Add(NavItem(GeneralPageKey, Strings.NavGeneral, null));

        // The three groups are told apart by room alone, with no label or line (D-404).
        Nav.Children.Add(new Border { Height = GroupGap });

        var settings = _editor.Current;

        foreach (var environment in Ordered(settings))
        {
            var folder = environment.ConfigDirectories[0];
            var plan = PlanOf(folder);
            var sub = plan.Length > 0 ? $"{plan} · {environment.Command}" : environment.Command;
            Nav.Children.Add(NavItem(EnvironmentPagePrefix + folder, environment.Name, sub));
        }

        if (_checklist is not null || !settings.HasEnvironments)
        {
            Nav.Children.Add(NavItem(ChecklistPageKey, Strings.ChecklistTitle, null));
        }
        else if (settings.Environments.Count < EnvironmentSettings.MaxEnvironments)
        {
            Nav.Children.Add(AddSecondSlot());
        }

        Nav.Children.Add(new Border { Height = GroupGap });

        var app = SettingsStore.Load();
        Nav.Children.Add(NavItem(TerminalPageKey, Strings.NavTerminal, app.VoiceInput ? Strings.NavVoiceOn : Strings.NavVoiceOff));

        if (settings.HasEnvironments)
        {
            var talking = settings.Environments.Count(e => e.Persona);
            Nav.Children.Add(NavItem(PersonalityPageKey, Strings.NavPersonality, talking > 0 ? string.Format(Strings.NavPersonaOn, talking) : Strings.NavPersonaOff));
        }

        var stats = app.SendStats;
        Nav.Children.Add(NavItem(PrivacyPageKey, Strings.NavPrivacy, stats ? Strings.NavPrivacyStatsOn : Strings.NavPrivacyStatsOff));

        _buildingNav = false;
    }

    /// The states of the steps as they were drawn last, and the step whose tick has to land.
    private readonly Dictionary<ChecklistItem, ItemState> _stepStates = [];
    private ChecklistItem? _landing;

    /// The steps of the first run in the place of the menu (AIKO-664): the sign of each item, its
    /// name and its answer quiet under it, the open one chosen. A locked item stands quiet with no
    /// sign until the item before it is done.
    private void BuildSteps(ChecklistPage checklist)
    {
        var steps = checklist.StepRows;
        foreach (var step in steps)
        {
            // The list is drawn more than once for one answer: a tick lands on the last drawing.
            if (step.State is ItemState.Done && _stepStates.TryGetValue(step.Item, out var before) && before is not ItemState.Done)
            {
                _landing = step.Item;
            }

            _stepStates[step.Item] = step.State;
            var sign = Aiko.Core.Series.ChecklistKeys.SignOf(step.State) is { } state ? SignMark.Create(state) : new TextBlock { Width = SignMark.ColumnWidth };
            sign.VerticalAlignment = VerticalAlignment.Top;
            sign.Margin = new Thickness(-4, 0, 6, 0);
            if (step.Item == _landing)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (_landing == step.Item && sign.IsLoaded)
                    {
                        _landing = null;
                        Spice.Snap(sign);
                    }
                }, System.Windows.Threading.DispatcherPriority.Loaded);
            }

            var words = new StackPanel();
            words.Children.Add(new TextBlock { Text = step.Title, TextTrimming = TextTrimming.CharacterEllipsis });
            if (step.Status.Length > 0)
            {
                words.Children.Add(new TextBlock
                {
                    Text = step.Status,
                    Style = (Style)FindResource("RowNote"),
                    FontSize = Tokens.Get<double>("TextSmall"),
                    Foreground = Tokens.Brush("QuietText"),
                    Margin = new Thickness(0, 1, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });
            }

            var item = new RadioButton
            {
                Style = (Style)FindResource("NavItem"),
                GroupName = "SettingsNav",
                IsChecked = step.Opened,
                IsEnabled = step.State is not ItemState.Locked,
                Content = new DockPanel { Children = { sign, words } },
                Margin = new Thickness(0, 0, 0, 2),
            };
            var open = step.Item;
            item.Checked += (_, _) =>
            {
                if (!_buildingNav)
                {
                    checklist.OpenItem(open);
                }
            };
            Nav.Children.Add(item);
            if (step.Opened)
            {
                // The list is drawn anew for each step: in a low window the open one is brought in sight.
                Dispatcher.BeginInvoke(() => item.BringIntoView(), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }
    }

    private RadioButton NavItem(string key, string title, string? sub)
    {
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis });
        if (sub is not null)
        {
            // The second line says quietly what is inside (D-558).
            content.Children.Add(new TextBlock
            {
                Text = sub,
                Style = (Style)FindResource("RowNote"),
                FontSize = Tokens.Get<double>("TextSmall"),
                Foreground = Tokens.Brush("QuietText"),
                Margin = new Thickness(0, 1, 0, 0),
            });
        }

        var item = new RadioButton
        {
            Style = (Style)FindResource("NavItem"),
            GroupName = "SettingsNav",
            IsChecked = key == _page,
            Content = content,
            Margin = new Thickness(0, 0, 0, 2),
        };
        item.Checked += (_, _) =>
        {
            if (!_buildingNav)
            {
                ShowPage(key, animate: true);
            }
        };

        return item;
    }

    /// The empty place of environment 2: a frame of Hairline around a plus and the words.
    private Button AddSecondSlot()
    {
        var face = new Grid();
        face.Children.Add(new PixelBorder
        {
            BorderBrush = Tokens.Brush("Hairline"),
            BorderThickness = new Thickness(Tokens.Get<double>("IconLine")),
        });

        var words = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 8, 10, 8) };
        var plus = Glyph.Draw("plus", GlyphSize.Small, "Muted");
        plus.Margin = new Thickness(0, 0, 8, 0);
        words.Children.Add(plus);
        words.Children.Add(new TextBlock
        {
            Text = Strings.AddSecondEnvironment,
            Style = (Style)FindResource("RowHint"),
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        face.Children.Add(words);

        var slot = new Button
        {
            Style = (Style)FindResource("GhostButton"),
            Height = double.NaN,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 4, 0, 0),
            Content = face,
        };
        slot.Click += (_, _) => OpenChecklist(ChecklistItem.SecondEnvironment);
        return slot;
    }

    private string PlanOf(string folder)
    {
        if (!_plans.TryGetValue(folder, out var plan))
        {
            plan = ClaudeAccounts.Read(folder).PlanLabel;
            _plans[folder] = plan;
        }

        return plan;
    }

    // ---- the pages ----

    /// The old page lies over the new one and fades, as the screens of the Office do (D-566): no
    /// empty frame between two pages.
    private Crossfade? _pageFade;

    private void ShowPage(string key, bool animate)
    {
        if (animate && PageScroll.Parent is Grid grid)
        {
            _pageFade ??= new Crossfade(grid, column: 1);
            _pageFade.Keep(PageScroll);
        }

        LeaveCurrentPage();

        var page = MakePage(key);
        if (page is null)
        {
            key = EnvironmentPage(0) ?? GeneralPageKey;
            page = MakePage(key)!;
        }

        _page = key;
        PageHost.Content = page;
        PageScroll.ScrollToTop();
        UseKeys((page as IKeyedPage)?.Keys);

    }

    private FrameworkElement? MakePage(string key)
    {
        if (key == GeneralPageKey)
        {
            var general = new GeneralPage();
            general.Saved += OnGeneralSaved;
            general.QuitRequested += () => QuitRequested?.Invoke();
            general.RestartForUpdateRequested += () => AskBeforeStopping(StopReason.Restart, UpdateInstall.ApplyAndRestart);
            general.RestartRequested += StartOver;
            general.DeleteRequested += RemoveAiko;
            general.ReopenRequested += () => ReopenRequested?.Invoke();
            return general;
        }

        if (key == PersonalityPageKey)
        {
            if (!_editor.Current.HasEnvironments)
            {
                return null;
            }

            var personality = new PersonalityPage(_editor);
            personality.Saved += OnGeneralSaved;
            return personality;
        }

        if (key == TerminalPageKey)
        {
            var terminal = new TerminalPage();
            terminal.Saved += OnGeneralSaved;
            return terminal;
        }

        if (key == PrivacyPageKey)
        {
            var privacy = new PrivacyPage();
            privacy.Saved += OnGeneralSaved;
            return privacy;
        }

        if (key == ChecklistPageKey)
        {
            return _checklist ??= NewChecklist(null);
        }

        var folder = key.StartsWith(EnvironmentPagePrefix, StringComparison.Ordinal) ? key[EnvironmentPagePrefix.Length..] : null;
        if (folder is null || !_editor.Current.Environments.Any(e => e.Holds(folder)))
        {
            return null;
        }

        var environment = new EnvironmentPage(_editor, folder);
        environment.ChecklistRequested += item => OpenChecklist(item);
        environment.Removed += ShowNoteOnFirstEnvironment;
        environment.AskBeforeRemoving = (name, step) => AskBeforeRemovingEnvironment(name, step);
        return environment;
    }

    private ChecklistPage NewChecklist(ChecklistItem? item)
    {
        var checklist = new ChecklistPage(item, steps: _firstRun, _answers);
        if (_firstRun)
        {
            checklist.LineChanged += ShowKeys;
            checklist.StepsChanged += () =>
            {
                BuildNav();
                ShowKeys();
                PageScroll.ScrollToTop();
            };
            checklist.LanguagePicked += answers => LanguagePicked?.Invoke(answers);
            GiveRoom(checklist);
        }

        checklist.AnswerSaved += _editor.Reload;
        checklist.OfficeAccepted += () => OfficeAccepted?.Invoke();
        checklist.Finished += note =>
        {
            _checklist = null;
            _editor.Reload();
            if (_firstRun)
            {
                FirstRunFinished?.Invoke(note);
                return;
            }

            ShowNoteOnFirstEnvironment(note);
        };
        return checklist;
    }

    /// The height the first run has for a page without scrolling.
    private void GiveRoom(ChecklistPage? checklist)
    {
        if (checklist is not null)
        {
            checklist.Room = PageScroll.ActualHeight - PageHost.Margin.Top - PageHost.Margin.Bottom;
        }
    }

    /// Everything Aiko set up goes, and the checklist opens from the start, here in the same window.
    private void StartOver(bool recycleSecond) => AskBeforeStopping(StopReason.StartOver, () =>
    {
        _checklist?.Close();
        _checklist = null;

        _editor.StartOver(recycleSecond);
        OpenChecklist();
    });

    /// Aiko takes everything back and goes. Claude Code can take seconds to forget the plugins, so
    /// the work happens off the window's thread and the page waits with a line of its own.
    private void RemoveAiko(bool keepMemory, bool keepOffice) => AskBeforeStopping(StopReason.Remove, () =>
    {
        _checklist?.Close();
        _checklist = null;

        Task.Run(() => Uninstall.RemoveFromApp(keepMemory, keepOffice)).ContinueWith(
            _ => QuitRequested?.Invoke(), TaskScheduler.FromCurrentSynchronizationContext());
    });

    /// The note of a finished checklist on the page of the first environment, where the person
    /// can act on it.
    public void ShowNoteOnFirstEnvironment(string note)
    {
        Navigate(EnvironmentPage(0) ?? GeneralPageKey);
        (PageHost.Content as EnvironmentPage)?.ShowNote(note);
    }

    /// Opens a page from inside another one, and moves the mark in the menu with it.
    private void Navigate(string key)
    {
        ShowPage(key, animate: true);
        BuildNav();
    }

    private void LeaveCurrentPage()
    {
        switch (PageHost.Content)
        {
            case EnvironmentPage environment:
                environment.Leave();
                break;
            case PersonalityPage personality:
                personality.Leave();
                break;
        }
    }

    private void OnEnvironmentsChanged()
    {
        Saved.Show();
        BuildNav();
        SettingsChanged?.Invoke();
    }

    private void OnGeneralSaved()
    {
        Saved.Show();
        SettingsChanged?.Invoke();
    }

}
