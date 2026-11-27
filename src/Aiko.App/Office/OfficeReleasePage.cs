using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// What the window of a release or a goal shows (D-515): a document in one column, as the window of
/// a card. The name, a row of chips for the deck, the month of the roadmap and the cards done; the
/// goal; the criteria with their ticks; the cards of the release. The actions are icons in the bar:
/// ship (reached for a goal), the whole release in focus for today, a session for the release,
/// delete. Ship waits for every criterion, as done waits for the checklist of a card (D-480).
///
/// Without a number the page makes a new release: the same fields, empty, and Cancel and Create.
sealed class OfficeReleasePage : Grid, IOfficePage
{
    private readonly OfficeScene _scene;
    private readonly int? _number;
    private readonly bool _deckGiven;
    private readonly Action _close;

    private readonly Border _bar = new();
    private readonly ScrollViewer _scroll = new() { Style = OfficeParts.StyleOf("QuietScroll"), Focusable = false };
    private readonly TextBox _title = OfficeFields.Bare("TextTitle", "Ink", FontWeights.Medium);
    private readonly Border _chips = new();
    private readonly Border _note = new();
    private readonly TextBox _goal = OfficeFields.Bare("TextBody", "Muted", FontWeights.Normal);
    private readonly Border _criteria = new();
    private readonly TextBox _newCriterion = OfficeFields.Bare("TextBody", "Ink", FontWeights.Normal);
    private readonly Border _cards = new();
    private readonly TextBox _newCard = OfficeFields.Bare("TextBody", "Ink", FontWeights.Normal);
    private readonly Grid _dialogLayer = new() { Visibility = Visibility.Collapsed };

    /// The criteria of a new release before it is made.
    private readonly List<string> _drafts = [];

    private FrameworkElement? _newCriterionRow;
    private FrameworkElement? _newCardRow;
    private FrameworkElement? _buttons;
    private string? _deck;
    private OfficeRelease? _release;
    private bool _gone;
    private string? _said;
    private Popup? _list;

    public OfficeReleasePage(OfficeScene scene, OfficeStore store, int? number, string? deck, Action close)
    {
        _scene = scene;
        _store = store;
        _number = number;
        _deck = deck;
        _deckGiven = deck is not null;
        _close = close;
        _release = number is { } known ? store.Office.FindRelease(known) : null;
        Background = Tokens.Brush("Background");

        var page = new DockPanel();
        var bar = new DockPanel { Height = OfficeCardPage.BarHeight + 1 };
        var line = new Rule();
        DockPanel.SetDock(line, Dock.Bottom);
        bar.Children.Add(line);
        bar.Children.Add(_bar);
        DockPanel.SetDock(bar, Dock.Top);
        page.Children.Add(bar);
        page.Children.Add(_scroll);
        Children.Add(page);
        Children.Add(_dialogLayer);

        _scroll.Content = Body();
        WireFields();
        Refresh();
        if (number is null)
        {
            Dispatcher.BeginInvoke(() => Keyboard.Focus(_title), System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    /// The store of the environment of the release. A new release without a deck takes the store
    /// of the deck chosen for it.
    private OfficeStore _store;

    private OfficeStore Store => _store;

    private bool New => _number is null;

    private bool Area => Store.Office.FindDeck(_release?.Deck ?? _deck ?? "")?.Kind == DeckKind.Area;

    public string WindowTitle => _release?.Name ?? (Area ? Strings.OfficeNewGoal : Strings.OfficeNewRelease);

    public bool CloseQuestion()
    {
        if (_dialogLayer.Visibility != Visibility.Visible)
        {
            return false;
        }

        _dialogLayer.Visibility = Visibility.Collapsed;
        _dialogLayer.Children.Clear();
        return true;
    }

    /// Draws the page again from the store. A field the person types in keeps its text.
    public void Refresh()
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
                    _close();
                }

                return;
            }

            _release = release;
        }

