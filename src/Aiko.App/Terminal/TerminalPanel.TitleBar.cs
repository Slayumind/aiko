using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The title bar of the window (D-535): one row of tabs, the environments, a line from top to
/// bottom and the sections of the Office, Plan, Decks and Dashboard (D-549); then the search, the
/// settings and the window buttons.
sealed partial class TerminalPanel
{
    /// The sections of the Office in the order of the row (TitleTabs.Sections), with the icons of
    /// the set.
    internal static readonly (OfficePage Page, string Icon, Func<string> Word)[] Sections =
        [.. TitleTabs.Sections.Select(section => (PageOf(section.Section), section.Icon, WordOf(section.Section)))];

    private static OfficePage PageOf(TitleSection section) => section switch
    {
        TitleSection.Plan => OfficePage.Plan,
        TitleSection.Decks => OfficePage.Decks,
        _ => OfficePage.Dashboard,
    };

    private static Func<string> WordOf(TitleSection section) => section switch
    {
        TitleSection.Plan => () => Strings.OfficePlan,
        TitleSection.Decks => () => Strings.OfficeDecks,
        _ => () => Strings.OfficeDashboard,
    };

    /// The section lit for a screen of the Office: a deck is in Decks, and the search lights only
    /// the magnifier.
    private static OfficePage? SectionOf(OfficePage? page) => page switch
    {
        OfficePage.Deck => OfficePage.Decks,
        OfficePage.Search => null,
        _ => page,
    };

    /// The card of limits opens when the mouse rests on a tab as long as a tip waits, and closes a
    /// moment after the mouse left both the tab and the card, so the way between them is free.
    private readonly DispatcherTimer _limitsOpen = new() { Interval = Motion.TipDelay };
    private readonly DispatcherTimer _limitsClose = new() { Interval = TimeSpan.FromMilliseconds(200) };

    /// The environment whose tab the mouse is on or came from, and the tabs of the environments as
    /// they are drawn now: the row is drawn anew on every event.
    private string? _limitsFor;
    private readonly Dictionary<string, FrameworkElement> _environmentTabs = [];
    private readonly Dictionary<string, TabMarks> _tabMarks = [];
    private readonly Dictionary<OfficePage, FrameworkElement> _sectionTabs = [];

    /// The room of the tabs: the left column of the bar.
    private void FitTabs() => _tabs.Fit(_bar.ActualWidth - _right.ActualWidth);

    private void ShowBar(TerminalView view)
    {
        _environmentTabs.Clear();
        _sectionTabs.Clear();
        var tabs = new List<TitleTab>();
        foreach (var tab in view.Tabs)
        {
            tabs.Add(EnvironmentTab(tab, view));
        }

        tabs.Add(new TitleTab(Cut(), null, TerminalTabs.CutKey, Environment: false));
        var lit = SectionOf(view.Office);
        foreach (var section in Sections)
        {
            tabs.Add(SectionTab(section, lit == section.Page));
        }

        var selected = view.Office is null
            ? view.Tabs.ToList().FindIndex(tab => tab.Selected)
            : lit is { } litPage ? view.Tabs.Count + 1 + Array.FindIndex(Sections, s => s.Page == litPage) : -1;
        _tabs.Show(tabs, selected, view.Office is { } open ? "office:" + open : view.Environment);
        Dispatcher.BeginInvoke(() => Reanchor(view), DispatcherPriority.Loaded);

        _right.Children.Clear();
        _right.Children.Add(_search);
        _right.Children.Add(_gear);
        foreach (var button in Buttons)
        {
            _right.Children.Add(button);
        }

        _search.Visibility = SearchVisibility();
        // The open search is lit as a pressed segment, its magnifier in ink.
        var searching = view.Office == OfficePage.Search;
        _searchLit.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
        _searchMark.Brush = searching ? Tokens.Brush("Ink") : _searchInk;
    }

