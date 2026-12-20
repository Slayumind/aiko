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
    /// The room between two columns, the page edge of the stage, and the tallest column.
    private const double ColumnGap = 22;
    private static double Edge => OfficeParts.Gutter;
    private const double Tallest = 300;

    /// The room between two parts of the summary.
    private const double PartGap = 22;

    /// The room before the sign of those who wait.
    private const double MarkGap = 4;

    /// The height of one division: the most a day or a month has decides it, between these.
    private const double LeastDivision = 6;
    private const double DayDivision = 22;
    private const double MonthDivision = 30;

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

        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true, Margin = OfficeParts.Head };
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
            var empty = OfficeParts.Empty(_scale == DashScale.Week ? Strings.DashEmptyWeekBoard : Strings.DashEmptyQuarterBoard, new Thickness(0, 12, 0, 0));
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
        DrawKeys();
    }

    /// «Неделя 7–13 декабря · сделано 46» or «Выпущено за 90 дней · 16
    /// релизов · октябрь — декабрь», and the scale at the right.
    private FrameworkElement Head()
    {
        var line = new DockPanel { VerticalAlignment = VerticalAlignment.Top };
        var scale = new BracketChoice([Strings.DashScaleThisWeek, Strings.DashScaleQuarter], (int)_scale) { VerticalAlignment = VerticalAlignment.Top };
        scale.Picked += index => Rescale((DashScale)index);
        DockPanel.SetDock(scale, Dock.Right);
        line.Children.Add(scale);
        line.Children.Add(ViewChoice());

        var count = _board.Count;
        var (title, words) = _scale == DashScale.Week
            ? (string.Format(CultureInfo.CurrentCulture, Strings.DashWeekOf, DateWords.Days(_board.First, _board.Last)), string.Format(CultureInfo.CurrentCulture, Strings.DashDoneCount, count))
            : (Strings.DashShippedQuarter, OfficeLook.Counted(count, Strings.DashReleasesOne, Strings.DashReleasesFew, Strings.DashReleasesMany)
                + " · " + DashLook.Month(_board.First) + " — " + DashLook.Month(_board.Last));
        // One text of both: beside an open panel it goes on in a second line and is never cut.
        var text = PlanLook.Body("", "QuietText");
        text.TextWrapping = TextWrapping.Wrap;
        text.Margin = new Thickness(0, 0, 8, 0);
        text.Inlines.Add(new Run(Whole(title)) { Foreground = Tokens.Brush("Ink"), FontWeight = FontWeights.Medium });
        text.Inlines.Add(new Run("  " + Whole(words)));
        line.Children.Add(text);
        return line;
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
        var line = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (var part in DashSummary.Parts(plan, [.. Scene.Stores.Select(store => (store.Environment.Name, Scene.LimitOf(store.Environment.Name)?.Percent))], sessions))
        {
            line.Children.Add(Part(part, sessions, now));
        }

        return line;
    }

    private FrameworkElement Part(DashPart part, SessionCounts sessions, DateTimeOffset now)
    {
        var words = PlanLook.Small(part.Kind == DashPartKind.Waiting ? part.Words : part.Words + " ", "Muted");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, PartGap, 0), Background = Brushes.Transparent };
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
                sign.Margin = new Thickness(0, 0, 4, 0);
                row.Children.Add(sign);
            }
        }

        row.Children.Add(PlanLook.Small(part.Value, tone));

        return row;
    }

    /// «[сделано] расход» left of the scale (D-595): V turns it.
    private BracketChoice ViewChoice()
    {
        var view = new BracketChoice([Strings.DashViewDone, Strings.DashViewSpend], _spend ? 1 : 0) { Margin = new Thickness(0, 0, 28, 0), VerticalAlignment = VerticalAlignment.Top };
        view.Picked += index => Turn(index == 1);
        DockPanel.SetDock(view, Dock.Right);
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
        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true, Margin = OfficeParts.Head };
        var head = new DockPanel { VerticalAlignment = VerticalAlignment.Top };
        var window = new BracketChoice([Strings.DashScaleWeek, Strings.DashSpendScaleMonth], (int)_scale) { VerticalAlignment = VerticalAlignment.Top };
        window.Picked += index => Rescale((DashScale)index);
        DockPanel.SetDock(window, Dock.Right);
        head.Children.Add(window);
        head.Children.Add(ViewChoice());
        head.Children.Add(Widgets.Text(SpendTitle, "TextBody", "Ink", FontWeights.Medium));
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
        if (view.Empty)
        {
            stage.Children.Add(OfficeParts.Empty(_readingSpend ? Strings.SpendReading : Strings.DashSpendEmpty, new Thickness(0, 12, 0, 0)));
        }
        else
        {
            stage.Children.Add(SpendColumns(view));
        }

        _split.Stage = stage;
        var accounts = Scene.Stores.Select(store => (store.Environment.Name, Accounts: (IReadOnlyList<AccountView>)[.. Scene.Live.Limits(store.Environment.Name).Select(limit => AccountView.For(limit, now))])).ToList();
        _split.Panel = DashPanel.Spend(SpendTitle, accounts, view, _look, ReleaseName, PickSpendEnvironment);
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

    /// «AIKO · Harness for two»: the deck and the name of the release from its Office.
    private string ReleaseName(SpendRow row) =>
        _look.DeckName(row.Deck ?? "") + " · " + (Scene.Stores.Select(store => store.Office).FirstOrDefault(office => office.FindDeck(row.Deck) is not null)
            ?.FindRelease(int.Parse(row.Name, CultureInfo.InvariantCulture))?.Name ?? row.Name);

    /// The days side by side: over each the weight of the day, the bar of its decks from the bottom
    /// up, the biggest deck lowest, and the day under it. «30 дней» names only Mondays and today.
    private Grid SpendColumns(SpendView view)
    {
        var most = Math.Max(view.Days.Max(day => day.Total), 1);
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Bottom };
        var gap = Days == 7 ? ColumnGap : 4;
        for (var index = 0; index < view.Days.Count; index++)
        {
            if (index > 0)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var day = view.Days[index];
            var column = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            var last = index == view.Days.Count - 1;
            // The number and the day may stand wider than a narrow column of 30 days: they overhang it.
            var count = PlanLook.Small(day.Total > 0 && (Days == 7 || last) ? SpendBoard.Short(day.Total, view) : " ", "Muted");
            count.Margin = new Thickness(0, 0, -40, 4);
            column.Children.Add(count);
            var bar = new FlatBar
            {
                Orientation = Orientation.Vertical,
                Height = day.Total <= 0 ? FlatBar.EmptyLine : Math.Max(FlatBar.EmptyLine, Math.Round(Tallest * day.Total / most)),
            };
            bar.Show([.. day.Parts.Select(part => new FlatDivision(
                part.Deck is { } code ? Brush(code) : Tokens.Brush("Muted"),
                StepBars.Levels - 1,
                part.Weight,
                Tip: _look.DeckName(part.Deck ?? "") + " · " + SpendBoard.Words(part.Weight, view),
                Group: part.Deck)).Reverse()]);
            // The column of decks lights the spend of a deck as it lights the done cards (D-595).
            _bars.Add(bar);
            if (_lit is not null)
            {
                bar.Spot(_lit.Code, animate: false);
            }

            column.Children.Add(bar);
            var named = Days == 7 || last || day.Day.DayOfWeek == DayOfWeek.Monday;
            var label = PlanLook.Small(named ? (Days == 7 ? DashLook.Day(day.Day) : day.Day.Day.ToString(CultureInfo.CurrentCulture)) : " ", last ? "Muted" : "QuietText");
            label.Margin = new Thickness(0, 6, -40, 0);
            column.Children.Add(label);
            Grid.SetColumn(column, index * 2);
            grid.Children.Add(column);
        }

        return grid;
    }

    private string SpendTitle => _scale == DashScale.Week ? Strings.DashSpendWeek : Strings.DashSpendMonth;

    /// The columns side by side, standing on one line at the bottom of the stage.
    private Grid Columns()
    {
        var most = _board.Columns.Max(column => column.Count);
        var division = DivisionHeight(most);
        var grid = new Grid { VerticalAlignment = VerticalAlignment.Bottom };
        foreach (var column in _board.Columns)
        {
            if (column.Index > 0)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ColumnGap) });
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var element = Column(column, division);
            Grid.SetColumn(element, column.Index * 2);
            grid.Children.Add(element);
        }

        return grid;
    }

    /// As the mockup: the tallest column fills 300 at most, a division is 6 to 22 high in days and
    /// to 30 in months.
    private double DivisionHeight(int most)
    {
        var fit = Math.Floor((Tallest - (FlatBar.Gap * (Math.Max(1, most) - 1))) / Math.Max(1, most));
        return Math.Max(LeastDivision, Math.Min(_scale == DashScale.Week ? DayDivision : MonthDivision, fit));
    }

    /// A column: its number, its bar from the bottom up and its label.
    private FrameworkElement Column(DashColumn column, double division)
    {
        var picked = _pick is { Kind: DashPickKind.Column } pick && pick.Column == column.Index;
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        var count = PlanLook.Small(DashSelection.CountText(_pick, column), picked ? "Ink" : "Muted");
        count.Margin = new Thickness(0, 0, 0, 4);
        panel.Children.Add(count);
        panel.Children.Add(Bar(column, division));
        panel.Children.Add(Label(column, picked));
        return panel;
    }

    /// The divisions of a column from the bottom up: the biggest deck lowest. An empty column is a
    /// grey line of 2 px.
    private FlatBar Bar(DashColumn column, double division)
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
                Brush(block.Group!),
                block.Level,
                block.Width,
                Dim: !DashSelection.Lit(_pick, column, block),
                Tip: OfficeDashboard.Tip([.. block.Items.Select(at => items[at].Title)], _look.DeckName(block.Group!)),
                Tag: block,
                Group: block.Group))
            .Reverse()
            .ToList();
        var bar = new FlatBar
        {
            Orientation = Orientation.Vertical,
            Height = (column.Count * division) + (FlatBar.Gap * (divisions.Count - 1)),
            Cursor = Cursors.Hand,
        };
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
            return new Border { Padding = new Thickness(0, 6, 0, 0), Child = label };
        }

        var holder = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Padding = new Thickness(0, 6, 0, 0), Child = label };
        if (!picked)
        {
            var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush(tone)).Color);
            label.Foreground = ink;
            Widgets.FadeOnHover(holder, ink, tone, "Ink");
        }

        PlanLook.OnClick(holder, () => Select(DashPick.OfColumn(column.Index)));
        return holder;
    }

    private Brush Brush(string deck) => OfficeLook.DeckBrush(_look.Deck(deck)?.Color);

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
