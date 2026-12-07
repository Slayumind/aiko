using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The window of a release or a goal (mock-rw2, D-515, D-553), the same window as a card's: the
/// name; the properties as pairs — the deck opens with a click, the month is chosen in brackets, the
/// cards done, the session; the goal; the criteria with their flat bar, ticked by a click or Space;
/// the cards of the release, a click opens one. The actions are pairs of the keys line
/// (DocumentKeys): S ships when every criterion is ticked. Ship is a moment: the divisions light up
/// one by one and the name gets «[x]»; the window stays and says when it shipped.
///
/// Without a number the page makes a new release: the same fields, empty, and Cancel and Create.
sealed class OfficeReleasePage : OfficeDocumentPage
{
    private readonly int? _number;
    private readonly bool _deckGiven;

    private readonly TextBlock _shippedMark = Text("[x]", "TextTitle", "Positive", FontWeights.Normal);
    private readonly TextBox _title = OfficeFields.Bare("TextTitle", "Ink", FontWeights.Medium);
    private readonly Border _shippedLine = new() { Margin = new Thickness(0, 10, 0, 8) };
    private readonly StackPanel _properties = new();
    private readonly Border _said = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _goal = OfficeFields.Bare("TextSmall", "Muted", FontWeights.Normal);
    private readonly Border _criteriaHead = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly FlatBar _bar = new() { Height = 8, Margin = new Thickness(0, 8, 0, 8) };
    private readonly StackPanel _criteria = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _newCriterion = OfficeFields.Bare("TextSmall", "Ink", FontWeights.Normal);
    private readonly FrameworkElement _newCriterionRow;
    private readonly Border _cardsHead = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly StackPanel _cards = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _newCard = OfficeFields.Bare("TextSmall", "Ink", FontWeights.Normal);
    private readonly FrameworkElement _newCardRow;
    private readonly FrameworkElement _buttons;

    /// The criteria of a new release before it is made.
    private readonly List<string> _drafts = [];

    private string? _deck;
    private OfficeRelease? _release;
    private OfficeStore _store;
    private bool _gone;
    private bool? _wasShipped;
    private int _lit = int.MaxValue;
    private int _current;
    private string? _refusal;
    private Popup? _list;

    public OfficeReleasePage(OfficeScene scene, OfficeStore store, int? number, string? deck, Action close)
        : base(scene, close)
    {
        _store = store;
        _number = number;
        _deck = deck;
        _deckGiven = deck is not null;
        _release = number is { } known ? store.Office.FindRelease(known) : null;
        _newCriterionRow = NewCriterionRow();
        _newCardRow = NewCardRow();
        _buttons = Buttons();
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

    public override string WindowTitle => _release?.Name ?? (Area ? Strings.OfficeNewGoal : Strings.OfficeNewRelease);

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
        Fill(_said, _refusal is null ? null : DocumentParts.Line(_refusal, "Caution"));
        ShowCriteria(deck);
        _newCriterionRow.Visibility = shipped ? Visibility.Collapsed : Visibility.Visible;
        _newCardRow.Visibility = _release is { Shipped: false } ? Visibility.Visible : Visibility.Collapsed;
        ShowCards(office);
        _buttons.Visibility = New ? Visibility.Visible : Visibility.Collapsed;

        // Ship is a moment when it happens while the window is open (mock-rw2).
        if (_wasShipped == false && shipped && _release is { } shippedRelease)
        {
            LightOneByOne(shippedRelease.Criteria.Count, lit =>
            {
                _lit = lit;
                _bar.Show(DocumentParts.Divisions(shippedRelease.Criteria.Select(c => c.Done), OfficeLook.DeckBrush(deck?.Color), lit));
            });
        }

        _wasShipped = _release is null ? null : shipped;
        ShowKeys();
    }

    protected override IReadOnlyList<DocumentKey> Keys() => _release is { } release
        ? DocumentKeys.Release(new ReleaseWindowState(release.Criteria.Count, release.Criteria.Count(c => !c.Done), release.Shipped, Area, Session() is not null, Deleting))
        : [];

