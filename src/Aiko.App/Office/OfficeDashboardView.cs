using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The dashboard, the section of the title bar (D-549, D-550): what was done, laid by time in flat
/// bars of deck colours. «неделя» has a column per day from Monday to Sunday with a division per card
/// closed that day, and over it the line of the summary: the plan, the norm of today, the limits and
/// who waits (D-615). «90 дней» has a column per month with a division per release shipped that
/// month. The biggest deck stands at the bottom of every column, in one order for the whole window.
/// The window rolls: ← a week or a month back, → forward up to this one. A click selects a day, a
/// division or a deck; the rest fades and the panel at the right shows the selected (DashSelection);
/// without a selection there is no panel (D-595). «сделано · расход» in the head, V, turns it to
/// Spend: the spend of the agents in tokens, its cuts in the panel.
sealed class OfficeDashboardView : OfficeView
{
    /// The room between two columns of days and months, and between two parts of the summary. The
    /// mockup has 22 there; the scale of spaces has 20 (release Cyberlution).
    private static double ColumnGap => Tokens.Get<double>("Space20");

    /// The room between two columns of 30 days.
    private static double TightGap => Tokens.Get<double>("Space4");

    /// The room before the sign of those who wait.
    private static double MarkGap => Tokens.Get<double>("Space4");

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly StageSplit _split;
    private readonly PlanLook _look;

    private DashScale _scale = TryScale;
    private bool _spend = TrySpend;

    /// The bars of the columns as drawn last: the column of decks lights a deck in them.
    private readonly List<FlatBar> _bars = [];
    private int _back = TryBack;
    private DashPick? _pick;
    private DashBoard _board = null!;

