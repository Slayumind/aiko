using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The inside of the window (D-292, D-299, D-595): the title bar «Aiko · branch», the left column
/// of the two branches with the list of agents or the column of decks, the main zone with the
/// conversation or a screen of the Office, and one keys line along the bottom.
///
/// It draws a TerminalView and reports what the person did. It decides nothing: the host answers
/// every event with a new view. It is a control and not a window, so a snapshot can draw it.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
sealed partial class TerminalPanel : UserControl
{
    public const double BarHeight = 40;

    /// The title bar has the ground of the window.
    private readonly Grid _bar = new() { Height = BarHeight, Background = Tokens.Brush("Background") };

    /// «Aiko» with its letters apart, and « · Агенты» after it.
    private readonly TextBlock _where = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _right = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly ColumnDefinition _listColumn = new() { Width = GridLength.Auto };

    /// The left column: it slides when it folds, and its inside keeps its width so it is cut, not
    /// squeezed.
    private readonly DockPanel _list = new();
    private readonly DockPanel _columnInner = new() { HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Grid _branchPair = new() { Margin = PairRoom };
    private readonly Grid _bottomPair = new() { Margin = PairRoom };

    /// The middle of the column: the list of agents, or the column of decks of the Office.
    private readonly ContentControl _columnBody = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };

    /// The keys line along the whole bottom of the window: the one of the agents or of the screen
    /// of the Office.
    private readonly ContentControl _keysSlot = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly SlidingWidth _listSlide;
    private readonly PaneDivider _listDivider;
    private readonly StackPanel _rows = new();

    /// The rows with a layer over them for the line of a drag (D-400).
    private readonly RowDrag _drag;
    private readonly Grid _main = new();

    /// A palette is a window of its own: nothing drawn in this one can cover a real terminal.
    private readonly Popup _palettePopup = new() { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Relative };
    private readonly Button _gear;

    /// The magnifier left of the gear: the search of the title bar (D-555). It stands on every
    /// screen and is lit while the search is open.
    private readonly Button _search;
    private readonly Border _searchLit = new() { Background = Tokens.Brush("Raised"), Visibility = Visibility.Collapsed };
    private readonly GlyphMark _searchMark = Glyph.Draw("search", GlyphSize.Medium, "Muted");

    /// The line of the magnifier as the hover drew it: it comes back when the search closes.
    private readonly Brush _searchInk;

    /// The Office, while it is open, on the place of the list and the terminal, as the settings.
    private readonly ContentControl _officeHost = new() { Visibility = Visibility.Collapsed, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };

    /// The gear stays lit while the settings are open, as a pressed segment.
    private readonly Border _gearLit = new() { Background = Tokens.Brush("Raised"), Visibility = Visibility.Collapsed };

    /// A quiet dot on the gear while a newer version is out (D-391); the General page says which.
    private readonly System.Windows.Shapes.Ellipse _gearDot = new()
    {
        Width = 6,
        Height = 6,
        Fill = Tokens.Brush("Positive"),
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new Thickness(0, 6, 11, 0),
        IsHitTestVisible = false,
        Visibility = Visibility.Collapsed,
    };

    public void ShowUpdateDot(bool newer) => _gearDot.Visibility = newer ? Visibility.Visible : Visibility.Collapsed;

    /// The settings, while they are open, on the place of the list and the terminal.
    private readonly ContentControl _settingsHost = new() { Visibility = Visibility.Collapsed, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };

    /// The main zone of the agents: the terminal and the panel of its work.
    private readonly DockPanel _body = new();
    private readonly Grid _columns = new();
    private readonly PixelMark _maximizeIcon = Marks.Square();
    private readonly Button _maximize;

    private TerminalView? _view;
    private bool _narrow;

    /// Ctrl+B opened the column in a narrow window, where it is folded by itself.
    private bool _narrowShown;

    /// The first run has nothing to switch: its title bar keeps only the window buttons (D-394).
    private bool _firstRun;