    protected override void Do(DocumentAction action)
    {
        if (_release is not { } release)
        {
            return;
        }

        switch (action)
        {
            case DocumentAction.Session when Session() is { } link:
                Scene.OpenSession(link.Session);
                break;
            case DocumentAction.Session:
                Scene.StartReleaseSession(Store, release.Number);
                break;
            case DocumentAction.Tick:
                Tick(_current);
                break;
            case DocumentAction.Ship:
                Change(o => OfficeReleases.Ship(o, release.Number, OfficeStore.Now, OfficeActor.Owner));
                break;
            case DocumentAction.Deck:
                OpenDeck(release.Deck);
                break;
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

    /// ↑ and ↓ move the current criterion, Ctrl+Del takes it out, F puts the release into today.
    protected override bool OwnKey(Key key)
    {
        if (Deleting || _release is not { } open)
        {
            return false;
        }

        var action = InputKeys.NameOf(key, Keyboard.Modifiers) is { } name ? InputMap.ActionOf(name, [InputAction.Today, InputAction.RemoveItem, InputAction.Pick]) : null;
        if (action == InputAction.Today)
        {
            FocusToday();
            return true;
        }

        if (action == InputAction.RemoveItem)
        {
            RemoveCriterion(_current);
            return true;
        }

        if (action != InputAction.Pick || open is not { Criteria.Count: > 0 } release)
        {
            return false;
        }

        _current = Math.Clamp(_current + InputKeys.Step(key), 0, release.Criteria.Count - 1);
        Refresh();
        BringIntoSight(_criteria.Children[_current] as FrameworkElement);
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
        _buttons.Margin = new Thickness(0, 16, 0, 0);
        foreach (var part in new[] { title, _shippedLine, _properties, _said, goal, _criteriaHead, _bar, _criteria, _newCriterionRow, _cardsHead, _cards, _newCardRow, _buttons })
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
    private SessionLink? Session() => _release is { } release
        ? Store.Office.Sessions.Where(s => s.Release == release.Number && EnvironmentOf(s) is not null).OrderBy(s => s.Since).FirstOrDefault()
        : null;

    private string? EnvironmentOf(SessionLink link) =>
        Scene.SessionEnvironment is { } lookup ? lookup(link.Session) : Store.Environment.Name;

    /// «Критерии отмечено 3 из 4», the bar and the criteria. As in the checklist of a card, the
    /// current criterion, which ↑, ↓ and Space work on, is ink and the others are muted; a shipped
    /// release has no current one. A new release shows the criteria typed so far.
    private void ShowCriteria(OfficeDeck? deck)
    {
        var ticks = _release?.Criteria.Select(c => (c.Done, c.Text)).ToList() ?? [.. _drafts.Select(d => (false, d))];
        Fill(_criteriaHead, ticks.Count == 0 ? null : DocumentParts.Head(Strings.OfficeCriteriaHead, string.Format(CultureInfo.InvariantCulture, Strings.OfficeTickedOf, ticks.Count(t => t.Done), ticks.Count)));
        _bar.Visibility = ticks.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _bar.Show(DocumentParts.Divisions(ticks.Select(t => t.Done), OfficeLook.DeckBrush(deck?.Color), _lit));
        _current = Math.Clamp(_current, 0, Math.Max(0, ticks.Count - 1));
        _criteria.Children.Clear();
        foreach (var (done, text) in ticks)
        {
            var at = _criteria.Children.Count;
            var line = _release is { } release
                ? DocumentParts.Ticked(done, text, release.Shipped ? "Ink" : "Muted", current: !release.Shipped && at == _current, () =>
                {
                    _current = at;
                    Tick(at);
                }, release.Shipped ? null : () => RemoveCriterion(at), Strings.OfficeCriterionDelete)
                : DocumentParts.Ticked(done, text, "Ink", current: false, null, () => RemoveDraft(at), Strings.OfficeCriterionDelete);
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

        var cards = office.Cards
            .Where(c => c.Release == release.Number)
            .OrderBy(c => c.Status switch { CardStatus.Todo => 0, CardStatus.Backlog => 1, _ => 2 })
            .ThenBy(c => c.Position)
            .ToList();
        Fill(_cardsHead, cards.Count == 0 ? null : CardsHead(release, cards));
        foreach (var card in cards)
        {
            var line = DocumentParts.Ticked(card.Status == CardStatus.Done, card.Title, "Muted", current: false, () => Scene.OpenCard(Store, card.Number));
            if (_cards.Children.Count > 0)
            {
                line.Margin = new Thickness(0, 3, 0, 0);
            }

            _cards.Children.Add(line);
        }
    }

    /// «Карточки 2 из 3», and «все на сегодня» that puts the open cards into today (F does it too).
    private FrameworkElement CardsHead(OfficeRelease release, IReadOnlyList<OfficeCard> cards)
    {
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(DocumentParts.Head(Strings.OfficePropCards, string.Format(CultureInfo.InvariantCulture, Strings.OfficeOf, cards.Count(c => c.Status == CardStatus.Done), cards.Count)));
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
            Change(o => OfficeDay.FocusRelease(o, release.Number, FocusList.Today, OfficeActor.Owner));
        }
    }

    /// «[ ] Новая карточка в релизе»: Enter makes the card in the backlog of the deck, in this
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

    private FrameworkElement Buttons()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = Flat(Strings.Cancel, CloseWindow, ghost: false);
        cancel.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(cancel);
        row.Children.Add(Flat(Strings.Create, Create, ghost: false, main: true));
        return row;
    }

    private void WireFields()
    {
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
