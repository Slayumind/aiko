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

/// The inside of the terminal window (D-292, D-299): the title bar with one row of tabs, the
/// environments and the sections of the Office (D-535), the list of sessions and the place of the
/// conversation.
///
/// It draws a TerminalView and reports what the person did. It decides nothing: the host answers
/// every event with a new view. It is a control and not a window, so a snapshot can draw it.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
sealed partial class TerminalPanel : UserControl
{
    public const double BarHeight = 44;

    /// What opens from a tab, the card of limits and the list of a narrow window, stands on the
    /// line under the bar with no gap (D-541); the rest is room for its shadow.
    private static readonly Thickness UnderBar = new(0, 0, 12, 12);

    /// The title bar has the ground of the window.
    private readonly Grid _bar = new() { Height = BarHeight, Background = Tokens.Brush("Background") };
    private readonly TerminalTabs _tabs = new();
    private readonly StackPanel _right = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly ColumnDefinition _listColumn = new() { Width = GridLength.Auto };
    private readonly DockPanel _list = new();
    private readonly SlidingWidth _listSlide;
    private readonly PaneDivider _listDivider;
    private readonly StackPanel _rows = new();

    /// The rows with a layer over them for the line of a drag (D-400).
    private readonly RowDrag _drag;
    private readonly Grid _main = new();

    /// The list of a narrow window, under the tab of its environment (D-535).
    private readonly Popup _listPopup = new() { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Bottom };

    /// The card of limits of the environment under the mouse (D-535).
    private readonly Popup _limitsPopup = new() { StaysOpen = true, AllowsTransparency = true };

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

    /// Everything under the title bar: the list and the terminal, and the keys line under both.
    private readonly DockPanel _body = new();
    private readonly Grid _columns = new();
    private readonly PixelMark _maximizeIcon = Marks.Line("");
    private readonly Button _maximize;

    private TerminalView? _view;
    private bool _narrow;

    /// How much of the tabs fits the window now (TitleTabs): a new form draws them again.
    private TitleTabForm _form = TitleTabForm.Full;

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
    private readonly Button _resume;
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
        // The list and the card of limits under their tab, left edges together, as every drop-down
        // of Aiko (DropDown).
        foreach (var popup in new[] { _listPopup, _limitsPopup })
        {
            popup.Placement = PlacementMode.Custom;
            popup.CustomPopupPlacementCallback = (_, target, _) => [new CustomPopupPlacement(new Point(0, target.Height), PopupPrimaryAxis.Horizontal)];
        }

        WireLimitsCard();

        _maximize = BarButton(_maximizeIcon, Strings.TerminalMaximize, () => MaximizeAsked?.Invoke());
        var minimize = BarButton(Marks.Line("M0,5 L10,5"), Strings.TerminalMinimize, () => MinimizeAsked?.Invoke());
        var close = BarButton(Marks.WindowClose(), Strings.TerminalCloseWindow, () => CloseAsked?.Invoke());
        Buttons = [minimize, _maximize, close];
        ShowMaximized(false);

        // Two columns: the buttons on the right keep their room, and the tabs on the left get what
        // is left. In one cell they slid under the gear in a narrow window.
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _tabs.Root.HorizontalAlignment = HorizontalAlignment.Left;
        _bar.Children.Add(_tabs.Root);
        Grid.SetColumn(_right, 1);
        _bar.Children.Add(_right);
        // The line takes the last pixel of the bar: a card or a list under a tab starts right after
        // it. At 150% its room is two pixels, and drawn on the first it left a dark one under it (D-541).
        var hairline = new Rule { VerticalAlignment = VerticalAlignment.Bottom, OnLastPixel = true };
        Grid.SetColumnSpan(hairline, 2);
        _bar.Children.Add(hairline);
        _tabs.Refit = FitTabs;
        _bar.SizeChanged += (_, _) => FitTabs();

        _columns.ColumnDefinitions.Add(_listColumn);
        _columns.ColumnDefinitions.Add(new ColumnDefinition());
        var listSide = new Grid();
        listSide.Children.Add(_list);
        listSide.Children.Add(new Rule { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Right });
        _columns.Children.Add(listSide);
        listSide.Children.Add(_listDivider);
        Grid.SetColumn(_main, 1);
        _columns.Children.Add(_main);
        DockPanel.SetDock(_sessionKeys, Dock.Bottom);
        _body.Children.Add(_sessionKeys);
        _body.Children.Add(_columns);

        var all = new DockPanel();
        DockPanel.SetDock(_bar, Dock.Top);
        all.Children.Add(_bar);
        // The settings stand on the place of the list and the terminal; the title bar stays (D-374).
        var area = new Grid();
        area.Children.Add(_body);
        area.Children.Add(_settingsHost);
        area.Children.Add(_officeHost);
        _switchFade = new Crossfade(area);
        all.Children.Add(area);
        Content = all;

