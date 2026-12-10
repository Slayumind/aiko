using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The window of a release or a goal (mock-rw2, D-515, D-553), the same window as a card's: the
/// name; the properties as pairs — the deck opens with a click, the month is chosen in brackets, the
/// cards done, the session; the goal; the criteria with their flat bar, ticked by a click;
/// the cards of the release, a click opens one. The actions are pairs of the keys line
/// (DocumentKeys): Space held half a second ships when every criterion is ticked (D-591). Ship is a
/// moment: the release sums itself up, the divisions of its cards light up one by one and the name gets «[x]»; the window stays and says when it shipped.
///
/// Without a number the page makes a new release: the same fields, empty, and Cancel and Create.
sealed class OfficeReleasePage : OfficeDocumentPage
{
    private readonly int? _number;
    private readonly bool _deckGiven;

    private readonly TextBlock _shippedMark = SignMark.Title(Aiko.Core.Series.StateSign.Done);
    private readonly TextBox _title = OfficeFields.Bare("TextTitle", "Ink", FontWeights.Medium);
    private readonly Border _shippedLine = new() { Margin = new Thickness(0, 10, 0, 8) };

    /// The summary of a shipped release: its counts, the bar of its cards and the word of Aiko (D-591).
    private readonly StackPanel _summary = new() { Margin = new Thickness(0, 4, 0, 6) };
    private readonly FlatBar _cardsBar = new() { Height = FlatBar.Thick, Margin = new Thickness(0, 12, 0, 0) };
    /// The feed of a shipped release: what each card gave, the first done first (D-553).
    private readonly StackPanel _feed = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly StackPanel _properties = new();
    private readonly Border _said = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _goal = OfficeFields.Bare("TextSmall", "Muted", FontWeights.Normal);
    private readonly Border _criteriaHead = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly FlatBar _bar = new() { Height = FlatBar.Thick, Margin = new Thickness(0, 8, 0, 8) };
    private readonly StackPanel _criteria = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _newCriterion = OfficeFields.Bare("TextSmall", "Ink", FontWeights.Normal);
    private readonly FrameworkElement _newCriterionRow;
    private readonly Border _cardsHead = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly StackPanel _cards = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _newCard = OfficeFields.Bare("TextSmall", "Ink", FontWeights.Normal);
    private readonly FrameworkElement _newCardRow;
    /// The criteria of a new release before it is made.
    private readonly List<string> _drafts = [];

    private string? _deck;
    private OfficeRelease? _release;
    private OfficeStore _store;
    private bool _gone;
    private bool? _wasShipped;

    /// The bar of the waves (D-592): a division for each, lit when it is live.
    private readonly FlatBar _wavesBar = new() { Height = FlatBar.Thin, Margin = new Thickness(0, 4, 0, 0) };

    /// How many waves were live at the last refresh, so a wave that goes live while the page is
    /// open lights its division as a small moment; null before the first refresh.
    private int? _wasLive;
    /// How many divisions of the bar of cards are lit while the moment of ship plays.
    private int _cardsLit = int.MaxValue;
    private string? _refusal;

    /// A quiet word of the page after an action, «Черновик заметок скопирован», until the next change.
    private string? _notice;

    /// The column of days of the feed: «30 нояб.» fits with the gap after it.
    private const double FeedDay = 68;
    private Popup? _list;