    /// The session whose name is being changed in the list, or null.
    private string? _renaming;

    /// The real terminals of the sessions that were opened (D-349). They stay in the tree once added,
    /// and only the one of the chosen session is visible: a terminal taken out of the tree would lose
    /// its window and its screen.
    private readonly Grid _terminals = new();
    private readonly TerminalLoader _loader = new();

    /// Under a terminal whose Claude Code ended by itself (D-351).
    private readonly DockPanel _stopped = new() { Visibility = Visibility.Collapsed };
    /// «Enter continue» of a session whose program ended (MainKeys.Resume).
    private readonly KeyAction _resume;

    /// The pairs of the page in place of a terminal, whose keys work while it is shown.
    private readonly List<KeyAction> _mainPairs = [];
    private readonly DockPanel _terminalSide;

    /// The editor under the terminal (D-354): the keyboard is always here.
    public TerminalEditor Editor { get; } = new();

    /// Whether the open session has room for the editor: a terminal that runs.
    private bool _editorRoom;

    private void ShowEditor() =>
        _editorFrame.Visibility = _editorRoom && Editor.Wanted ? Visibility.Visible : Visibility.Collapsed;

    public TerminalPanel()
    {
        _listSlide = new SlidingWidth(_list);
        _listDivider = new PaneDivider(panelOnRight: false) { StartWidth = () => _list.ActualWidth };
        _listDivider.Dragging += width => DragList(width, dropped: false);
        _listDivider.Dropped += width => DragList(width, dropped: true);
        _listDivider.Reset += () =>
        {
            Panes.Save(Pane.Sessions, PaneWidths.Default(Pane.Sessions));
            ShowListWidth();
        };
        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
            {
                ShowListWidth();
            }
        };

        _drag = new RowDrag(_rows);
        _drag.Moved += (id, before) => RowMoved?.Invoke(id, before);

        // The list held still while a row was dragged; the latest view comes now.
        _drag.Ended += () =>
        {
            if (_view is { } view)
            {
                ShowList(view);
            }
        };

        Background = Tokens.Brush("Background");
        FontFamily = Tokens.Mono;
        Focusable = false;
        PreviewMouseDown += EndRenameOnPressAway;
        WireKeys();
        Unloaded += (_, _) => DropQuestion(focusBack: false);