        _resume = Flat(Strings.TerminalResume, () => ResumeAsked?.Invoke(), ghost: false, main: true);
        DockPanel.SetDock(_resume, Dock.Right);
        _stopped.Children.Add(_resume);
        var stoppedLine = Text(Strings.TerminalStoppedLine, "TextBody", "Muted", FontWeights.Normal);
        stoppedLine.VerticalAlignment = VerticalAlignment.Center;
        stoppedLine.TextWrapping = TextWrapping.Wrap;
        _stopped.Children.Add(stoppedLine);
        _stopped.Margin = new Thickness(16, 10, 16, 12);
        _loader.Visibility = Visibility.Collapsed;
        _terminals.Children.Add(_loader);
        var terminalSide = new DockPanel();
        DockPanel.SetDock(_inputKeys, Dock.Bottom);
        terminalSide.Children.Add(_inputKeys);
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

        // A window that crosses a width where the list or the tabs change draws itself again.
        SizeChanged += (_, e) =>
        {
            var narrow = WindowPlace.IsNarrow(e.NewSize.Width);
            var form = TitleTabs.FormFor(e.NewSize.Width);
            if ((narrow != _narrow || form != _form) && _view is not null)
            {
                Show(_view);
            }
        };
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
    public event Action<string, SessionKind>? GroupCreateAsked;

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

    /// The card of limits of an environment, read when its tab is under the mouse; null when the
    /// environment is gone.
    public Func<string, LimitCardView?>? LimitsAsked { get; set; }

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

    /// "Sign in" on the card of an environment whose account is not connected.
    public event Action<string>? SignInAsked;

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

        var old = _officeHost.Content is not null ? _officeHost : _settingsHost.Content is not null ? _settingsHost : null;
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
            _tabs.Root.Visibility = Visibility.Collapsed;
        }

        _settingsHost.Content = settings;
        var shown = settings is not null;
        _settingsHost.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        _body.Visibility = shown ? Visibility.Hidden : Visibility.Visible;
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
    /// The Office comes on the place of the list and the terminal, or goes (D-468). Like the
    /// settings, it hides the terminal, which is a window of its own and cannot lie under anything.
    /// Its section is lit among the tabs (D-535).
    public void ShowOffice(FrameworkElement? office)
    {
        KeepOldSurface(toTerminal: office is null && _settingsHost.Content is null);
        _officeHost.Content = office;
        var shown = office is not null;
        _officeHost.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        _body.Visibility = shown || _settingsHost.Content is not null ? Visibility.Hidden : Visibility.Visible;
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
        _maximizeIcon.Data = Geometry.Parse(maximized ? "M0,2.5 L7.5,2.5 L7.5,10 L0,10 Z M2.5,2.5 L2.5,0 L10,0 L10,7.5 L7.5,7.5" : "M0,0 L10,0 L10,10 L0,10 Z");
        _maximize.ToolTip = maximized ? Strings.TerminalRestore : Strings.TerminalMaximize;
    }

    /// What the panel shows now, for a check that draws it anew as a change of a session does.
    internal TerminalView? ShownView => _view;

    public void Show(TerminalView view)
    {
        _view = view;
        var width = ActualWidth > 0 ? ActualWidth : Width;
        _narrow = WindowPlace.IsNarrow(width);
        _form = double.IsNaN(width) ? TitleTabForm.Full : TitleTabs.FormFor(width);

        // The window is drawn anew on every line of a status and every change of a session; a part
        // only when what it shows changed (DrawGate, D-566). The day is in the key of the bar: at
        // midnight «до вт» of a limit turns into a clock (D-569).
        if (_barGate.Changed(view.Tabs, view.Office, view.Environment, _form, _firstRun, view.Now.Date))
        {
            ShowBar(view);
        }

        if (_partsGate.Changed(PartsData(view)))
        {
            ShowSignal(view);
            ShowList(view);
            ShowKeys(view);
        }

        ShowMain(view);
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
        return [view with { Tabs = [], Now = default }, view.Tabs.FirstOrDefault(tab => tab.Selected)?.Tone, view.NearLimit, times, _narrow, _form, _closing, _renaming is not null];
    }

    // ---- the place of the terminal ----

    /// A terminal of a closed session leaves the panel.
    public void Release(TerminalSurface terminal) => _terminals.Children.Remove(terminal);

    // ---- small parts ----

    /// A number after the name of a tab, in Mono of the name's size and on its baseline, as the
    /// mockups of the series have it. The space before it is a mono space of the same size.
    private static void AddNumber(TextBlock name, string number, Brush tone)
    {
        var family = Tokens.Mono;
        var size = name.FontSize;
        name.Inlines.Add(new System.Windows.Documents.Run(" ") { FontFamily = family, FontSize = size });
        name.Inlines.Add(new System.Windows.Documents.Run(number)
        {
            FontFamily = family,
            FontSize = size,
            FontWeight = FontWeights.Normal,
            Foreground = tone,
        });
    }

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