    public OfficeReleasePage(IDocumentHost scene, OfficeStore store, int? number, string? deck, Action close)
        : base(scene, close)
    {
        _store = store;
        _number = number;
        _deck = deck;
        _deckGiven = deck is not null;
        _release = number is { } known ? store.Office.FindRelease(known) : null;
        _newCriterionRow = NewCriterionRow();
        _newCardRow = NewCardRow();
        BuildBody();
        WireFields();
        Refresh();
        if (number is null)
        {
            Dispatcher.BeginInvoke(() => Keyboard.Focus(_title), System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    /// The store of the environment of the release. A new release without a deck takes the store
    /// of the deck chosen for it.
    private OfficeStore Store => _store;

    private bool New => _number is null;

    private bool Area => Store.Office.FindDeck(_release?.Deck ?? _deck ?? "")?.Kind == DeckKind.Area;

    /// A new release shows null until it is made, then its number.
    public override bool Shows(OfficeStore store, int? number) => store == Store && number == _release?.Number;

    /// Draws the page again from the store. A field the person types in keeps its text.
    public override void Refresh()
    {
        var office = Store.Office;
        if (_number is { } number)
        {
            if (office.FindRelease(number) is not { } release)
            {
                // Deleted here or by an agent: the window has nothing to show.
                if (!_gone)
                {
                    _gone = true;
                    CloseWindow();
                }

                return;
            }

            _release = release;
        }

        var deck = office.FindDeck(_release?.Deck ?? _deck ?? "");
        var shipped = _release?.Shipped == true;
        var kind = New ? (Area ? Strings.OfficeNewGoal : Strings.OfficeNewRelease).ToLower(CultureInfo.CurrentCulture) : Area ? Strings.OfficeGoal : Strings.OfficeReleaseWord;
        Where(Store.Environment.Name + " · " + kind);
        if (!_title.IsKeyboardFocusWithin && _release is not null)
        {
            _title.Text = _release.Name;
        }

        if (!_goal.IsKeyboardFocusWithin && _release is not null)
        {
            _goal.Text = _release.Goal;
        }

        _title.IsReadOnly = _goal.IsReadOnly = shipped;
        _shippedMark.Visibility = shipped ? Visibility.Visible : Visibility.Collapsed;
        Fill(_shippedLine, _release?.ShippedAt is { } at ? DocumentParts.Line(ShippedWords(at), "Muted") : null);
        _properties.Margin = new Thickness(0, shipped ? 0 : 14, 0, 0);
        ShowProperties(office, deck);
        Fill(_said, _refusal is not null ? DocumentParts.Line(_refusal, "Caution") : _notice is not null ? DocumentParts.Line(_notice, "Muted") : null);
        ShowCriteria(deck);
        _newCriterionRow.Visibility = shipped ? Visibility.Collapsed : Visibility.Visible;
        _newCardRow.Visibility = _release is { Shipped: false } ? Visibility.Visible : Visibility.Collapsed;
        ShowCards(office);

        ShowSummary(office, deck);
        ShowFeed(office);

        // Ship is a moment when it happens while the page is open (D-591): the cards of the
        // release light up one by one under its counts.
        if (_wasShipped == false && shipped && _release is { } shippedRelease
            && OfficeReleases.Summary(office, shippedRelease.Number) is { Cards: > 0 } summary)
        {
            LightOneByOne(summary.Cards, lit =>
            {
                _cardsLit = lit;
                _cardsBar.Show(DocumentParts.Divisions(Enumerable.Repeat(true, summary.Cards), OfficeLook.DeckBrush(deck?.Color), lit));
            });
        }

        _wasShipped = _release is null ? null : shipped;
        ShowKeys();
    }

    protected override IReadOnlyList<DocumentKey> Keys() => _release is { } release
        ? DocumentKeys.Release(new ReleaseWindowState(release.Criteria.Count, release.Criteria.Count(c => !c.Done), release.Shipped, Area, Session() is not null, Deleting))
        : DocumentKeys.Draft(named: _title.Text.Trim().Length > 0);

    protected override void Do(DocumentAction action)
    {
        if (_release is not { } release)
        {
            // A new release: «Enter create · Esc cancel» in the keys line (D-609).
            if (action == DocumentAction.Create)
            {
                Create();
            }
            else if (action == DocumentAction.Cancel)
            {
                CloseWindow();
            }

            return;
        }

        switch (action)
        {
            case DocumentAction.Session:
                Scene.EnterSession(Store, WorkKind.Release, release.Number);
                break;
            case DocumentAction.Edit:
                EditField(_title);
                break;
            case DocumentAction.Ship:
                Change(o => OfficeReleases.Ship(o, release.Number, OfficeStore.Now, OfficeActor.Owner));
                break;
            case DocumentAction.Deck:
                OpenDeck(release.Deck);
                break;
            case DocumentAction.CopyNotes:
                CopyNotes(release);
                break;
        }
    }

    /// C: the draft of the notes from the feed goes to the clipboard, and the page says so.
    private void CopyNotes(OfficeRelease release)
    {
        var draft = ReleaseFeed.Draft(release.Name, ReleaseFeed.Lines(Store.Office, release.Number, OfficeStore.Now.ToLocalTime().Offset));
        if (draft.Length == 0)
        {
            return;
        }

        try
        {
            Clipboard.SetText(draft);
            _notice = Strings.OfficeNotesCopied;
            Refresh();
        }
        catch (Exception copyFailed)
        {
            Log.Write($"could not copy the notes of a release: {copyFailed.GetType().Name}");
        }
    }

    /// «Лента релиза 3» and a line per done card: its day, its title in ink and what it changed.
    private void ShowFeed(OfficeData office)
    {
        _feed.Children.Clear();
        var lines = _release is { Shipped: true } release ? ReleaseFeed.Lines(office, release.Number, OfficeStore.Now.ToLocalTime().Offset) : [];
        _feed.Visibility = lines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (lines.Count == 0)
        {
            return;
        }

        _feed.Children.Add(DocumentParts.Head(Strings.OfficeFeedHead, lines.Count.ToString(CultureInfo.CurrentCulture)));
        foreach (var line in lines)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var day = DocumentParts.Line(line.Day.ToDateTime(TimeOnly.MinValue).ToString(Strings.Language == StringLanguage.Russian ? "d MMM" : "MMM d", OfficeLook.Culture), "QuietText");
            day.Width = FeedDay;
            DockPanel.SetDock(day, Dock.Left);
            row.Children.Add(day);
            var words = DocumentParts.Line("", "Muted");
            words.Inlines.Add(new Run(line.Title) { Foreground = Tokens.Brush("Ink") });
            if (line.Changed is { } changed)
            {
                words.Inlines.Add(new Run(" — " + changed));
            }

            row.Children.Add(words);
            _feed.Children.Add(row);
        }
    }

    protected override (string Caption, string Text, string Name)? HeldWords() => _release is { Shipped: false } release
        ? Area
            ? (Strings.OfficeReachStripCaption, Strings.OfficeReachStrip, DocumentKeys.Quoted(release.Name))
            : (Strings.OfficeShipStripCaption, Strings.OfficeShipStrip, DocumentKeys.Quoted(release.Name))
        : null;

    /// A shipped release sums itself up under its title: cards, days since its first card,
    /// criteria; the bar of its cards; and «Мы молодцы» (mock-ship, direction A). A reached goal of
    /// an area says the same without the cheer of a product.
    private void ShowSummary(OfficeData office, OfficeDeck? deck)
    {
        _summary.Children.Clear();
        if (_release is not { Shipped: true } release || OfficeReleases.Summary(office, release.Number) is not { } summary)
        {
            _summary.Visibility = Visibility.Collapsed;
            return;
        }

        _summary.Visibility = Visibility.Visible;
        var counts = new WrapPanel();
        var from = summary.From.ToDateTime(TimeOnly.MinValue).ToString("d MMMM", OfficeLook.Culture);
        counts.Children.Add(Count(summary.Cards.ToString(CultureInfo.CurrentCulture), DocumentKeys.ShipCards(summary.Cards)));
        counts.Children.Add(Count(summary.Days.ToString(CultureInfo.CurrentCulture), DocumentKeys.ShipDays(summary.Days, from)));
        counts.Children.Add(Count(string.Format(CultureInfo.InvariantCulture, Strings.OfficeOf, release.Criteria.Count(c => c.Done), release.Criteria.Count), Strings.OfficeShipCriteria));
        _summary.Children.Add(counts);
        if (summary.Cards > 0)
        {
            _cardsBar.Show(DocumentParts.Divisions(Enumerable.Repeat(true, summary.Cards), OfficeLook.DeckBrush(deck?.Color), _cardsLit));
            _summary.Children.Add(_cardsBar);
        }

        if (!Area)
        {
            var cheer = OfficeParts.Quote(DocumentParts.Line(Strings.OfficeShipCheer, "Ink"));
            cheer.Margin = new Thickness(0, 12, 0, 0);
            _summary.Children.Add(cheer);
        }

        static FrameworkElement Count(string number, string words)
        {
            var block = new StackPanel { Margin = new Thickness(0, 0, 18, 6) };
            block.Children.Add(Text(number, "TextBody", "Ink", FontWeights.Medium));
            block.Children.Add(Text(words, "TextSmall", "QuietText", FontWeights.Normal));
            return block;
        }
    }

    protected override (string Text, string Name)? StripWords()
    {
        if (_release is not { Shipped: false } release)
        {
            return null;
        }

        var cards = Store.Office.Cards.Count(c => c.Release == release.Number);
        return (DocumentKeys.ReleaseDeleteWords(release.Criteria.Count, cards, Area), DocumentKeys.Quoted(release.Name));
    }

    protected override void DeleteForever()
    {
        if (_release is { } release)
        {
            Change(o => OfficeReleases.Delete(o, release.Number, OfficeActor.Owner));
        }
    }

    /// F puts the cards of the release into today.
    protected override bool OwnKey(Key key)
    {
        if (Deleting || _release is null || InputKeys.NameOf(key, Keyboard.Modifiers) is not { } name || InputMap.ActionOf(name, [InputAction.Today]) is null)
        {
            return false;
        }

        FocusToday();
        return true;
    }

    private void BuildBody()
    {
        DocumentParts.Title(_title);
        DocumentParts.Paragraph(_goal);
        _shippedMark.Margin = new Thickness(0, 0, 10, 0);
        _shippedMark.VerticalAlignment = VerticalAlignment.Top;
        var title = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_shippedMark, Dock.Left);
        title.Children.Add(_shippedMark);
        title.Children.Add(OfficeFields.Placeholder(_title, Area ? Strings.OfficeGoalName : Strings.OfficeReleaseName));

        var goal = OfficeFields.Placeholder(_goal, Area ? Strings.OfficeGoalGoalHint : Strings.OfficeReleaseGoalHint);
        goal.Margin = new Thickness(0, 16, 0, 6);
        foreach (var part in new[] { title, _shippedLine, _summary, _properties, _feed, _said, goal, _criteriaHead, _bar, _criteria, _newCriterionRow, _cardsHead, _cards, _newCardRow })
        {
            Body.Children.Add(part);
        }
    }

    /// The pairs: deck, month, cards, session. A new release chooses its deck when none was given.
    private void ShowProperties(OfficeData office, OfficeDeck? deck)
    {
        CloseList();
        _properties.Children.Clear();
        Add(Strings.OfficePropDeck, New && !_deckGiven ? DeckChoice(deck) : DocumentParts.Deck(deck, deck?.Name ?? "", deck is null || New ? null : () => OpenDeck(deck.Code)));
        Add(Strings.OfficePropMonth, Month());
        if (_release is { } release)
        {
            var (done, all) = OfficeReleases.Progress(office, release.Number);
            Add(Strings.OfficePropCards, DocumentParts.Line(string.Format(CultureInfo.InvariantCulture, Strings.OfficeOf, done, all), "Muted"));
            if (release.Waves.Count > 0)
            {
                Add(Strings.OfficePropWaves, Waves(release, deck));
            }
            Add(Strings.OfficePropSession, Session() is { } link
                ? DocumentParts.Line(DocumentKeys.Session(EnvironmentOf(link)!, OfficeStore.Now - link.Since), "Ink")
                : DocumentParts.Line(Strings.OfficeNoSession, "Muted"));
        }

        void Add(string key, UIElement value)
        {
            var row = DocumentParts.Property(key, value);
            if (_properties.Children.Count > 0)
            {
                row.Margin = new Thickness(0, 4, 0, 0);
            }

            _properties.Children.Add(row);
        }
    }

    /// «2 из 6 на проде» and the bar of the waves. A wave that goes live while the page is open
    /// lights its division after a beat: the small moment of a release (D-592); the ship is the
    /// big one.
    private StackPanel Waves(OfficeRelease release, OfficeDeck? deck)
    {
        var live = release.Waves.Count(w => w.Live);
        var brush = OfficeLook.DeckBrush(deck?.Color);
        void Show(int lit) => _wavesBar.Show(DocumentParts.Divisions(release.Waves.Select(w => w.Live), brush, lit));
        if (_wasLive is { } before && live > before)
        {
            LightOneByOne(live - before, lit => Show(before + lit));
        }
        else
        {
            Show(live);
        }

        _wasLive = live;
        var panel = new StackPanel();
        panel.Children.Add(DocumentParts.Line(string.Format(CultureInfo.CurrentCulture, Strings.OfficeWavesLive, live, release.Waves.Count), "Muted"));
        if (_wavesBar.Parent is Panel old)
        {
            old.Children.Remove(_wavesBar);
        }

        panel.Children.Add(_wavesBar);
        return panel;
    }

    /// «[декабрь] январь позже»: a click moves the release, as a drag in the roadmap does (D-474).
    /// A shipped release says its month; a new one goes to «позже», last.
    private UIElement Month()
    {
        var today = OfficeStore.Today;
        if (_release is not { } release)
        {
            return DocumentParts.Line(Strings.OfficeLater, "Muted");
        }

        if (release.Shipped)
        {
            return DocumentParts.Line(release.Month is { } month ? OfficeLook.MonthName(month) : Strings.OfficeLater, "Muted");
        }

        RoadmapColumn[] columns = [RoadmapColumn.ThisMonth, RoadmapColumn.NextMonth, RoadmapColumn.Later];
        var words = new[]
        {
            OfficeLook.MonthName(OfficeReleases.Month(today)),
            OfficeLook.MonthName(OfficeReleases.Month(today.AddMonths(1))),
            Strings.OfficeLater,
        };
        var choice = new BracketChoice(words, Array.IndexOf(columns, OfficeReleases.ColumnOf(release, today))) { HorizontalAlignment = HorizontalAlignment.Left };
        choice.Picked += at => Change(o => OfficeReleases.Plan(o, release.Number, columns[at], today, OfficeActor.Owner));
        return choice;
    }

    /// The deck of a new release, chosen from the decks of every environment.
    private Grid DeckChoice(OfficeDeck? deck)
    {
        var chip = OfficeFields.Chip("", deck?.Name ?? Strings.OfficeChipChoose, deck is null, null, _ =>
            [.. Scene.Stores.SelectMany(store => store.Office.Decks.Select(d => OfficeParts.ChoiceRow(d.Name, d.Code == _deck, () => PickDeck(store, d.Code))))],
            list => _list = list);
        chip.HorizontalAlignment = HorizontalAlignment.Left;
        return chip;
    }

    /// The open session that works on this release, the one that came first.
    private SessionLink? Session() => _release is { } release ? Scene.SessionOf(Store, WorkKind.Release, release.Number) : null;

    private string? EnvironmentOf(SessionLink link) =>
        Scene.SessionEnvironment is { } lookup ? lookup(link.Session) : Store.Environment.Name;

    /// «Критерии отмечено 3 из 4», the bar and the criteria: a click ticks one, the cross takes it
    /// out; a shipped release keeps them in ink. A new release shows the criteria typed so far.
    private void ShowCriteria(OfficeDeck? deck)
    {
        var ticks = _release?.Criteria.Select(c => (c.Done, c.Text, c.Now)).ToList() ?? [.. _drafts.Select(d => (false, d, (string?)null))];
        // Shipped, the criteria say what the product can do now (D-591); their count stands in the
        // summary above, so the head does not say it twice.
        var canNow = _release is { Shipped: true } && !Area && deck is not null;
        Fill(_criteriaHead, ticks.Count == 0 ? null : canNow
            ? DocumentParts.Line(string.Format(CultureInfo.CurrentCulture, Strings.OfficeShipCanNow, deck!.Name), "QuietText")
            : DocumentParts.Head(Strings.OfficeCriteriaHead, string.Format(CultureInfo.InvariantCulture, Strings.OfficeTickedOf, ticks.Count(t => t.Done), ticks.Count)));
        _bar.Visibility = ticks.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _bar.Show(DocumentParts.Divisions(ticks.Select(t => t.Done), OfficeLook.DeckBrush(deck?.Color)));
        _criteria.Children.Clear();
        foreach (var (done, text, now) in ticks)
        {
            var at = _criteria.Children.Count;
            var under = done && now is not null ? string.Format(OfficeLook.Culture, Strings.OfficeCriterionNow, now) : null;
            var line = _release is { } release
                ? DocumentParts.Ticked(done, text, release.Shipped ? "Ink" : "Muted", () => Tick(at), release.Shipped ? null : () => RemoveCriterion(at), Strings.OfficeCriterionDelete, under)
                : DocumentParts.Ticked(done, text, "Ink", null, () => RemoveDraft(at), Strings.OfficeCriterionDelete);
            if (at > 0)
            {
                line.Margin = new Thickness(0, 3, 0, 0);
            }

            _criteria.Children.Add(line);
        }
    }

    /// «Карточки 2 из 3» and the cards of the release, To do first; a click opens a card.
    private void ShowCards(OfficeData office)
    {
        _cards.Children.Clear();
        if (_release is not { } release)
        {
            Fill(_cardsHead, null);
            return;
        }

        // A shipped release tells its done cards in the feed; the list keeps only what was left
        // open, so a card is said once.
        var cards = office.Cards
            .Where(c => c.Release == release.Number && !(release.Shipped && c.Done))
            .OrderBy(c => c.When)
            .ThenBy(c => c.Order)
            .ThenBy(c => c.Number)
            .ToList();
        Fill(_cardsHead, cards.Count == 0 ? null : CardsHead(release, cards));
        if (release.Waves.Count == 0 || release.Shipped)
        {
            AddCards(cards);
            return;
        }

        // A release with waves shows its cards under the head of each wave, in their order, then
        // the cards without a wave (D-592).
        foreach (var (wave, inWave) in OfficeWaves.Groups(office, release.Number))
        {
            var head = DocumentParts.Head(
                wave?.Name ?? Strings.OfficeNoWave,
                string.Format(CultureInfo.InvariantCulture, Strings.OfficeOf, inWave.Count(c => c.Done), inWave.Count));
            if (wave is { Live: true } && head is StackPanel words)
            {
                var live = DocumentParts.Line(Strings.OfficeWaveLive, "Positive");
                live.Margin = new Thickness(8, 0, 0, 0);
                words.Children.Add(live);
            }

            head.Margin = new Thickness(0, _cards.Children.Count > 0 ? 12 : 4, 0, 4);
            _cards.Children.Add(head);
            AddCards([.. cards.Where(inWave.Contains)]);
        }
    }

    private void AddCards(IEnumerable<OfficeCard> cards)
    {
        var first = true;
        foreach (var card in cards)
        {
            var line = DocumentParts.Ticked(card.Done, card.Title, "Muted", () => Scene.OpenCard(Store, card.Number));
            if (!first)
            {
                line.Margin = new Thickness(0, 3, 0, 0);
            }

            first = false;
            _cards.Children.Add(line);
        }
    }

    /// «Карточки 2 из 3», and «все на сегодня» that puts the open cards into today (F does it too).
    private FrameworkElement CardsHead(OfficeRelease release, IReadOnlyList<OfficeCard> cards)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(DocumentParts.Head(Strings.OfficePropCards, string.Format(CultureInfo.InvariantCulture, Strings.OfficeOf, cards.Count(c => c.Done), cards.Count)));
        if (!release.Shipped)
        {
            var today = DocumentParts.Link(Strings.OfficeAllToday, "QuietText", FocusToday);
            today.Margin = new Thickness(16, 0, 0, 0);
            head.Children.Add(today);
        }

        return head;
    }