    /// The search of the title bar (D-555) stands on every screen; only the first run has nothing
    /// to search.
    private Visibility SearchVisibility() => _firstRun ? Visibility.Collapsed : Visibility.Visible;

    /// The tab of an environment: its name as much as fits (TitleTabs), the limit closer to its
    /// end in the colour of its tone, and the sessions that want attention. The limit and the
    /// marks never shrink. The mouse on it opens the card of its limits.
    private TitleTab EnvironmentTab(TabView tab, TerminalView view)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var lit = tab.Selected && view.Office is null;

        // One weight for every tab: the chosen one differs by colour and its background only, so
        // a tab keeps its width when it is chosen. The name and its number are runs of one text,
        // so they stand on one baseline.
        // The name is quiet and its limit muted beside it, so the number reads first (mock-dash).
        var name = Text(TitleTabs.Label(tab.Name, _form), "TextBody", lit ? "Ink" : "QuietText", FontWeights.Medium);
        if (lit)
        {
            // The chosen environment near the end of its limit: its name turns quiet violet (D-537).
            name.Foreground = _tint.Name;
        }

        if (tab.Percent is { } percent)
        {
            AddNumber(name, percent.ToString(CultureInfo.CurrentCulture) + "%", PercentTone(tab.Tone));
        }

        row.Children.Add(name);
        var numbers = name.Inlines.Skip(1).OfType<System.Windows.Documents.Run>().Select(run => (Run: run, Text: run.Text)).ToList();

        if (!_tabMarks.TryGetValue(tab.Name, out var marks))
        {
            marks = new TabMarks();
            _tabMarks[tab.Name] = marks;
        }

        (marks.Root.Parent as Panel)?.Children.Remove(marks.Root);
        row.Children.Add(marks.Root);
        marks.Show(tab.Waiting, tab.Done, tab.Stopped);

        // An environment has more room around it than a section, as on the mockups of the series.
        var side = _form == TitleTabForm.Letters ? 6 : 16;
        var back = new Border
        {
            Padding = new Thickness(side, 0, side, 0),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = row,
        };
        back.MouseLeftButtonUp += (_, _) => PickEnvironment(tab, back);
        back.MouseEnter += (_, _) => HoverLimits(tab.Name);
        back.MouseLeave += (_, _) =>
        {
            _limitsOpen.Stop();
            _limitsClose.Start();
        };
        WindowChromeHit(back);
        var light = Hover.On(back);
        _environmentTabs[tab.Name] = back;

        // In a small room the tab keeps only its name: the card under the mouse still has it all.
        void Bare(bool bare)
        {
            foreach (var (run, text) in numbers)
            {
                run.Text = bare ? "" : text;
            }

            marks.Root.Visibility = bare ? Visibility.Collapsed : Visibility.Visible;
        }

