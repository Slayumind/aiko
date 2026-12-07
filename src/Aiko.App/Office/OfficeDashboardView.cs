using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The dashboard, the section of the title bar (D-549, D-550): what was done, laid by time in flat
/// bars of deck colours. «7 дней» has a column per day with a division per card closed that day;
/// «90 дней» a column per month with a division per release shipped that month. The biggest deck
/// stands at the bottom of every column, in one order for the whole window. The window rolls: ← a
/// day or a month back, → forward up to today. A click selects a day, a division or a deck; the rest
/// fades to BarTrack and the panel at the right shows the selected (DashSelection). Without a
/// selection the panel is the summary: today, the limits, the decks and the sessions that wait.
sealed class OfficeDashboardView : OfficeView
{
    /// The room between two columns, the page edge of the stage, and the tallest column.
    private const double ColumnGap = 22;
    private const double Edge = 24;
    private const double Tallest = 300;

    /// The height of one division: the most a day or a month has decides it, between these.
    private const double LeastDivision = 6;
    private const double DayDivision = 22;
    private const double MonthDivision = 30;

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly StageSplit _split;
    private readonly KeysLine _keys = new();
    private readonly PlanLook _look;

    private DashScale _scale = TryScale;
    private int _back = TryBack;
    private DashPick? _pick;
    private DashBoard _board = null!;
    private IReadOnlyList<LiveSession> _sessions = [];
    private IReadOnlyList<WaitingRow> _waiting = [];