    private void FocusToday()
    {
        if (_release is { Shipped: false } release)
        {
            Change(o => OfficeDay.MoveRelease(o, release.Number, Horizon.Today, OfficeStore.Now));
        }
    }

    /// «[ ] Новая карточка в релизе»: Enter makes the card in Later of the deck, in this
    /// release.
    private FrameworkElement NewCardRow()
    {
        _newCard.KeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Open) && _newCard.Text.Trim().Length > 0 && _release is { } release)
            {
                e.Handled = true;
                var title = _newCard.Text;
                _newCard.Text = "";
                Change(o => OfficeCards.Add(o, release.Deck, title, OfficeStore.Now, OfficeActor.Owner, release: release.Number));
            }
            else if (InputKeys.IsKey(e.Key, InputAction.Back) && _newCard.Text.Length > 0)
            {
                e.Handled = true;
                _newCard.Text = "";
            }
        };

        return NewLine(_newCard, Area ? Strings.OfficeGoalNewCard : Strings.OfficeReleaseNewCard);
    }

    /// The field of a new line at the end of a list: «[ ]» and the words.
    private static FrameworkElement NewLine(TextBox field, string hint)
    {
        var mark = SignMark.Create(Aiko.Core.Series.StateSign.Open);
        mark.Margin = new Thickness(0, 0, DocumentParts.SignGap, 0);
        var row = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 3, 0, 0) };
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(mark);
        row.Children.Add(OfficeFields.Placeholder(field, hint));
        return row;
    }

    /// «[ ] Новый критерий»: Enter adds it, to the release or to the drafts of a new one.
    private FrameworkElement NewCriterionRow()
    {
        _newCriterion.KeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Open) && _newCriterion.Text.Trim().Length > 0)
            {
                e.Handled = true;
                var text = _newCriterion.Text;
                _newCriterion.Text = "";
                AddCriterion(text);
            }
            else if (InputKeys.IsKey(e.Key, InputAction.Back) && _newCriterion.Text.Length > 0)
            {
                e.Handled = true;
                _newCriterion.Text = "";
            }
        };

        return NewLine(_newCriterion, Strings.OfficeCriterionNew);
    }

    private void WireFields()
    {
        // A new release: its name opens «Enter create», and Enter in the name makes it.
        _title.TextChanged += (_, _) =>
        {
            if (New)
            {
                ShowKeys();
            }
        };
        _title.KeyDown += (_, e) =>
        {
            if (New && InputKeys.IsKey(e.Key, InputAction.Open) && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                Create();
            }
        };

        OfficeFields.SaveOnLeave(_title, () => _release?.Name ?? "", name =>
        {
            if (_release is { } release)
            {
                Change(o => OfficeReleases.Edit(o, release.Number, OfficeActor.Owner, name: name));
            }
        });

        // The goal is one paragraph: Enter saves it, as the name.
        OfficeFields.SaveOnLeave(_goal, () => _release?.Goal ?? "", goal =>
        {
            if (_release is { } release)
            {
                Change(o => OfficeReleases.Edit(o, release.Number, OfficeActor.Owner, goal: goal));
            }
        });
    }

    private void AddCriterion(string text)
    {
        if (_release is { } release)
        {
            Change(o => OfficeReleases.AddCriterion(o, release.Number, text, OfficeActor.Owner));
            return;
        }

        _drafts.Add(text.Trim());
        Refresh();
    }

    private void RemoveCriterion(int index)
    {
        if (_release is { Shipped: false } release && index < release.Criteria.Count)
        {
            var criterion = release.Criteria[index];
            Change(o => OfficeReleases.RemoveCriterion(o, release.Number, criterion.Id, OfficeActor.Owner));
        }
    }

    private void RemoveDraft(int index)
    {
        _drafts.RemoveAt(index);
        Refresh();
    }

    private void Tick(int index)
    {
        if (_release is not { Shipped: false } release || index >= release.Criteria.Count)
        {
            return;
        }

        var criterion = release.Criteria[index];
        Change(o => OfficeReleases.Tick(o, release.Number, criterion.Id, !criterion.Done, OfficeActor.Owner));
    }

    /// «Выпущен 6 декабря», «Достигнута 6 декабря» for a goal.
    private string ShippedWords(DateTimeOffset at)
    {
        var day = at.ToLocalTime().ToString(Strings.Language == StringLanguage.Russian ? "d MMMM" : "MMMM d", OfficeLook.Culture);
        return string.Format(OfficeLook.Culture, Area ? Strings.OfficeReachedOn : Strings.OfficeShippedOn, day);
    }

    /// The Office under the window goes to the deck, and the main window comes forward. This window
    /// stays open beside it.
    private void OpenDeck(string code)
    {
        Scene.Go(new OfficePlace(OfficePage.Deck, code, Environment: Store.Environment.Name));
        Window.GetWindow(this)?.Owner?.Activate();
    }

    private void PickDeck(OfficeStore store, string code)
    {
        CloseList();
        _store = store;
        _deck = code;
        _refusal = null;
        Refresh();
    }

    /// Makes the new release in "later", last, and opens its own window in place of this one.
    private void Create()
    {
        if (_deck is not { } deck)
        {
            _refusal = Strings.OfficeReleaseNoDeck;
            Refresh();
            return;
        }

        if (_title.Text.Trim().Length == 0)
        {
            Keyboard.Focus(_title);
            return;
        }

        var name = _title.Text;
        var goal = _goal.Text;
        var criteria = _drafts.ToList();
        if (_newCriterion.Text.Trim().Length > 0)
        {
            criteria.Add(_newCriterion.Text.Trim());
        }

        var result = Store.Change(o => OfficeReleases.Add(o, deck, name, goal, criteria, OfficeActor.Owner));
        if (result is { Done: true, Number: { } number })
        {
            CloseWindow();
            Scene.OpenRelease(Store, number);
            return;
        }

        Say(OfficeLook.Refusal(result, Area));
    }

    /// One change by the person. A refusal is said under the properties until the next change.
    private void Change(Func<OfficeData, OfficeResult> change)
    {
        _refusal = null;
        _notice = null;
        Say(OfficeLook.Refusal(Store.Change(change), Area));
    }

    private void Say(string? words)
    {
        _refusal = words;
        if (_refusal is not null)
        {
            Refresh();
        }
    }

    private void CloseList()
    {
        if (_list is not null)
        {
            _list.IsOpen = false;
            _list = null;
        }
    }
}
