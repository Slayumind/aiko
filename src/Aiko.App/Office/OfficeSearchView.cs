using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The search of the title bar (D-555): / or the magnifier turns the screen into it. The query line,
/// the filter row under a hairline, and what was found in groups: conversations, releases, cards
/// and the archive last, the match brighter in the titles. The panel at the right shows the
/// selected and is away with nothing selected. A card of the archive is returned
/// to its column with R or deleted with Del after the red strip. Esc clears the selection, then the
/// query, then goes back. The core finds and decides the keys (SearchFinding, SearchMoves); this
/// draws and listens.
sealed class OfficeSearchView : OfficeView
{
    private static double Edge => OfficeParts.Gutter;

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly StageSplit _split;
    private readonly SearchLook _look;
    private readonly ScrollViewer _scroll = new()
    {
        Focusable = false,
        Style = OfficeParts.StyleOf("QuietScroll"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    private string _query = TryQuery ?? "";
    private SearchGroup? _only;
    private SearchKey? _pick;
    private HoldStrip? _strip;
    private SearchReturn? _returned;
    private SearchFound _found = new("", []);
    private Dictionary<string, SearchConversation> _conversations = [];
    private FrameworkElement? _pickedRow;

    public OfficeSearchView(OfficeScene scene)
        : base(scene)
    {
        _split = new StageSplit(Pane.Search, scene.Panes);
        _split.Dismissed += ClearSelection;
        _look = new SearchLook(new PlanLook(Scene.Stores));
        _only = scene.Place.Filter;
        var screen = new DockPanel { LastChildFill = true };
        screen.Children.Add(_split);
        _root.Children.Add(screen);
        _root.Loaded += (_, _) =>
        {
            Scene.PreviewKeyDown += OnKey;
            Scene.PreviewKeyUp += OnKeyUp;
            Scene.PreviewTextInput += OnText;
        };
        _root.Unloaded += (_, _) =>
        {
            Scene.PreviewKeyDown -= OnKey;
            Scene.PreviewKeyUp -= OnKeyUp;
            Scene.PreviewTextInput -= OnText;
        };
    }

    /// For a picture of the checks: the query typed, the row selected as «Archive:Work:394» or the
    /// first of a group as «Conversations:first» (TryPick), and the card of the archive asked about (TryAsk) or returned (TryReturn, which
    /// writes: use a copy of the folders). In Aiko all stay empty.
    internal static string? TryQuery { get; set; }

    internal static string? TryPick { get; set; }

    internal static int? TryAsk { get; set; }

    internal static int? TryReturn { get; set; }

    public override FrameworkElement Root => _root;

    public override StageSplit Split => _split;

    private bool Asking => _strip is not null;

    /// A card or a release of the Office; a conversation and a card of the archive have no session
    /// to go into here.
    protected internal override OfficeWork? Selected => _pick is { } key && !Asking && key.Group is SearchGroup.Cards or SearchGroup.Releases
        ? new OfficeWork(Scene.StoreOf(key.Environment), key.Group == SearchGroup.Cards ? WorkKind.Card : WorkKind.Release, key.Number)
        : null;

    public override void Refresh()
    {
        Find();
        OpenDoors();
        Draw();
    }

    private void Find()
    {
        var conversations = Scene.FindConversations(_query);
        _conversations = conversations.GroupBy(found => found.Hit.Id).ToDictionary(group => group.Key, group => group.First());
        var offices = Scene.Stores.Select(store => new SearchOffice(store.Environment.Name, store.Office, store.Archive) { Sessions = Scene.SessionSign }).ToList();
        _found = SearchFinding.Find(_query, offices, conversations);
        _only = SearchMoves.Filter(_found, _only);
        var kept = SearchMoves.Keep(SearchMoves.Shown(_found, _only), _pick);
        _pick = kept ?? (_returned?.Key == _pick ? _pick : null);
        if (!SearchMoves.Archived(_pick))
        {
            _strip = null;
        }
    }

    /// The doors of the checks, once: a row selected, or a card of the archive asked about or
    /// returned.
    private void OpenDoors()
    {
        var items = _found.Groups.SelectMany(group => group.Items).ToList();
        var item = TryPick is { } pick ? items.FirstOrDefault(i => $"{i.Group}:{i.Key.Environment}:{i.Key.Id}" == pick || $"{i.Group}:first" == pick)
            : (TryAsk ?? TryReturn) is { } number ? items.FirstOrDefault(i => i.Group == SearchGroup.Archive && i.Key.Number == number)
            : null;
        if (item is null)
        {
            // The conversations may come later: the door stays open until its row is there.
            return;
        }

        var (ask, back) = (TryAsk is not null, TryReturn is not null);
        TryPick = null;
        TryAsk = TryReturn = null;

        _pick = item.Key;
        if (ask)
        {
            Ask();
        }
        else if (back)
        {
            Restore();
        }
    }

    private void Draw()
    {
        _pickedRow = null;
        var stage = new DockPanel { Background = Brushes.Transparent, LastChildFill = true };
        var head = _look.QueryLine(_query, _found, Scene.Stores.Count > 1);
        head.Margin = OfficeParts.Head;
        DockPanel.SetDock(head, Dock.Top);
        stage.Children.Add(head);
        if (_found.Groups.Count > 0)
        {
            var filters = FilterRow();
            DockPanel.SetDock(filters, Dock.Top);
            stage.Children.Add(filters);
        }

        (_scroll.Parent as Panel)?.Children.Remove(_scroll);
        _scroll.Content = Rows();
        stage.Children.Add(_scroll);
        stage.MouseLeftButtonUp += (_, e) =>
        {
            if (!e.Handled && !OfficePlanView.InScrollBar(e.OriginalSource as DependencyObject))
            {
                Select(null);
            }
        };
        _split.Stage = stage;
        // Nothing selected, no panel, as on the Plan: the filters above say how many each group found.
        _split.Panel = _pick is null && _returned is null
            ? null
            : (_returned is null ? PanelPage() : null) ?? new SearchPanel(_look, Scene.Stores).Show(_found, Picked(), _pick is null ? null : Conversation(_pick), _returned, _strip);
        DrawKeys();
        if (_pickedRow is { } row)
        {
            row.Loaded += (_, _) => row.BringIntoView();
        }
    }

    /// The search keeps its own keys line also with a card or a release in the panel: letters type
    /// the query here, so the letters of the card do not act (D-579). A question keeps its own
    /// line; the panel pair joins every other one.
    protected override void DrawKeys()
    {
        KeyAction Act(KeyPair pair) => new(pair, KeyRun(pair), pair.Holds ? () => _strip?.Release() : null);
        var pairs = SearchMoves.Keys(_pick, found: _found.Groups.Count > 0, Asking, SessionRuns);
        Keys.Show(Asking ? [.. pairs.Select(Act)] : Scene.Keys(pairs, Act));
    }

    protected override void ClearSelection() => Select(null);

    /// «[все] 4  разговоры 1  релизы 1 …» with a hairline from edge to edge under it.
    private FrameworkElement FilterRow()
    {
        // The filters that have no room on the line go on under it.
        var row = new WrapPanel { Margin = new Thickness(Edge, 0, Edge, 16) };
        Add(_look.Filter(Strings.SearchFilterAll, null, _only is null, () => Narrow(null)));
        foreach (var group in SearchMoves.Groups(_found))
        {
            Add(_look.Filter(SearchLook.GroupName(group).ToLower(OfficeLook.Culture), SearchMoves.FilterCount(_found, group), _only == group, () => Narrow(group)));
        }

        void Add(FrameworkElement filter)
        {
            filter.Margin = new Thickness(0, 0, 20, 0);
            row.Children.Add(filter);
        }

        var block = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        block.Children.Add(rule);
        block.Children.Add(row);
        return block;
    }

    /// The groups and their rows, or the one line of nothing found.
    private StackPanel Rows()
    {
        var panel = new StackPanel { Background = Brushes.Transparent, Margin = new Thickness(Edge, 10, Edge - 6, 16) };
        Grid.SetIsSharedSizeScope(panel, true);
        if (_found.Groups.Count == 0)
        {
            var none = PlanLook.Small(Nothing(), "QuietText");
            none.TextWrapping = TextWrapping.Wrap;
            panel.Margin = new Thickness(Edge, 8, Edge, 16);
            panel.Children.Add(none);
            return panel;
        }

        foreach (var group in _found.Groups.Where(group => _only is null || group.Group == _only))
        {
            panel.Children.Add(_look.GroupHead(group, first: panel.Children.Count == 0));
            var rows = group.Rows(alone: _only is not null);
            foreach (var item in rows)
            {
                panel.Children.Add(Row(item));
            }

            if (group.Total > rows.Count)
            {
                panel.Children.Add(_look.More(group.Total - rows.Count));
            }
        }

        return panel;
    }

    private FrameworkElement Row(SearchItem item)
    {
        var selected = item.Key == _pick;
        var row = _look.Row(item, Where(item), When(item), lit: _pick is null || selected, selected);
        if (selected)
        {
            _pickedRow = row;
        }

        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Select(selected ? null : item.Key);
        };
        row.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                e.Handled = true;
                _pick = item.Key;
                Open();
            }
        };
        return row;
    }

    /// The words at the right of a row: «Work · kodiaks», «Small Projects · декабрь»,
    /// «Small Projects · позже», «Garden Planner App».
    private string Where(SearchItem item) => item.Group switch
    {
        SearchGroup.Conversations => item.Key.Environment + " · " + item.Folder,
        // A card and a release name their deck only; when stands in the last column (Cyberlution).
        _ => _look.DeckName(item.Deck),
    };

    /// The last column of a row, as on the mockup: «выпущен» for a shipped release, the month of the
    /// others or «позже», the horizon of a card, the day of what is archived and of a conversation.
    internal static string When(SearchItem item) => item.Group switch
    {
        // A release row carries the day it shipped, and only a shipped one has it.
        SearchGroup.Releases => item.When is not null ? Strings.SearchShipped : SearchLook.MonthWord(item.Month),
        SearchGroup.Cards => item.Horizon is { } when ? OfficeLook.WhenWord(when) : "",
        _ => SearchLook.Date(item.When),
    };

    private string Nothing() =>
        _found.Empty ? Strings.ArchiveEmpty : Scene.Stores.Count > 1 ? Strings.SearchNothing : Strings.SearchNothingOne;

    private SearchItem? Picked() =>
        _pick is null ? null : _found.Groups.SelectMany(group => group.Items).FirstOrDefault(item => item.Key == _pick);

    private SearchConversation? Conversation(SearchKey key) =>
        key.Group == SearchGroup.Conversations ? _conversations.GetValueOrDefault(key.Id) : null;

    private void Select(SearchKey? key)
    {
        _split.FadeNext();
        _pick = key;
        _strip = null;
        Draw();
    }

    private void Narrow(SearchGroup? group)
    {
        _split.FadeNext();
        _only = group;
        _pick = SearchMoves.Keep(SearchMoves.Shown(_found, _only), _pick);
        _strip = null;
        _scroll.ScrollToTop();
        Draw();
    }

    private void Type(string query)
    {
        _query = query;
        _returned = null;
        _scroll.ScrollToTop();
        Refresh();
    }

    /// The keys the screen hears: those of its keys line and the paste into the query.
    private static InputAction[] Heard => [.. Offered, InputAction.Paste];

    private static readonly InputAction[] Offered =
        [InputAction.ToSession, InputAction.Pick, InputAction.Open, InputAction.Hold, InputAction.SwitchView, InputAction.Restore, InputAction.Delete, InputAction.Back];

    private Action KeyRun(KeyPair pair) => (pair.Holds ? null : InputMap.ActionOf(pair.Key, Offered)) switch
    {
        InputAction.ToSession => () => EnterSession(),
        InputAction.Pick => () => Step(1),
        InputAction.Open => Open,
        InputAction.SwitchView => () => Narrow(SearchMoves.NextFilter(_found, _only)),
        InputAction.Restore => Restore,
        InputAction.Delete => Ask,
        InputAction.Back => Esc,
        // The held pair of the red strip: «Space 0,5с удалить навсегда».
        _ => () => _strip?.Press(),
    };

    protected override void Step(int by)
    {
        _split.FadeNext();
        _pick = SearchMoves.Step(SearchMoves.Shown(_found, _only), _pick, by);
        _strip = null;
        Draw();
    }

    /// Enter: a conversation goes on in its environment; a card or a release opens on its deck
    /// (D-579). A card of the archive has its panel only.
    private void Open()
    {
        if (_pick is not { } key)
        {
            return;
        }

        var store = Scene.StoreOf(key.Environment);
        switch (key.Group)
        {
            case SearchGroup.Conversations:
                Scene.OpenConversation(key.Id);
                break;
            case SearchGroup.Releases:
                Scene.OpenRelease(store, key.Number);
                break;
            case SearchGroup.Cards:
                Scene.OpenCard(store, key.Number);
                break;
        }
    }

    /// R: the card goes back to the column it stood in before the archive (D-555), and stays
    /// selected in the cards. A card that is in the Office already (a move that stopped halfway
    /// left it in both files) only leaves the archive, so it opens on its deck: the person sees
    /// where it is.
    private void Restore()
    {
        if (!SearchMoves.Archived(_pick) || _pick is not { } key)
        {
            return;
        }

        var store = Scene.StoreOf(key.Environment);
        if (store.Archive.Cards.FirstOrDefault(card => card.Number == key.Number) is not { } archived)
        {
            return;
        }

        var there = store.Office.FindCard(key.Number) is not null;
        _returned = new SearchReturn(key with { Group = SearchGroup.Cards }, archived, OfficeStore.Now);
        _pick = _returned.Key;
        if (!Scene.ChangeBook(store, book => OfficeArchiving.Restore(book, key.Number)).Done)
        {
            _returned = null;
            _pick = key;
            return;
        }

        if (there)
        {
            _returned = null;
            Scene.OpenCard(store, key.Number);
        }

        Refresh();
    }

    /// Del: the red strip in the panel asks; Space held for half a second deletes for good.
    private void Ask()
    {
        if (!SearchMoves.Archived(_pick) || _pick is not { } key)
        {
            return;
        }

        var store = Scene.StoreOf(key.Environment);
        if (store.Archive.Cards.FirstOrDefault(card => card.Number == key.Number) is not { } card)
        {
            return;
        }

        var words = card.Comments.Count == 0
            ? Strings.SearchDeleteBare
            : string.Format(CultureInfo.CurrentCulture, Strings.SearchDelete, "{0}", OfficeLook.Comments(card.Comments.Count));
        _strip = new HoldStrip(words, string.Format(CultureInfo.CurrentCulture, Strings.SearchQuoted, card.Title));
        _strip.Confirmed += () =>
        {
            _strip = null;
            _pick = null;
            Scene.ChangeBook(store, book => OfficeArchiving.Delete(book, key.Number, OfficeActor.Owner));
            Refresh();
        };
        Draw();
    }

    private void Esc()
    {
        switch (SearchMoves.Esc(Asking, _pick, _query))
        {
            case SearchEsc.Cancel:
                _strip?.Release();
                _strip = null;
                Draw();
                break;
            case SearchEsc.ClearSelection:
                Select(null);
                break;
            case SearchEsc.ClearQuery:
                Type("");
                break;
            default:
                GoBack();
                break;
        }
    }

    /// The last Esc belongs to the window: it goes back a screen, or from the first screen of the
    /// Office back to the session. A click on «Esc назад» hands it the same key.
    private void GoBack()
    {
        if (PresentationSource.FromVisual(Scene) is not { } source)
        {
            Scene.Back();
            return;
        }

        Scene.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, InputKeys.KeyOfAction(InputAction.Back)) { RoutedEvent = Keyboard.KeyDownEvent });
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.OriginalSource is TextBox || InputKeys.Held.HasFlag(ModifierKeys.Alt))
        {
            return;
        }

        e.Handled = InputKeys.Of(e, Heard) switch
        {
            InputAction.ToSession => EnterSession(),
            InputAction.Pick => Run(() => Step(InputKeys.Step(e.Key))),
            InputAction.SwitchView => Run(() => Narrow(SearchMoves.NextFilter(_found, _only))),
            InputAction.Hold when Asking => Run(() =>
            {
                if (!e.IsRepeat)
                {
                    _strip!.Press();
                }
            }),
            InputAction.Open => Run(Open),
            InputAction.Back when SearchMoves.Esc(Asking, _pick, _query) != SearchEsc.Back => Run(Esc),
            InputAction.Delete when !Asking && SearchMoves.Archived(_pick) => Run(Ask),
            InputAction.Restore when !Asking && SearchMoves.Archived(_pick) => Run(Restore),
            InputAction.Paste when !Asking => Run(Paste),

            // Backspace edits the query, as in a field: it is typing, not an action of the map.
            null when InputKeys.IsErase(e.Key) && !Asking => Run(() => Type(InputKeys.Held.HasFlag(ModifierKeys.Control) ? WithoutLastWord(_query) : _query.Length > 0 ? _query[..^1] : "")),
            _ => false,
        };
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        if (InputKeys.IsKey(e.Key, InputAction.Hold) && Asking)
        {
            _strip!.Release();
            e.Handled = true;
        }
    }

    /// A letter typed anywhere on the screen goes into the query. A held key of a question takes no
    /// letters.
    private void OnText(object sender, TextCompositionEventArgs e)
    {
        if (e.Handled || e.OriginalSource is TextBox || Asking || e.Text.Length == 0 || e.Text.Any(char.IsControl))
        {
            return;
        }

        e.Handled = true;
        Type(_query + e.Text);
    }

    private void Paste()
    {
        if (Clipboard.ContainsText())
        {
            Type(_query + Aiko.Core.Terminal.TextMatch.OneLine(Clipboard.GetText()));
        }
    }

    private static string WithoutLastWord(string query)
    {
        var text = query.TrimEnd();
        var space = text.LastIndexOf(' ');
        return space < 0 ? "" : text[..(space + 1)];
    }

    private static bool Run(Action action)
    {
        action();
        return true;
    }
}

/// A card returned from the archive on this screen: where it is now, the copy the archive had, and
/// when it came back.
sealed record SearchReturn(SearchKey Key, OfficeCard Archived, DateTimeOffset At);