        // Every scroll bar of the window is the thin one of the settings: the list, the feed and
        // the field.
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
        });
        Resources[typeof(ScrollViewer)] = Resources["QuietScroll"];

        // The terminal control has a scroll bar of its own, not inside a ScrollViewer: it takes the
        // same thin one by its type.
        Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = Resources["ThinScrollBar"];

        _search = BarButton(_searchMark, Strings.OfficeSearchTip, () => SearchAsked?.Invoke());
        ((Grid)_search.Content).Children.Insert(0, _searchLit);
        _searchInk = _searchMark.Brush!;
        _gear = BarButton(GearIcon(), Strings.Settings, () => SettingsAsked?.Invoke());
        ((Grid)_gear.Content).Children.Insert(0, _gearLit);
        ((Grid)_gear.Content).Children.Add(_gearDot);
        // The card of limits over the chip of its environment, left edges together.


        _maximize = BarButton(_maximizeIcon, Strings.TerminalMaximize, () => MaximizeAsked?.Invoke());
        var minimize = BarButton(Marks.Minimize(), Strings.TerminalMinimize, () => MinimizeAsked?.Invoke());
        var close = BarButton(Marks.WindowClose(), Strings.TerminalCloseWindow, () => CloseAsked?.Invoke());
        Buttons = [minimize, _maximize, close];
        ShowMaximized(false);

        // Two columns: the buttons on the right keep their room, and «Aiko · branch» on the left.
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Brand());
        _where.FontFamily = Tokens.Mono;
        _where.FontSize = Tokens.Get<double>("TextBody");
        _where.Foreground = Tokens.Brush("Muted");
        title.Children.Add(_where);
        _bar.Children.Add(title);
        Grid.SetColumn(_right, 1);
        _bar.Children.Add(_right);
        _right.Children.Add(_search);
        _right.Children.Add(_gear);
        foreach (var button in Buttons)
        {
            // The window can be closed, folded or grown while a question is open.
            OpenQuestion.SetAnswers(button, true);
            _right.Children.Add(button);
        }

        // The line takes the last pixel of the bar. At 150% its room is two pixels, and drawn on the
        // first it left a dark one under it (D-541).
        var hairline = new Rule { VerticalAlignment = VerticalAlignment.Bottom, OnLastPixel = true };
        Grid.SetColumnSpan(hairline, 2);
        _bar.Children.Add(hairline);

        // The column: the pair of the branches over a line, its middle, the bottom pair under a line.
        var top = new DockPanel();
        var topRule = new Rule { VerticalAlignment = VerticalAlignment.Bottom, EndsAtLine = true };
        DockPanel.SetDock(topRule, Dock.Bottom);
        top.Children.Add(topRule);
        top.Children.Add(_branchPair);
        _branchPair.SizeChanged += (_, _) => Weigh(_branchPair);
        _bottomPair.SizeChanged += (_, _) => Weigh(_bottomPair);
        DockPanel.SetDock(top, Dock.Top);
        _columnInner.Children.Add(top);
        var bottom = new DockPanel();
        var bottomRule = new Rule { VerticalAlignment = VerticalAlignment.Top, EndsAtLine = true };
        DockPanel.SetDock(bottomRule, Dock.Top);
        bottom.Children.Add(bottomRule);
        bottom.Children.Add(_bottomPair);
        DockPanel.SetDock(bottom, Dock.Bottom);
        _columnInner.Children.Add(bottom);
        _columnInner.Children.Add(_columnBody);
        _columnBody.Content = _listHolder;
        _list.Children.Add(_columnInner);

        _columns.ColumnDefinitions.Add(_listColumn);
        _columns.ColumnDefinitions.Add(new ColumnDefinition());
        var listSide = new Grid();
        listSide.Children.Add(_list);
        _columns.Children.Add(listSide);
        listSide.Children.Add(_listDivider);
        _body.Children.Add(WorkSplit(_main));
        var main = new Grid();
        main.Children.Add(_body);
        main.Children.Add(_officeHost);
        Grid.SetColumn(main, 1);
        _columns.Children.Add(main);

        // The rule at the right of the column goes with the column: a folded column leaves no line
        // at the edge of the window, and a sliding one keeps its rule. It stands over the main zone too:
        // where the zone starts between two pixels, its ground would make the line pale. The handle of the
        // column under it takes the mouse.
        var listRule = new Rule { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Right, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        _list.SizeChanged += (_, e) => listRule.Visibility = e.NewSize.Width > 0 ? Visibility.Visible : Visibility.Collapsed;
        _columns.Children.Add(listRule);

        var all = new DockPanel();
        DockPanel.SetDock(_bar, Dock.Top);
        all.Children.Add(_bar);
        // The keys line has its hairline over it, as on every screen of the series.
        DockPanel.SetDock(_keysSlot, Dock.Bottom);
        all.Children.Add(_keysSlot);
        _keysSlot.Content = _sessionKeys;
        // The settings stand on the place of the column and the main zone; the title bar stays (D-374).
        var area = new Grid();
        area.Children.Add(_columns);
        area.Children.Add(_settingsHost);
        _switchFade = new Crossfade(area);
        all.Children.Add(area);
        Content = all;

        _resume = new KeyAction(MainKeys.Resume, () => ResumeAsked?.Invoke());
        var resume = KeysLine.Pair(_resume);
        resume.Margin = new Thickness(KeysLine.PairGap, 0, 0, 0);
        DockPanel.SetDock(resume, Dock.Right);
        _stopped.Children.Add(resume);
        _stoppedLine.VerticalAlignment = VerticalAlignment.Center;
        _stoppedLine.TextWrapping = TextWrapping.Wrap;
        _stopped.Children.Add(_stoppedLine);
        _stopped.Margin = new Thickness(Tokens.Get<double>("Space20"), Tokens.Get<double>("Space16"), Tokens.Get<double>("Space20"), 0);
        _loader.Visibility = Visibility.Collapsed;
        _terminals.Children.Add(_loader);
        // The last frame, or the line of a stopped session, stands 14 px over the keys line, so
        // the frame and the rule of the line never touch.
        var terminalSide = new DockPanel { Margin = new Thickness(0, 0, 0, Tokens.Get<double>("Space14")) };
        DockPanel.SetDock(_stopped, Dock.Bottom);
        terminalSide.Children.Add(_stopped);
        _editorFrame.Content = Editor;
        DockPanel.SetDock(_editorFrame, Dock.Bottom);
        terminalSide.Children.Add(_editorFrame);
        Editor.WantedChanged += ShowEditor;
        _terminalFrame.Content = _terminals;
        terminalSide.Children.Add(_terminalFrame);
        _terminalSide = terminalSide;

        _palettePopup.PlacementTarget = this;
        _palettePopup.Closed += (_, _) =>
        {
            _palettePopup.Child = null;
            PaletteClosed?.Invoke();
        };

        // A window that crosses the width where the column folds by itself draws itself again.
        SizeChanged += (_, e) =>
        {
            var narrow = WindowPlace.IsNarrow(e.NewSize.Width);
            if (narrow != _narrow && _view is not null)
            {
                _narrowShown = false;
                Show(_view);
                OfficeKeysFollowColumn();
            }
        };
    }

    /// «Aiko» in ink with its letters spaced out by TitleTracking, as the title of the mockup.
    private static FrameworkElement Brand()
    {
        var letters = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var size = Tokens.Get<double>("TextBody");
        foreach (var letter in "Aiko")
        {
            letters.Children.Add(new TextBlock
            {
                Text = letter.ToString(),
                FontFamily = Tokens.Mono,
                FontSize = size,
                FontWeight = FontWeights.Medium,
                Foreground = Tokens.Brush("Ink"),
                Margin = new Thickness(0, 0, size * Tokens.Get<double>("TitleTracking"), 0),
            });
        }

        return letters;
    }

    /// Whether the left column is folded now: by Ctrl+B, or by a narrow window until Ctrl+B opens it.
    private bool ColumnFolded(TerminalView view) => _narrow ? !_narrowShown : view.ListFolded;

    /// Whether the left column is folded on the screen now, so a key line names the toggle as it
    /// acts: «unfold» in a narrow window that folded the column by itself.
    public bool ColumnIsFolded => _view is { } view && ColumnFolded(view);

    /// Ctrl+B in a narrow window: the column opens over the room of the main zone, or folds again.
    /// False in a wide window, where the host folds it for good.
    public bool ToggleColumnWhenNarrow()
    {
        if (!_narrow || _view is not { } view)
        {
            return false;
        }

        _narrowShown = !_narrowShown;
        Show(view);
        OfficeKeysFollowColumn();
        return true;
    }

    /// The keys line of an open Office screen names the toggle of the column as it is now.
    private void OfficeKeysFollowColumn()
    {
        if (_officeHost.Content is OfficeScene scene)
        {
            scene.KeysChanged();
        }
    }

    /// The column slides to its width or folds away (D-558, D-595); its line goes with it.
    private void ShowColumn(TerminalView view)
    {
        var folded = ColumnFolded(view);
        var width = ListWidth;
        _columnInner.Width = width;
        _listSlide.To(folded ? 0 : width);
        _listDivider.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
        _columnBody.Content = view.Office is not null && _officeHost.Content is OfficeScene scene ? scene.Legend : _listHolder;
    }

    /// The buttons of the window, for the hit test of the window.
    public IReadOnlyList<Button> Buttons { get; }

    public event Action<string>? TabPicked;
    public event Action<string>? RowPicked;

    /// A session was dragged in its folder: its id, and the session it now stands before, or null
    /// for the end of the folder (D-400).
    public event Action<string, string?>? RowMoved;
    public event Action<string>? RowClosed;

    /// The id of a session and the new name typed for it.
    public event Action<string, string>? RowRenamed;
    /// A new session in a folder the person picks (D-350).
    public event Action? CreateAsked;

    /// A new session in the folder of a group, with no question: Claude Code or a command line.
    /// The agent is the id the person picked, null for a command line.
    public event Action<string, SessionKind, string?>? GroupCreateAsked;

    /// Opens the folder of a group in Explorer; false when the folder is gone from the disk.
    public Func<string, bool>? FolderOpenAsked { get; set; }

    /// The palette closed: by Esc, by a click beside it, or by a choice.
    public event Action? PaletteClosed;

    /// Continue a session whose Claude Code ended by itself (D-351).
    public event Action? ResumeAsked;
    public event Action<bool>? AskAnswered;
    public event Action? MinimizeAsked;

    /// The tab of a section of the Office: Plan, Decks or Dashboard (D-535, D-549).
    public event Action<OfficePage>? SectionPicked;

    /// The gear in the title bar.
    public event Action? SettingsAsked;

    /// The magnifier in the title bar: the search (D-555).
    public event Action? SearchAsked;

    /// "Start again" on a session whose terminal did not start.
    public event Action? RetryAsked;

    /// "How to install" when Claude Code is not on the computer.
    public event Action? InstallPageAsked;

    /// "Open the log" under a session that did not start: the words say the log has the details.
    public event Action? LogAsked;

    /// The settings come on the place of the list and the terminal, or go, and the session is there
    /// again as it was. The terminal is a window of its own and cannot lie under anything, so it is
    /// hidden while the settings are open.
    private readonly Crossfade _switchFade;

    /// A switch between the Office and the settings: the old one lies over the new one and fades
    /// (D-566), no empty frame between them. The terminal is a window of its own that no picture
    /// takes, so a switch from or to it is at once.
    private void KeepOldSurface(bool toTerminal)
    {
        if (toTerminal)
        {
            return;
        }

        FrameworkElement? old = _settingsHost.Content is not null ? _settingsHost : _officeHost.Content is not null ? _columns : null;
        if (old is not null)
        {
            _switchFade.Keep(old);
        }
    }

    public void ShowSettings(FrameworkElement? settings)
    {
        KeepOldSurface(toTerminal: settings is null && _officeHost.Content is null);
        // The way back is in the title bar: a tab, the lit gear, or Esc, which the tip of the gear
        // and the keys line of the settings name. The first run has no session to go back to and
        // nothing to switch: its title bar keeps only the window buttons (D-394).
        if (settings is SettingsPanel { IsFirstRun: true })
        {
            _firstRun = true;
            _gear.Visibility = Visibility.Collapsed;
            _where.Visibility = Visibility.Collapsed;
        }

        _settingsHost.Content = settings;
        var shown = settings is not null;
        _settingsHost.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        _columns.Visibility = shown ? Visibility.Hidden : Visibility.Visible;
        _keysSlot.Visibility = shown ? Visibility.Collapsed : Visibility.Visible;
        _gearLit.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        _gear.ToolTip = shown ? Strings.SettingsCloseTip : Strings.Settings;
        _search.Visibility = SearchVisibility();
        if (!shown)
        {
            Dispatcher.BeginInvoke(() =>
            {
                foreach (var terminal in _terminals.Children.OfType<TerminalSurface>())
                {
                    terminal.Refit();
                }
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
    /// The Office comes on the main zone and its column of decks in the column, or goes (D-468,
    /// D-595). It hides the terminal, which is a window of its own and cannot lie under anything.
    /// Its keys line stands along the bottom of the window.
    public void ShowOffice(FrameworkElement? office)
    {
        KeepOldSurface(toTerminal: office is null && _settingsHost.Content is null);
        _officeHost.Content = office;
        var shown = office is not null;
        _officeHost.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        _body.Visibility = shown ? Visibility.Hidden : Visibility.Visible;
        var scene = office as OfficeScene;
        _keysSlot.Content = scene is not null ? scene.KeysHost : _sessionKeys;
        _columnBody.Content = scene is not null ? scene.Legend : _listHolder;
        _search.Visibility = SearchVisibility();
        if (!shown && _settingsHost.Content is null)
        {
            Dispatcher.BeginInvoke(() =>
            {
                foreach (var terminal in _terminals.Children.OfType<TerminalSurface>())
                {
                    terminal.Refit();
                }
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    public event Action? MaximizeAsked;
    public event Action? CloseAsked;

    public void ShowMaximized(bool maximized)
    {
        _maximizeIcon.Data = Marks.Maximize(maximized);
        _maximize.ToolTip = maximized ? Strings.TerminalRestore : Strings.TerminalMaximize;
    }

    /// What the panel shows now, for a check that draws it anew as a change of a session does.
    internal TerminalView? ShownView => _view;

    /// The line of a program that ended by itself; it names the agent of the session.
    private readonly TextBlock _stoppedLine = Text("", "TextBody", "Muted", FontWeights.Normal);

    public void Show(TerminalView view)
    {
        _view = view;
        _stoppedLine.Text = string.Format(CultureInfo.CurrentCulture, Strings.TerminalStoppedLine, view.Program);
        var width = ActualWidth > 0 ? ActualWidth : Width;
        _narrow = WindowPlace.IsNarrow(width);

        // The window is drawn anew on every line of a status and every change of a session; a part
        // only when what it shows changed (DrawGate, D-566).
        if (_barGate.Changed(view.Tabs, view.Office, view.OfficeLens, view.Environment, view.Persona, ColumnFolded(view), _firstRun, Strings.Language))
        {
            ShowBar(view);
        }

        ShowColumn(view);

        if (_partsGate.Changed(PartsData(view)))
        {
            ShowSignal(view);
            ShowList(view);
            ShowKeys(view);
        }

        ShowMain(view);
        if (view.Ask is not null)
        {
            // The answers are made with the page of the question.
            ShowKeys(view);
        }
    }

    private readonly DrawGate _barGate = new();
    private readonly DrawGate _partsGate = new();

    /// What the frame, the list and the keys line draw from: the view without the tabs and the
    /// clock, with the tone of the chosen environment and the times the rows say, the width and
    /// the question of a row.
    private object?[] PartsData(TerminalView view)
    {
        var seconds = view.Now.ToUnixTimeSeconds();
        var times = view.Groups.SelectMany(group => group.Rows)
            .Select(row => SessionRows.Time(row, seconds) is { } time ? SessionRows.TimeText(time) : "")
            .ToList();
        return [view with { Tabs = [], Now = default }, view.Tabs.FirstOrDefault(tab => tab.Selected)?.Tone, view.LimitStep, times, _narrow, _narrowShown, _closing, _renaming is not null];
    }

    // ---- the place of the terminal ----

    /// A terminal of a closed session leaves the panel.
    public void Release(TerminalSurface terminal) => _terminals.Children.Remove(terminal);

    // ---- small parts ----

    /// The one icon action of the window in its title size.
    private static Button BarButton(UIElement icon, string? tip, Action click)
    {
        var button = IconAction(icon, tip, click, ActionSize.Title);

        // The title bar keeps the keyboard in the terminal and does not press in.
        button.Focusable = false;
        button.FocusVisualStyle = null;
        Motion.SetPress(button, false);

        // The highlight reaches from the top of the window to the line, as on the tabs.
        button.VerticalAlignment = VerticalAlignment.Stretch;
        button.Margin = new Thickness(0, 0, 4, 1);
        return button;
    }
}