    public OfficeDashboardView(OfficeScene scene)
        : base(scene)
    {
        _split = new StageSplit(Pane.Dashboard, scene.Panes);
        _split.FoldChanged += Refresh;
        _look = new PlanLook(Scene.Stores);
        var screen = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_keys, Dock.Bottom);
        screen.Children.Add(_keys);
        screen.Children.Add(_split);
        _root.Children.Add(screen);
        _root.Loaded += (_, _) => Scene.PreviewKeyDown += OnKey;
        _root.Unloaded += (_, _) => Scene.PreviewKeyDown -= OnKey;
        _pick = TryPick is { } door ? Door(door) : null;
    }

    /// For a picture of the checks: the scale, how far back the window stands, and what is
    /// selected, as «column:6», «card:Aiko:592», «release:Work:64» or «deck:SL».
    internal static DashScale TryScale { get; set; }

    internal static int TryBack { get; set; }

    internal static string? TryPick { get; set; }

    public override FrameworkElement Root => _root;

    public override StageSplit Split => _split;

    /// A card in the week, a release in the quarter.
    protected override OfficeWork? Selected => DashSelection.Openable(_pick) is { } key
        ? new OfficeWork(Scene.StoreOf(key.Environment), _scale == DashScale.Week ? WorkKind.Card : WorkKind.Release, key.Number)
        : null;

    private IReadOnlyList<DashOffice> Offices =>
        [.. Scene.Stores.Select(store => new DashOffice(store.Environment.Name, store.Office, store.Archive))];

    public override void Refresh()
    {
        _sessions = Scene.Live.Sessions();
        Draw();
    }

    /// The sessions of the window changed: the panel is drawn again only when who waits changed.
    public void SessionsChanged()
    {
        var sessions = Scene.Live.Sessions();
        if (!sessions.SequenceEqual(_sessions))
        {
            _sessions = sessions;
            Draw();
        }
    }

    private void Draw()
    {
        var now = OfficeStore.Now;
        var offices = Offices;
        _board = OfficeDashboard.Board(offices, _scale, _back, now);
        _waiting = DashWaiting.Rows(_sessions, now.ToUnixTimeMilliseconds());

        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true, Margin = new Thickness(Edge, 18, Edge, 16) };
        var head = Head();
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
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

        var limits = Scene.Stores.Select(store => DashWaiting.Limit(store.Environment.Name, Scene.Live.Limits(store.Environment.Name), now)).ToList();
        var panel = new DashPanel(_look, offices, Select, OpenWaiting);
        _split.Panel = PanelPage() ?? panel.Show(_board, _pick, OfficeDashboard.Today(offices, _scale, now), limits, _waiting, now);
        DrawKeys();
    }

    /// «Сделано за 7 дней · 46 карточек · 30 ноября — 6 декабря» or «Выпущено за 90 дней · 16
    /// релизов · октябрь — декабрь», and the scale at the right.
    private FrameworkElement Head()
    {
        var line = new DockPanel { VerticalAlignment = VerticalAlignment.Top };
        var scale = new BracketChoice([Strings.DashScaleWeek, Strings.DashScaleQuarter], (int)_scale);
        scale.Picked += index => Rescale((DashScale)index);
        DockPanel.SetDock(scale, Dock.Right);
        line.Children.Add(scale);

        var count = _board.Count;
        var (title, words) = _scale == DashScale.Week
            ? (Strings.DashDoneWeek, OfficeLook.Cards(count) + " · " + DashLook.LongDate(_board.First) + " — " + DashLook.LongDate(_board.Last))
            : (Strings.DashShippedQuarter, OfficeLook.Counted(count, Strings.DashReleasesOne, Strings.DashReleasesFew, Strings.DashReleasesMany)
                + " · " + DashLook.Month(_board.First) + " — " + DashLook.Month(_board.Last));
        var text = new StackPanel { Orientation = Orientation.Horizontal };
        text.Children.Add(Widgets.Text(title, "TextBody", "Ink", FontWeights.Medium));
        var quiet = PlanLook.Body(words, "QuietText");
        quiet.Margin = new Thickness(14, 0, 0, 0);
        text.Children.Add(quiet);
        line.Children.Add(text);
        return line;
    }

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

    /// A column: its number, its bar from the bottom up and its label; a Monday has a faint line at
    /// its left.
    private FrameworkElement Column(DashColumn column, double division)
    {
        var picked = _pick is { Kind: DashPickKind.Column } pick && pick.Column == column.Index;
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        var count = PlanLook.Small(DashSelection.CountText(_pick, column), picked ? "Ink" : "Muted");
        count.Margin = new Thickness(0, 0, 0, 4);
        panel.Children.Add(count);
        panel.Children.Add(Bar(column, division));
        panel.Children.Add(Label(column, picked));
        if (!column.Monday)
        {
            return panel;
        }

        var holder = new Grid { VerticalAlignment = VerticalAlignment.Bottom };
        holder.Children.Add(OfficeParts.ColumnLine(ColumnGap / 2));
        holder.Children.Add(panel);
        return holder;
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
                Tip: block.Items.Count == 1 ? items[block.Items[0]].Title : _look.DeckName(block.Group!),
                Tag: block))
            .Reverse()
            .ToList();
        var bar = new FlatBar
        {
            Orientation = Orientation.Vertical,
            Height = (column.Count * division) + (FlatBar.Gap * (divisions.Count - 1)),
            Cursor = Cursors.Hand,
        };
        bar.Show(divisions);
        bar.DivisionClicked += clicked => Select(DashSelection.OfBlock(column, (BarBlock)clicked.Tag!));
        bar.MouseLeftButtonUp += (_, e) => e.Handled = true;
        return bar;
    }

    /// «вс 30» or «декабрь · идёт»: quiet, today muted, the selected in brackets and ink. A click
    /// selects the column.
    private FrameworkElement Label(DashColumn column, bool picked)
    {
        var words = _scale == DashScale.Week
            ? DashLook.Day(column.Day)
            : column.Now ? string.Format(CultureInfo.CurrentCulture, Strings.PlanMonthNow, DashLook.Month(column.Day)) : DashLook.Month(column.Day);
        var tone = picked ? "Ink" : column.Now ? "Muted" : "QuietText";
        var label = PlanLook.Small(BracketChoice.Bracketed(words, picked), tone);
        label.TextTrimming = TextTrimming.CharacterEllipsis;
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

        _scale = scale;
        _back = 0;
        _pick = null;
        Draw();
    }

    /// ← and →: the window steps a day or a month, and the selection goes with the old window.
    private void Roll(int step)
    {
        var back = OfficeDashboard.Roll(_back, step);
        if (back == _back)
        {
            return;
        }

        _back = back;
        _pick = null;
        Draw();
    }

    private static readonly InputAction[] Offered =
        [InputAction.ToSession, InputAction.SwitchView, InputAction.Earlier, InputAction.Later, InputAction.Open, InputAction.Back, InputAction.Search];

    private Action KeyRun(string key) => Run(InputMap.ActionOf(key, Offered));

    private Action Run(InputAction? action) => action switch
    {
        InputAction.ToSession => () => EnterSession(),
        InputAction.SwitchView => () => Rescale(_scale == DashScale.Week ? DashScale.Quarter : DashScale.Week),
        InputAction.Earlier => () => Roll(1),
        InputAction.Later => () => Roll(-1),
        InputAction.Open => Open,
        InputAction.Back => () => Select(null),
        _ => () => Scene.Go(new OfficePlace(OfficePage.Search)),
    };

    /// The pairs of the card or release in the panel, or the keys of the dashboard (D-579).
    protected override void DrawKeys() =>
        _keys.Show(PageKeys(_split.Panel as OfficeDocumentPage) ?? _split.Keys(DashSelection.Keys(_board, SessionRuns), pair => new KeyAction(pair, KeyRun(pair.Key))));

    protected override void ClearSelection()
    {
        _pick = null;
        Draw();
    }

    /// Enter opens the selected card or release on its deck (D-579); with nothing selected, the
    /// first session of «Ждут тебя».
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
        else if (_pick is null && _waiting.Count > 0)
        {
            OpenWaiting(_waiting[0].Session);
        }
    }

    private void OpenWaiting(string session) => Scene.Live.OpenSession(session);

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

        var run = InputKeys.Of(e, Offered) switch
        {
            InputAction.ToSession when Selected is null => null,
            InputAction.Back when _pick is null => null,
            InputAction.Search or null => null,
            var action => Run(action),
        };
        if (run is not null)
        {
            run();
            e.Handled = true;
        }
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