    public OfficeDashboardView(OfficeScene scene)
        : base(scene)
    {
        _split = new StageSplit(Pane.Dashboard, scene.Panes);
        _split.Dismissed += ClearSelection;
        _split.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
            {
                FitPanel();
            }
        };
        _look = new PlanLook(Scene.Stores);
        var screen = new DockPanel { LastChildFill = true };
        screen.Children.Add(_split);
        _root.Children.Add(screen);
        _root.Loaded += (_, _) => Scene.PreviewKeyDown += OnKey;
        _root.Unloaded += (_, _) => Scene.PreviewKeyDown -= OnKey;
        _pick = TryPick is { } door ? Door(door) : null;
        _lit = TryLight is { } code ? new DeckId("", code) : null;
    }

    /// For a picture of the checks: the scale, how far back the window stands, and what is
    /// selected, as «column:6», «card:Aiko:592», «release:Work:64» or «deck:SL».
    internal static DashScale TryScale { get; set; }

    internal static int TryBack { get; set; }

    internal static string? TryPick { get; set; }

    internal static bool TrySpend { get; set; }

    /// A deck in the light, as if the pointer stood on it in the column of decks.
    internal static string? TryLight { get; set; }

    public override FrameworkElement Root => _root;

    public override OfficeLens? Lens => _spend ? OfficeLens.Spend : OfficeLens.Dashboard;

    /// Done in the window of each deck, or its share of the spend (D-595). Aiko keeps no journal
    /// of spend yet (AIKO-602), so Spend weighs nothing.
    public override IReadOnlyDictionary<DeckId, string>? Weights =>
        _spend ? DeckWeights.OfSpend(SpendBoard.ByDeck(_spendCounts ?? [], OfficeStore.Today, Days)) : DeckWeights.OfDashboard(_board);

    public override void Light(DeckId? deck)
    {
        _lit = deck;
        foreach (var bar in _bars)
        {
            bar.Spot(deck?.Code);
        }
    }

    /// The deck under the pointer in the column: a redraw keeps its light.
    private DeckId? _lit;

    public override StageSplit Split => _split;

    /// A card in the week, a release in the quarter.
    protected internal override OfficeWork? Selected => DashSelection.Openable(_pick) is { } key
        ? new OfficeWork(Scene.StoreOf(key.Environment), _scale == DashScale.Week ? WorkKind.Card : WorkKind.Release, key.Number)
        : null;

    private IReadOnlyList<DashOffice> Offices =>
        [.. Scene.Stores.Select(store => new DashOffice(store.Environment.Name, store.Office, store.Archive))];

    public override void Refresh() => Draw();

    private void Draw()
    {
        var now = OfficeStore.Now;
        var offices = Offices;
        _board = OfficeDashboard.Board(offices, _scale, _back, now);
        _bars.Clear();
        if (_spend)
        {
            DrawSpend(now);
            return;
        }

        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true };
        var head = Head();
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
        if (DashSummary.Shown(_board))
        {
            var summary = Summary(now);
            DockPanel.SetDock(summary, Dock.Top);
            stage.Children.Add(summary);
        }

        if (_board.Count == 0 && !OfficeDashboard.Started(offices))
        {
            // An Office with nothing done yet says what comes here, not only zeros (D-602).
            var empty = OfficeParts.Empty(_scale == DashScale.Week ? Strings.DashEmptyWeekBoard : Strings.DashEmptyQuarterBoard, new Thickness(OfficeParts.Gutter, Tokens.Get<double>("Space12"), OfficeParts.Gutter, 0));
            DockPanel.SetDock(empty, Dock.Top);
            stage.Children.Add(empty);
        }

        stage.Children.Add(Columns());
        var ground = new Border { Background = Brushes.Transparent, Child = stage };

        // A click on empty space of the picture clears the selection.
        ground.MouseLeftButtonUp += (_, e) =>
        {
            if (!e.Handled)
            {
                Select(null);
            }
        };
        _split.Stage = ground;

        // The panel comes with a selection only (D-595): a day or a deck as its list, a card or a
        // release as itself.
        var panel = new DashPanel(_look, offices, Select);
        _split.Panel = PanelPage() ?? (_pick is null ? null : panel.Show(_board, _pick));
        FitPanel();
        DrawKeys();
    }

    /// In a narrow window a selection gives the panel the whole stage; Esc brings the columns back.
    /// Spend always has its panel beside the columns.
    private void FitPanel() =>
        _split.PanelOnly = !_spend && DashSelection.PanelOnly(_split.Panel is not null, _split.ActualWidth, Scene.Panes.Saved(Pane.Dashboard));

    /// «НЕДЕЛЯ 7–13 ДЕКАБРЯ  сделано 46» or «ВЫПУЩЕНО ЗА 90 ДНЕЙ  16 релизов · октябрь — декабрь»,
    /// then «[сделано] расход» and the scale.
    private StageTop Head()
    {
        var count = _board.Count;
        var (title, words) = _scale == DashScale.Week
            ? (string.Format(CultureInfo.CurrentCulture, Strings.DashWeekOf, DateWords.Days(_board.First, _board.Last)), string.Format(CultureInfo.CurrentCulture, Strings.DashDoneCount, count))
            : (Strings.DashShippedQuarter, OfficeLook.Counted(count, Strings.DashReleasesOne, Strings.DashReleasesFew, Strings.DashReleasesMany)
                + " · " + DashLook.Month(_board.First) + " — " + DashLook.Month(_board.Last));
        var scale = new BracketChoice([Strings.DashScaleThisWeek, Strings.DashScaleQuarter], (int)_scale);
        scale.Picked += index => Rescale((DashScale)index);
        return Top(title, Whole(words), scale);
    }

    /// The top of the stage: the head, its quiet words, the view and the scale (StageTop).
    private StageTop Top(string title, string words, BracketChoice scale)
    {
        var quiet = PlanLook.Small(words, "QuietText");
        quiet.TextWrapping = TextWrapping.Wrap;

        // Two choices stand twice as far apart as the other parts of the top, as in the mockup, and go to a
        // new line together: one of them at the right edge and the other at the left read as two things.
        var choices = new StageTop { Apart = scale, Children = { ViewChoice(), scale } };
        return new StageTop { Grow = quiet, Margin = OfficeParts.Head, Children = { new Head { Text = title, Small = true }, quiet, choices } };
    }

    /// The words keep together on a line: it breaks at a dash or a point, not inside «сделано 73».
    private static string Whole(string words) => words.Replace(' ', '\u00A0').Replace("–", "\u2060–\u2060", StringComparison.Ordinal).Replace("\u00A0\u2060–\u2060\u00A0", "\u00A0– ", StringComparison.Ordinal).Replace("\u00A0·\u00A0", "\u00A0· ", StringComparison.Ordinal);

    /// «в плане 41   сегодня взято 14, свободно 6   Personal 31%   ждёт ответа ? 1» (D-615). A limit
    /// takes the colour of its step, a day past the norm the colour of waiting. A click on who waits
    /// opens that session.
    private WrapPanel Summary(DateTimeOffset now)
    {
        var plan = OfficePlan.Board([.. Scene.Stores.Select(store => new PlanOffice(store.Environment.Name, store.Office))], PlanScale.Day, OfficeStore.Today);
        var sessions = Scene.Live.Sessions();
        var line = new WrapPanel { Margin = new Thickness(OfficeParts.Gutter, 0, OfficeParts.Gutter, 0) };
        foreach (var part in DashSummary.Parts(plan, [.. Scene.Stores.Select(store => (store.Environment.Name, Scene.LimitOf(store.Environment.Name)?.Percent))], sessions))
        {
            line.Children.Add(Part(part, sessions, now));
        }

        return line;
    }

    private FrameworkElement Part(DashPart part, SessionCounts sessions, DateTimeOffset now)
    {
        var words = PlanLook.Small(part.Kind == DashPartKind.Waiting ? part.Words : part.Words + " ", "Muted");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, ColumnGap, 0), Background = Brushes.Transparent };
        row.Children.Add(words);
        if (part.Kind == DashPartKind.Waiting)
        {
            var (mark, number) = SignMark.Counted(StateSigns.OfSession(TerminalActivity.Waiting));
            number.Text = part.Value;
            mark.Margin = new Thickness(MarkGap, 0, 0, 0);
            row.Children.Add(mark);
            if (sessions.FirstWaiting is { } session)
            {
                row.Cursor = Cursors.Hand;
                Widgets.FadeOnHover(row, words, "Muted");
                PlanLook.OnClick(row, () => Scene.OpenSession(session));
            }

            return row;
        }

        var tone = part.Over ? "Caution" : LimitSteps.Token(BranchChips.Tone(part.Percent));
        if (part.Environment is { } environment)
        {
            var limit = Scene.LimitOf(environment);
            row.ToolTip = DashWaiting.Limit(environment, limit, now).Text;
            if (AgentSign.Draw(limit?.Agent ?? "", tone) is { } sign)
            {
                sign.Margin = new Thickness(0, 0, MarkGap, 0);
                row.Children.Add(sign);
            }
        }

        row.Children.Add(PlanLook.Small(part.Value, tone));

        return row;
    }

    /// «[сделано] расход» left of the scale (D-595): V turns it.
    private BracketChoice ViewChoice()
    {
        var view = new BracketChoice([Strings.DashViewDone, Strings.DashViewSpend], _spend ? 1 : 0);
        view.Picked += index => Turn(index == 1);
        return view;
    }

    /// Done work or spend: the selection and the window of the other view do not come along.
    private void Turn(bool spend)
    {
        if (spend == _spend)
        {
            return;
        }

        if (spend)
        {
            ReadSpend();
        }

        _spend = spend;
        _pick = null;
        _split.FadeNext();
        Draw();
        Scene.ShowLegend();
    }

    /// Spend (D-595, AIKO-602): the head with the same two choices, and the tokens of the agents by
    /// day. Aiko keeps no journal of spend yet, so the picture says so and the panel has the limits
    /// of the environments, the one spend Aiko knows.
    private void DrawSpend(DateTimeOffset now)
    {
        _spendCounts ??= SpendScan.Load(Scene.Stores.Select(store => store.Environment), OfficeStore.Today);
        var view = SpendBoard.View(_spendCounts, OfficeStore.Today, Days, _spendEnvironment);
        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true };
        var window = new BracketChoice([Strings.DashScaleWeek, Strings.DashSpendScaleMonth], (int)_scale);
        window.Picked += index => Rescale((DashScale)index);
        var head = Top(SpendTitle, "", window);
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
        if (view.Empty)
        {
            stage.Children.Add(OfficeParts.Empty(_readingSpend ? Strings.SpendReading : Strings.DashSpendEmpty, new Thickness(OfficeParts.Gutter, Tokens.Get<double>("Space12"), OfficeParts.Gutter, 0)));
        }
        else
        {
            stage.Children.Add(SpendColumns(view));
        }

        _split.Stage = stage;
        var accounts = Scene.Stores.Select(store => (store.Environment.Name, Accounts: (IReadOnlyList<AccountView>)[.. Scene.Live.Limits(store.Environment.Name).Select(limit => AccountView.For(limit, now))])).ToList();
        _split.Panel = DashPanel.Spend(accounts, view, _look, Release, PickSpendEnvironment);
        FitPanel();
        DrawKeys();
    }

    private IReadOnlyList<SpendCount>? _spendCounts;
    private string? _spendEnvironment;
    private bool _readingSpend;

    private int Days => _scale == DashScale.Week ? 7 : 30;

    /// The journals of Claude Code read from where they stopped, off the window's thread; the picture
    /// is drawn again with what came (D-556).
    private void ReadSpend()
    {
        if (_readingSpend)
        {
            return;
        }

        _readingSpend = true;
        var settings = SettingsStore.LoadEnvironments();
        _ = SpendScan.RunAsync(settings).ContinueWith(_ => Scene.Dispatcher.BeginInvoke(() =>
        {
            _readingSpend = false;
            _spendCounts = null;
            if (_spend)
            {
                Draw();
                Scene.ShowLegend();
            }
        }), TaskScheduler.Default);
    }

    /// A click on an environment picks it, and the numbers become its shares; a click on the
    /// picked one brings both back.
    private void PickSpendEnvironment(string environment)
    {
        _spendEnvironment = _spendEnvironment == environment ? null : environment;
        Draw();
    }

    /// The name of a release and its own deck, from the Office of its environment; the deck that spent
    /// most on it when the Office has no such release.
    private (string Name, string? Deck) Release(SpendRow row)
    {
        var release = Scene.Stores.FirstOrDefault(store => store.Environment.Name == row.Environment)?.Office
            .FindRelease(int.Parse(row.Name, CultureInfo.InvariantCulture));
        return (release?.Name ?? row.Name, release?.Deck ?? row.Deck);
    }

    /// How far the words of a narrow column of the spend may stand out of it.
    private const double Overhung = 40;

    /// The days side by side: over each the weight of the day, the bar of its decks from the bottom
    /// up, the biggest deck lowest, and the day under it. «30 дней» names only Mondays and today. A
    /// part is its share of the tallest day on whole pixels (DashHeights).
    private DashPlot SpendColumns(SpendView view)
    {
        var most = Math.Max(view.Days.Max(day => day.Total), 1);
        var seven = Days == 7;
        var columns = new List<FrameworkElement>();
        var bars = new List<(FlatBar Bar, SpendDay Day)>();
        for (var index = 0; index < view.Days.Count; index++)
        {
            var day = view.Days[index];
            var column = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var last = index == view.Days.Count - 1;
            // The number and the day may stand wider than a narrow column of 30 days: they overhang it,
            // the last ones to the left, as nothing is drawn right of the last column.
            void Overhang(TextBlock words, double above, double under)
            {
                var left = last && !seven;
                words.HorizontalAlignment = left ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                words.Margin = new Thickness(left ? -Overhung : 0, above, left ? 0 : -Overhung, under);
                column.Children.Add(words);
            }

            Overhang(PlanLook.Small(day.Total > 0 && (seven || last) ? SpendBoard.Short(day.Total, view) : " ", "Muted"), 0, Tokens.Get<double>("Space4"));
            var bar = new FlatBar { Orientation = Orientation.Vertical, Height = FlatBar.EmptyLine };
            bar.Show([]);
            if (day.Total > 0)
            {
                bars.Add((bar, day));
            }

            // The column of decks lights the spend of a deck as it lights the done cards (D-595).
            _bars.Add(bar);
            column.Children.Add(bar);
            var named = SpendBoard.Named(day.Day, view.Days[^1].Day, Days);
            Overhang(PlanLook.Small(named ? (seven ? DashLook.Day(day.Day) : day.Day.Day.ToString(CultureInfo.CurrentCulture)) : " ", last ? "Muted" : "QuietText"), Tokens.Get<double>("Space6"), 0);
            columns.Add(column);
        }

        return new DashPlot(columns, seven ? ColumnGap : TightGap, seven ? DashHeights.LeastColumn : 0, (zone, screen) =>
        {
            var gap = DashHeights.Gap(FlatBar.Gap, screen);
            foreach (var (bar, day) in bars)
            {
                // A division is as wide as its height, so the bar lays every part on its own whole pixels.
                var parts = day.Parts.Select(part => (Part: part, Height: DashHeights.Part(zone, part.Weight / most, screen))).ToList();
                bar.Height = parts.Sum(p => p.Height) + (gap * (parts.Count - 1));
                bar.Show([.. parts.Select(p => new FlatDivision(
                    _look.BarBrush(p.Part.Deck),
                    StepBars.Levels - 1,
                    p.Height,
                    Tip: _look.DeckName(p.Part.Deck ?? "") + " · " + SpendBoard.Words(p.Part.Weight, view),
                    Group: p.Part.Deck)).Reverse()]);
                if (_lit is not null)
                {
                    bar.Spot(_lit.Code, animate: false);
                }
            }
        });
    }

    private string SpendTitle => _scale == DashScale.Week ? Strings.DashSpendWeek : Strings.DashSpendMonth;

    /// The columns side by side, standing on the foot of the zone and growing with its height.
    private DashPlot Columns()
    {
        var most = _board.Columns.Max(column => column.Count);
        var bars = new List<(FlatBar Bar, int Count)>();
        var columns = _board.Columns.Select(column => Column(column, bars)).ToList();
        return new DashPlot(columns, ColumnGap, DashHeights.LeastColumn, (zone, screen) =>
        {
            var gap = DashHeights.Gap(FlatBar.Gap, screen);
            var division = DashHeights.Division(zone, most, _scale, screen, gap);
            foreach (var (bar, count) in bars)
            {
                bar.Height = (count * division) + (gap * (count - 1));
            }
        });
    }

    /// A column: its number, its bar from the bottom up and its label.
    private FrameworkElement Column(DashColumn column, List<(FlatBar Bar, int Count)> bars)
    {
        var picked = _pick is { Kind: DashPickKind.Column } pick && pick.Column == column.Index;
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        var count = PlanLook.Small(DashSelection.CountText(_pick, column), picked ? "Ink" : "Muted");
        count.Margin = new Thickness(0, 0, 0, Tokens.Get<double>("Space4"));
        panel.Children.Add(count);
        var bar = Bar(column);
        if (column.Count > 0)
        {
            bars.Add((bar, column.Count));
        }

        panel.Children.Add(bar);
        panel.Children.Add(Label(column, picked));
        return panel;
    }

    /// The divisions of a column from the bottom up: the biggest deck lowest, one division for one
    /// card, one step between all of them. An empty column is a grey line.
    private FlatBar Bar(DashColumn column)
    {
        if (column.Count == 0)
        {
            var empty = new FlatBar { Height = FlatBar.EmptyLine };
            empty.Show([]);
            return empty;
        }

        var items = column.Items;
        var divisions = column.Bar
            .Select(block => new FlatDivision(
                _look.BarBrush(block.Group),
                block.Level,
                Dim: !DashSelection.Lit(_pick, column, block),
                Tip: OfficeDashboard.Tip(block.Item is { } at ? [items[at].Title] : [], _look.DeckName(block.Group!)),
                Tag: block,
                Group: block.Group))
            .Reverse()
            .ToList();
        var bar = new FlatBar { Orientation = Orientation.Vertical, Cursor = Cursors.Hand };
        bar.Show(divisions);
        _bars.Add(bar);
        if (_lit is not null)
        {
            bar.Spot(_lit.Code, animate: false);
        }
        bar.DivisionClicked += clicked => Select(DashSelection.OfBlock(column, (BarBlock)clicked.Tag!));
        bar.MouseLeftButtonUp += (_, e) => e.Handled = true;
        return bar;
    }

    /// «вс 30» or «декабрь · идёт»: quiet, today muted, the selected in brackets and ink. A click
    /// selects the column; a day that has not come has nothing to select.
    private FrameworkElement Label(DashColumn column, bool picked)
    {
        var words = _scale == DashScale.Week
            ? DashLook.Day(column.Day)
            : column.Now ? string.Format(CultureInfo.CurrentCulture, Strings.PlanMonthNow, DashLook.Month(column.Day)) : DashLook.Month(column.Day);
        var tone = picked ? "Ink" : column.Now ? "Muted" : "QuietText";
        var label = PlanLook.Small(BracketChoice.Bracketed(words, picked), tone);
        if (_scale == DashScale.Week)
        {
            // Beside an open panel «[чт 10]» is wider than its column: it goes on into the gap.
            label.Margin = new Thickness(0, 0, -ColumnGap, 0);
        }
        else
        {
            label.TextTrimming = TextTrimming.CharacterEllipsis;
        }

        if (column.Ahead)
        {
            return new Border { Padding = new Thickness(0, Tokens.Get<double>("Space6"), 0, 0), Child = label };
        }

        var holder = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Padding = new Thickness(0, Tokens.Get<double>("Space6"), 0, 0), Child = label };
        if (!picked)
        {
            var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush(tone)).Color);
            label.Foreground = ink;
            Widgets.FadeOnHover(holder, ink, tone, "Ink");
        }

        PlanLook.OnClick(holder, () => Select(DashPick.OfColumn(column.Index)));
        return holder;
    }

    private void Select(DashPick? pick)
    {
        _split.FadeNext();
        _pick = pick is null ? null : DashSelection.Toggle(_pick, pick);
        Draw();
    }

    /// ↑↓: the neighbour card or release of the window, day by day, set and not toggled.
    protected override void Step(int step)
    {
        _split.FadeNext();
        _pick = BoardStep.Dash(_board, _pick, step);
        Draw();
    }

    private void Rescale(DashScale scale)
    {
        if (scale == _scale)
        {
            return;
        }

        _split.FadeNext();
        _scale = scale;
        _back = 0;
        _pick = null;
        Draw();
    }

    /// ← and →: the window steps a week or a month, and the selection goes with the old window.
    private void Roll(int step)
    {
        var back = OfficeDashboard.Roll(_back, step);
        if (back == _back)
        {
            return;
        }

        _split.FadeNext();
        _back = back;
        _pick = null;
        Draw();
    }

    private static readonly InputAction[] Offered =
        [InputAction.ToSession, InputAction.SpendView, InputAction.SwitchView, InputAction.Earlier, InputAction.Later, InputAction.Open, InputAction.Back, InputAction.Search];

    private Action KeyRun(string key) => Run(InputMap.ActionOf(key, Offered));

    private Action Run(InputAction? action) => action switch
    {
        InputAction.ToSession => () => EnterSession(),
        InputAction.SpendView => () => Turn(!_spend),
        InputAction.Back when _spend => () => Turn(false),
        InputAction.SwitchView => () => Rescale(_scale == DashScale.Week ? DashScale.Quarter : DashScale.Week),
        InputAction.Earlier => () => Roll(1),
        InputAction.Later => () => Roll(-1),
        InputAction.Open => Open,
        InputAction.Back => () => Select(null),
        _ => () => Scene.Go(new OfficePlace(OfficePage.Search)),
    };

    /// The pairs of the card or release in the panel, or the keys of the dashboard (D-579).
    protected override void DrawKeys() =>
        Keys.Show(PageKeys(_split.Panel as OfficeDocumentPage) ?? Scene.Keys(_spend ? DashSelection.SpendKeys() : DashSelection.Keys(_board, _pick, SessionRuns), pair => new KeyAction(pair, KeyRun(pair.Key))));

    protected override void ClearSelection()
    {
        _pick = null;
        Draw();
    }

    /// Enter opens the selected card or release on its deck (D-579).
    private void Open()
    {
        if (DashSelection.Openable(_pick) is { } key)
        {
            var store = Scene.StoreOf(key.Environment);
            if (_scale == DashScale.Week)
            {
                Scene.OpenCard(store, key.Number);
            }
            else
            {
                Scene.OpenRelease(store, key.Number);
            }
        }
    }

    /// Tab changes the scale, the arrows roll the window, Enter opens, Esc clears the selection;
    /// with nothing selected Esc goes on to the window, which goes back a screen.
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.OriginalSource is TextBox)
        {
            return;
        }

        // The card or release in the panel hears its keys first (D-579).
        if (PageKey(e, _split.Panel as OfficeDocumentPage) || StepKey(e))
        {
            e.Handled = true;
            return;
        }

        // Every other key is a pair of the line: what it offers runs, nothing else (D-609).
        e.Handled = Keys.Press(e);
    }

    /// The selection of a door of the checks.
    private static DashPick? Door(string door) => door.Split(':') switch
    {
        ["card" or "release", var environment, var number] when int.TryParse(number, out var n) => DashPick.OfItem(new PlanKey(environment, n)),
        ["deck", var deck] => DashPick.OfDeck(deck),
        ["column", var column] when int.TryParse(column, out var c) => DashPick.OfColumn(c),
        _ => null,
    };
}