        var deck = office.FindDeck(_release?.Deck ?? _deck ?? "");
        _bar.Child = Bar(office, deck);
        if (!_title.IsKeyboardFocusWithin && _release is not null)
        {
            _title.Text = _release.Name;
        }

        if (!_goal.IsKeyboardFocusWithin && _release is not null)
        {
            _goal.Text = _release.Goal;
        }

        _chips.Child = Chips(office, deck);
        var moved = _release is null ? null : OfficeLook.Moved(_release, OfficeStore.Today);
        Fill(_note, _said is not null ? Said(_said) : moved);
        Fill(_criteria, Criteria());
        Fill(_cards, _release is null ? null : Cards(office, _release));

        var open = _release?.Shipped != true;
        _newCriterionRow!.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        _newCriterionRow.Margin = new Thickness(0, _criteria.Child is null ? 14 : 0, 0, 0);
        _newCardRow!.Visibility = _release is { Shipped: false } ? Visibility.Visible : Visibility.Collapsed;
        _buttons!.Visibility = New ? Visibility.Visible : Visibility.Collapsed;
        _title.IsReadOnly = _goal.IsReadOnly = !open;
    }

    private static void Fill(Border slot, FrameworkElement? child)
    {
        slot.Child = child;
        slot.Visibility = child is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private FrameworkElement Body()
    {
        _newCriterionRow = OfficeFields.NewTickRow(_newCriterion, Strings.OfficeCriterionNew, AddCriterion);
        _newCardRow = NewCardRow();
        _buttons = Buttons();

        var body = new StackPanel { Margin = new Thickness(OfficeParts.Gutter, 18, OfficeParts.Gutter, 18) };
        body.Children.Add(OfficeFields.Placeholder(_title, Area ? Strings.OfficeGoalName : Strings.OfficeReleaseName));
        foreach (var part in new[] { _chips, _note, OfficeFields.Placeholder(_goal, Area ? Strings.OfficeGoalGoalHint : Strings.OfficeReleaseGoalHint), _criteria, _newCriterionRow, _cards, _newCardRow, _buttons })
        {
            part.Margin = new Thickness(0, 14, 0, 0);
            body.Children.Add(part);
        }

        _note.Margin = new Thickness(0, 6, 0, 0);
        _newCardRow.Margin = new Thickness(0, 2, 0, 0);
        return body;
    }

    /// The deck and "release" or "goal" on the left, the actions on the right. It is also the title
    /// bar the window is dragged by.
    private FrameworkElement Bar(OfficeData office, OfficeDeck? deck)
    {
        var who = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(OfficeParts.Gutter, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        who.Children.Add(OfficeLook.DeckIcon(deck, GlyphSize.Small));
        var kind = New ? (Area ? Strings.OfficeNewGoal : Strings.OfficeNewRelease).ToLower(CultureInfo.CurrentCulture) : Area ? Strings.OfficeGoal : Strings.OfficeReleaseWord;
        var words = Text(deck is null ? kind : $"{deck.Name} · {kind}", "TextSmall", "QuietText", FontWeights.Normal);
        words.Margin = new Thickness(8, 0, 0, 0);
        who.Children.Add(words);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        if (_release is { Shipped: false } release)
        {
            var open = release.Criteria.Count(c => !c.Done);
            var shipTip = Area ? Strings.OfficeGoalReachTip : Strings.OfficeReleaseShipTip;
            actions.Children.Add(open > 0
                ? OffAction("rocket-lunch", OfficeLook.Refusal(OfficeResult.Refused(office, OfficeRefusal.OpenCriteria, open), Area)!)
                : IconAction("rocket-lunch", shipTip, Ship, hoverTone: "Positive"));
            actions.Children.Add(IconAction("location-crosshairs", Area ? Strings.OfficeGoalFocusTip : Strings.OfficeReleaseFocusTip, () => Do(o => OfficeDay.FocusRelease(o, release.Number, FocusList.Today, OfficeActor.Owner))));
            actions.Children.Add(IconAction("square-terminal", Area ? Strings.OfficeGoalSessionTip : Strings.OfficeReleaseSessionTip, () => _scene.StartReleaseSession(Store, release.Number)));
            actions.Children.Add(IconAction("trash", Area ? Strings.OfficeGoalDeleteTip : Strings.OfficeReleaseDeleteTip, AskDelete, hoverTone: "Destructive"));
            actions.Children.Add(new Rule { Orientation = Orientation.Vertical, Margin = new Thickness(4, 9, 4, 9) });
        }

        actions.Children.Add(CloseAction(Strings.OfficeCardCloseTip, _close));

        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Right);
        row.Children.Add(actions);
        row.Children.Add(who);
        return row;
    }

    /// The deck, the month of the roadmap and the cards done. The month is changed by its list, as
    /// a drag in the roadmap does (D-474). A new release chooses its deck when none was given.
    private FrameworkElement Chips(OfficeData office, OfficeDeck? deck)
    {
        var chips = new WrapPanel { Margin = new Thickness(0, 0, -8, -8) };
        Func<FrameworkElement, UIElement[]>? decks = New && !_deckGiven
            ? _ => [.. _scene.Stores.SelectMany(store => store.Office.Decks.Select(d => OfficeParts.ChoiceRow(d.Name, d.Code == _deck, () => PickDeck(store, d.Code))))]
            : null;
        chips.Children.Add(!New && deck is not null
            ? OfficeFields.LinkChip(Strings.OfficeChipDeck, deck.Name, Strings.OfficeChipDeckTip, () => OpenDeck(deck.Code))
            : Chip(Strings.OfficeChipDeck, deck?.Name ?? Strings.OfficeChipChoose, deck is null, decks));

        var today = OfficeStore.Today;
        var month = today.ToDateTime(TimeOnly.MinValue);
        string Column(RoadmapColumn column) => column switch
        {
            RoadmapColumn.ThisMonth => string.Format(OfficeLook.Culture, Strings.OfficeThisMonth, month),
            RoadmapColumn.NextMonth => string.Format(OfficeLook.Culture, Strings.OfficeNextMonth, month.AddMonths(1)),
            _ => Strings.OfficeLater,
        };

        if (_release is { } release)
        {
            if (release.Shipped)
            {
                chips.Children.Add(Chip(Strings.OfficeChipMonth, Area ? Strings.OfficeReached : Strings.OfficeShipped, false, null));
            }
            else
            {
                var now = OfficeReleases.ColumnOf(release, today);
                chips.Children.Add(Chip(Strings.OfficeChipMonth, Column(now), false, _ =>
                    [.. Enum.GetValues<RoadmapColumn>().Select(c => OfficeParts.ChoiceRow(Column(c), c == now, () => Do(o => OfficeReleases.Plan(o, release.Number, c, today, OfficeActor.Owner))))]));
            }

            var (done, all) = OfficeReleases.Progress(office, release.Number);
            chips.Children.Add(Chip(Strings.OfficeChipCards, string.Format(CultureInfo.CurrentCulture, Strings.OfficeOf, done, all), false, null));
        }
        else
        {
            // A new release goes to "later", last: the owner puts it into a month afterwards.
            chips.Children.Add(Chip(Strings.OfficeChipMonth, Strings.OfficeLater, false, null));
        }

        return chips;
    }

    private Grid Chip(string key, string value, bool quiet, Func<FrameworkElement, UIElement[]>? choices) =>
        OfficeFields.Chip(key, value, quiet, null, choices, list =>
        {
            CloseList();
            _list = list;
        });

    /// The Office under the window goes to the deck, and the main window comes forward. This window
    /// stays open beside it.
    private void OpenDeck(string code)
    {
        _scene.Go(new OfficePlace(OfficePage.Deck, code, Environment: Store.Environment.Name));
        Window.GetWindow(this)?.Owner?.Activate();
    }

    private void PickDeck(OfficeStore store, string code)
    {
        CloseList();
        _store = store;
        _deck = code;
        _said = null;
        Refresh();
    }

    /// "criteria 1 of 6" and the criteria: a click ticks one, the cross takes it out. A new release
    /// shows the criteria typed so far.
    private FrameworkElement? Criteria()
    {
        var rows = new List<UIElement>();
        if (_release is { } release)
        {
            rows.AddRange(release.Criteria.Select(c => OfficeFields.TickRow(
                c.Done,
                c.Text,
                () => Do(o => OfficeReleases.Tick(o, release.Number, c.Id, !c.Done, OfficeActor.Owner)),
                () => Do(o => OfficeReleases.RemoveCriterion(o, release.Number, c.Id, OfficeActor.Owner)),
                Strings.OfficeCriterionDelete)));
        }
        else
        {
            rows.AddRange(_drafts.Select((text, i) => OfficeFields.TickRow(false, text, () => { }, () => RemoveDraft(i), Strings.OfficeCriterionDelete)));
        }

        if (rows.Count == 0)
        {
            return null;
        }

        var list = new StackPanel();
        var done = _release?.Criteria.Count(c => c.Done) ?? 0;
        var head = OfficeParts.SectionLabel(string.Format(CultureInfo.CurrentCulture, Strings.OfficeCriteriaCount, done, rows.Count));
        head.Margin = new Thickness(0, 0, 0, OfficeParts.LabelGap);
        list.Children.Add(head);
        foreach (var row in rows)
        {
            list.Children.Add(row);
        }

        return list;
    }

    private void AddCriterion(string text)
    {
        if (_release is { } release)
        {
            Do(o => OfficeReleases.AddCriterion(o, release.Number, text, OfficeActor.Owner));
            return;
        }

        _drafts.Add(text.Trim());
        Refresh();
    }

    private void RemoveDraft(int index)
    {
        _drafts.RemoveAt(index);
        Refresh();
    }

    /// "cards · 6" and the cards of the release: the status in quiet words, the title and the
    /// reference. A click opens the window of the card.
    private FrameworkElement? Cards(OfficeData office, OfficeRelease release)
    {
        var cards = office.Cards
            .Where(c => c.Release == release.Number)
            .OrderBy(c => c.Status switch { CardStatus.Todo => 0, CardStatus.Backlog => 1, _ => 2 })
            .ThenBy(c => c.Position)
            .ToList();
        var list = new StackPanel();
        var head = OfficeParts.SectionLabel(string.Format(CultureInfo.CurrentCulture, Strings.OfficeReleaseCardsCount, cards.Count));
        head.Margin = new Thickness(0, 0, 0, OfficeParts.LabelGap);
        list.Children.Add(head);
        foreach (var card in cards)
        {
            list.Children.Add(CardRow(release, card));
        }

        return list;
    }

    private FrameworkElement CardRow(OfficeRelease release, OfficeCard card)
    {
        var done = card.Status == CardStatus.Done;
        var status = Mono(OfficeLook.StatusWord(card.Status), "QuietText");
        // The quiet words are smaller than the title: 2 down puts them on its first line.
        status.Width = 72;
        status.Margin = new Thickness(0, 2, 0, 0);
        status.VerticalAlignment = VerticalAlignment.Top;
        var reference = Mono($"{release.Deck}-{card.Number}", "QuietText");
        reference.Margin = new Thickness(12, 2, 0, 0);
        reference.VerticalAlignment = VerticalAlignment.Top;
        var title = Text(card.Title, "TextBody", done ? "Muted" : "Ink", FontWeights.Normal);
        title.TextWrapping = TextWrapping.Wrap;

        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(status, Dock.Left);
        line.Children.Add(status);
        DockPanel.SetDock(reference, Dock.Right);
        line.Children.Add(reference);
        line.Children.Add(title);

        var row = OfficeFields.Outdented(line, 2);
        row.Cursor = Cursors.Hand;
        LightOnHover(row);
        row.MouseLeftButtonUp += (_, _) => _scene.OpenCard(Store, card.Number);
        return row;
    }

    /// "+ New card in this release": Enter makes the card in the backlog of the deck, in this release.
    private FrameworkElement NewCardRow()
    {
        _newCard.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _newCard.Text.Trim().Length > 0 && _release is { } release)
            {
                e.Handled = true;
                var title = _newCard.Text;
                _newCard.Text = "";
                Do(o => OfficeCards.Add(o, release.Deck, title, OfficeStore.Now, OfficeActor.Owner, release: release.Number));
            }
            else if (e.Key == Key.Escape && _newCard.Text.Length > 0)
            {
                e.Handled = true;
                _newCard.Text = "";
            }
        };

        var plus = Glyph.Draw("plus", GlyphSize.Small, "QuietText");
        plus.Margin = new Thickness(0, 0, 8, 0);
        plus.VerticalAlignment = VerticalAlignment.Center;
        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(plus, Dock.Left);
        line.Children.Add(plus);
        line.Children.Add(OfficeFields.Placeholder(_newCard, Area ? Strings.OfficeGoalNewCard : Strings.OfficeReleaseNewCard));
        return new Border { Child = OfficeFields.Outdented(line, 2) };
    }

    private FrameworkElement Buttons()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = Flat(Strings.Cancel, _close, ghost: false);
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
                Do(o => OfficeReleases.Edit(o, release.Number, OfficeActor.Owner, name: name));
            }
        });

        // The goal is one paragraph: Enter saves it, as the name.
        OfficeFields.SaveOnLeave(_goal, () => _release?.Goal ?? "", goal =>
        {
            if (_release is { } release)
            {
                Do(o => OfficeReleases.Edit(o, release.Number, OfficeActor.Owner, goal: goal));
            }
        });
    }

    /// Makes the new release in "later", last, and opens its own window in place of this one.
    private void Create()
    {
        if (_deck is not { } deck)
        {
            _said = Strings.OfficeReleaseNoDeck;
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
            _close();
            _scene.OpenRelease(Store, number);
            return;
        }

        if (OfficeLook.Refusal(result, Area) is { } words)
        {
            _said = words;
            Refresh();
        }
    }

    private void Ship()
    {
        // A shipped release has nothing left to do in its window: it closes, and the release is
        // still there in the roadmap and the archive.
        if (_release is { } release && Do(o => OfficeReleases.Ship(o, release.Number, OfficeStore.Now, OfficeActor.Owner)).Done)
        {
            _close();
        }
    }

    private void AskDelete()
    {
        if (_release is not { } release)
        {
            return;
        }

        var body = string.Format(CultureInfo.CurrentCulture, Area ? Strings.OfficeGoalDeleteBody : Strings.OfficeReleaseDeleteBody, release.Name);
        OfficeFields.Ask(_dialogLayer, Area ? Strings.OfficeGoalDeleteTitle : Strings.OfficeReleaseDeleteTitle, body, Strings.OfficeDelete, () =>
        {
            CloseQuestion();
            Do(o => OfficeReleases.Delete(o, release.Number, OfficeActor.Owner));
        }, () => CloseQuestion());
    }

    private static FrameworkElement Said(string words)
    {
        var text = Text(words, "TextSmall", "Caution", FontWeights.Normal);
        text.TextWrapping = TextWrapping.Wrap;
        return text;
    }

    /// One change by the person. A refusal is said under the chips until the next change.
    private OfficeResult Do(Func<OfficeData, OfficeResult> change)
    {
        CloseList();
        _said = null;
        var result = Store.Change(change);
        _said = OfficeLook.Refusal(result, Area);
        if (_said is not null)
        {
            Refresh();
        }

        return result;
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