        return new TitleTab(back, name, tab.Name, Environment: true, Bare, light);
    }

    /// A click on an environment shows its sessions. In a narrow window the list has no column: a
    /// click on the environment already shown opens it under its tab (D-535).
    private void PickEnvironment(TabView tab, FrameworkElement element)
    {
        CloseLimits();
        if (_narrow && tab.Selected && _view?.Office is null && _settingsHost.Content is null)
        {
            _listPopup.PlacementTarget = element;
            PopupZoom.Fit(_listPopup);
            ToggleListPopup();
            return;
        }

        TabPicked?.Invoke(tab.Name);
    }

    /// The tone of the limit in a tab: muted while it is far from its end, in the colour of the
    /// limit from 70 and 90 percent.
    private static Brush PercentTone(LimitTone tone) =>
        tone is LimitTone.Caution or LimitTone.Critical ? Tokens.ToneBrush(tone) : Tokens.Brush("Muted");

    /// The line between the environments and the Office: from the top of the window to the line
    /// under the bar, as thick as the frames. It has no room of its own, so the ground of a chosen
    /// tab on either side touches it (D-541).
    private static FrameworkElement Cut() => new Rule
    {
        Orientation = Orientation.Vertical,
        VerticalAlignment = VerticalAlignment.Stretch,
    };

    /// The tab of a section of the Office: its icon, and its word in a wide window; the word goes
    /// to the tip when there is no room for it.
    private TitleTab SectionTab((OfficePage Page, string Icon, Func<string> Word) section, bool lit)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var tone = lit ? "Ink" : "QuietText";
        row.Children.Add(Glyph.Draw(section.Icon, GlyphSize.Medium, tone));
        TextBlock? word = null;
        if (TitleTabs.SectionWords(_form))
        {
            word = Text(section.Word(), "TextBody", tone, FontWeights.Medium);
            word.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(word);
        }

        var side = _form == TitleTabForm.Letters ? 6 : 12;
        var back = new Border
        {
            Padding = new Thickness(side, 0, side, 0),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = row,
            ToolTip = word is null ? section.Word() : null,
        };
        back.MouseLeftButtonUp += (_, _) => SectionPicked?.Invoke(section.Page);
        WindowChromeHit(back);
        var light = Hover.On(back);
        _sectionTabs[section.Page] = back;
        return new TitleTab(back, word, "office:" + section.Page, Environment: false, Light: light);
    }

    /// The row is drawn anew on every event, so an open card of limits or list of sessions would
    /// stay tied to a tab that is gone and stand where WPF puts a popup without a place. It moves
    /// to the new tab of its environment instead.
    private void Reanchor(TerminalView view)
    {
        if (_limitsPopup.IsOpen)
        {
            if (_limitsFor is { } name && _environmentTabs.TryGetValue(name, out var tab))
            {
                Anchor(_limitsPopup, tab);
            }
            else
            {
                CloseLimits();
            }
        }

        if (_listPopup.IsOpen && view.Tabs.FirstOrDefault(tab => tab.Selected) is { } chosen
            && _environmentTabs.TryGetValue(chosen.Name, out var list))
        {
            Anchor(_listPopup, list);
        }
    }

    private static void Anchor(System.Windows.Controls.Primitives.Popup popup, FrameworkElement tab)
    {
        if (ReferenceEquals(popup.PlacementTarget, tab))
        {
            return;
        }

        popup.PlacementTarget = tab;

        // A new target alone does not move an open popup; a change of its offset makes it place
        // itself again.
        var offset = popup.HorizontalOffset;
        popup.HorizontalOffset = offset + 1;
        popup.HorizontalOffset = offset;
    }

    // ---- the card of limits ----

    private void WireLimitsCard()
    {
        _limitsOpen.Tick += (_, _) =>
        {
            _limitsOpen.Stop();
            OpenLimits();
        };
        _limitsClose.Tick += (_, _) =>
        {
            _limitsClose.Stop();
            var onTab = _limitsFor is { } name && _environmentTabs.TryGetValue(name, out var tab) && tab.IsMouseOver;
            if (!onTab && _limitsPopup.Child?.IsMouseOver != true)
            {
                CloseLimits();
            }
        };
    }

    /// The mouse came on the tab of an environment: its card opens after a moment, or at once when
    /// the card of another one is open already.
    private void HoverLimits(string environment)
    {
        _limitsClose.Stop();
        var moved = _limitsFor != environment;
        _limitsFor = environment;
        if (_limitsPopup.IsOpen)
        {
            if (moved)
            {
                OpenLimits();
            }

            return;
        }

        _limitsOpen.Stop();
        _limitsOpen.Start();
    }

    private void OpenLimits()
    {
        if (_limitsFor is not { } name || !_environmentTabs.TryGetValue(name, out var tab) || LimitsAsked?.Invoke(name) is not { } limits || _view is not { } view)
        {
            return;
        }

        var chosen = name == view.Environment;
        var signal = chosen ? SignalOf(view) : WindowSignal.Quiet;
        var card = LimitCard.Build(limits, LimitCard.WidthFor(ActualWidth - 24), signal, environment => SignInAsked?.Invoke(environment));
        card.LayoutTransform = PopupZoom.Of(this);
        card.Margin = UnderBar;
        card.MouseLeave += (_, _) => _limitsClose.Start();
        card.MouseEnter += (_, _) => _limitsClose.Stop();
        _limitsPopup.PlacementTarget = tab;
        _limitsPopup.Child = card;
        if (!_limitsPopup.IsOpen)
        {
            Motion.OpenPopup(_limitsPopup, card, above: false);
        }
    }

    private void CloseLimits()
    {
        _limitsOpen.Stop();
        _limitsClose.Stop();
        _limitsPopup.IsOpen = false;
        _limitsPopup.Child = null;
    }

    /// For --try-title-tabs: the tab of an environment or a section as drawn now, and the card.
    internal FrameworkElement? EnvironmentTabForCheck(string environment) => _environmentTabs.GetValueOrDefault(environment);

    internal FrameworkElement? SectionTabForCheck(OfficePage page) => _sectionTabs.GetValueOrDefault(page);

    internal bool LimitsOpenForCheck => _limitsPopup.IsOpen;

    /// The card stands on the tab of its environment that the bar shows now, not on one drawn before.
    internal bool LimitsOnTabForCheck(string environment) =>
        _environmentTabs.TryGetValue(environment, out var tab) && ReferenceEquals(_limitsPopup.PlacementTarget, tab) && tab.IsVisible;

    internal bool ListPopupOpenForCheck => _listPopup.IsOpen;

    internal bool SearchShownForCheck => _search.Visibility == Visibility.Visible;

    internal bool SearchLitForCheck => _searchLit.Visibility == Visibility.Visible;

    // ---- the list of a narrow window ----

    /// The column of sessions grows or shrinks to its new width; the terminal follows its edge.
    private void SlideList(double width)
    {
        // The window is drawn again on every event: only a new width starts the slide.
        if (width == _listTarget && !double.IsNaN(_list.Width))
        {
            return;
        }

        _listTarget = width;
        _list.ClipToBounds = true;
        var from = double.IsNaN(_list.Width) ? width : _list.ActualWidth;
        if (from == width || !Motion.IsOn || !IsLoaded)
        {
            _list.BeginAnimation(WidthProperty, null);
            _list.Width = width;
            return;
        }

        var slide = new System.Windows.Media.Animation.DoubleAnimation(from, width, Motion.Settle) { EasingFunction = Motion.Standard };
        slide.Completed += (_, _) =>
        {
            _list.BeginAnimation(WidthProperty, null);
            _list.Width = width;
        };
        _list.BeginAnimation(WidthProperty, slide);
    }

    /// The gear of the project's icon set, at 16 with the line of the window, as the search and the
    /// sections beside it (D-512, mock-dash).
    private static FrameworkElement GearIcon() => Glyph.Draw(Tokens.Get<Geometry>("GearPath"), GlyphSize.Medium, "Muted");

    /// Ctrl+B in a narrow window: the list has no column there, so it opens under the tab of its
    /// environment, or closes. False in a wide window, where Ctrl+B folds the column.
    public bool ToggleListUnderTab()
    {
        if (!_narrow)
        {
            return false;
        }

        if (_view?.Tabs.FirstOrDefault(tab => tab.Selected) is { } chosen && _environmentTabs.TryGetValue(chosen.Name, out var tab))
        {
            _listPopup.PlacementTarget = tab;
            PopupZoom.Fit(_listPopup);
            ToggleListPopup();
        }

        return true;
    }

    /// The list of a narrow window under its tab: opened with the pop-in, closed at once.
    private void ToggleListPopup()
    {
        if (_listPopup.IsOpen || _listPopup.Child is not FrameworkElement list)
        {
            _listPopup.IsOpen = false;
            return;
        }

        Motion.OpenPopup(_listPopup, list, above: false);
    }
}
