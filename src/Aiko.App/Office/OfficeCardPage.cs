using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The window of a card (mock-cw2, D-479, D-553): the title; the properties as pairs — the deck and
/// the release open with a click, «when» is chosen in brackets, the session says where it runs; the
/// description; the checklist with its flat bar, an item ticked by a click; the comments, C writes
/// one. The actions are pairs of the keys line (DocumentKeys). Done is a moment: the
/// divisions light up one by one and the title gets «[x]». It draws itself again when the Office
/// changes, also when an agent edits the card.
sealed class OfficeCardPage : OfficeDocumentPage
{
    private readonly int _number;

    private readonly TextBlock _doneMark = SignMark.Title(Aiko.Core.Series.StateSign.Done);
    private readonly TextBox _title = OfficeFields.Bare("TextTitle", "Ink", FontWeights.Medium);
    private readonly Border _doneLine = new() { Margin = new Thickness(0, 10, 0, 8) };
    private readonly StackPanel _properties = new();
    private readonly Border _said = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _description = OfficeFields.Bare("TextSmall", "Muted", FontWeights.Normal);
    private readonly Border _checklistHead = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly FlatBar _bar = new() { Height = FlatBar.Thick, Margin = new Thickness(0, 8, 0, 8) };
    private readonly StackPanel _items = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _newItem = OfficeFields.Bare("TextSmall", "Ink", FontWeights.Normal);
    private readonly Border _commentsHead = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly StackPanel _comments = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _comment = OfficeFields.Bare("TextSmall", "Ink", FontWeights.Normal);
    private readonly FrameworkElement _commentField;
    private readonly LinkedField _descriptionField;
    private FrameworkElement? _newItemRow;

    private OfficeCard? _card;
    private bool _gone;
    private bool? _wasDone;
    private int _lit = int.MaxValue;
    private bool _writing;

    private const int MentionsShown = 3;
    private bool _allMentions;

    /// The decisions and the files of the deck, none until they are read.
    private DeckSources _sources = DeckSources.None;
    private string? _refusal;

    /// The list of releases while it is open.
    private System.Windows.Controls.Primitives.Popup? _list;

    public OfficeCardPage(IDocumentHost scene, OfficeStore store, int number, Action close)
        : base(scene, close)
    {
        Store = store;
        _number = number;
        _descriptionField = new LinkedField(_description, Strings.OfficeCardDescription) { Margin = new Thickness(0, 16, 0, 6) };
        _commentField = CommentField();
        BuildBody();
        WireFields();
        Refresh();
    }

    /// The store of the environment the card lives in.
    private OfficeStore Store { get; }

    public override OfficeWork Work => new(Store, WorkKind.Card, _number);

    public override bool Shows(OfficeStore store, int? number) => store == Store && number == _number;

    /// Draws the card again from the store. A field the person types in keeps its text.
    public override void Refresh()
    {
        if (Store.Office.FindCard(_number) is not { } card)
        {
            // Archived or deleted, here or by an agent: the window has nothing to show.
            if (!_gone)
            {
                _gone = true;
                CloseWindow();
            }

            return;
        }

        _card = card;
        var office = Store.Office;
        var deck = office.FindDeck(card.Deck);
        var done = card.Done;
        Where(Store.Environment.Name + " · " + Strings.OfficeWindowCard);
        if (!_title.IsKeyboardFocusWithin)
        {
            _title.Text = card.Title;
        }

        if (!_description.IsKeyboardFocusWithin)
        {
            _description.Text = Checklist.Prose(card.Description);
        }

        _sources = DeckProjects.Get(deck, Refresh);
        _descriptionField.Show(Linked);
        _doneMark.Visibility = done ? Visibility.Visible : Visibility.Collapsed;
        Fill(_doneLine, done && card.DoneAt is { } at ? DoneLine(at, card.Changed) : null);
        _properties.Margin = new Thickness(0, done && card.DoneAt is not null ? 0 : 14, 0, 0);
        ShowProperties(office, card, deck);
        Fill(_said, _refusal is null ? null : DocumentParts.Line(_refusal, "Caution"));

        var items = Checklist.Items(card.Description);
        ShowChecklist(items, deck);
        _newItemRow!.Visibility = done ? Visibility.Collapsed : Visibility.Visible;
        ShowComments(card);

        // Done is a moment when it happens while the window is open.
        if (_wasDone == false && done)
        {
            var ticked = items.Count(i => i.Done);
            LightOneByOne(ticked, lit =>
            {
                _lit = lit;
                _bar.Show(DocumentParts.Divisions(items.Select(i => i.Done), OfficeLook.DeckBrush(deck?.Color), lit));
            });
        }

        _wasDone = done;
        ShowKeys();
    }

    protected override IReadOnlyList<DocumentKey> Keys()
    {
        if (_card is not { } card)
        {
            return [];
        }

        var open = Checklist.Items(card.Description).Count(i => !i.Done);
        return DocumentKeys.Card(new CardWindowState(open, card.Done, Session() is not null, Deleting));
    }

    protected override void Do(DocumentAction action)
    {
        switch (action)
        {
            case DocumentAction.Session:
                Scene.EnterSession(Store, WorkKind.Card, _number);
                break;
            case DocumentAction.Comment:
                WriteComment();
                break;
            case DocumentAction.Edit:
                EditField(_title);
                break;
            case DocumentAction.Done:
                Change(o => OfficeCards.Done(o, _number, OfficeStore.Now));
                break;
            case DocumentAction.Undone:
                Change(o => OfficeCards.Move(o, _number, Horizon.Today, OfficeStore.Now));
                break;
            case DocumentAction.Archive:
                Archive();
                break;
        }
    }

    protected override (string Text, string Name)? StripWords() =>
        _card is { } card ? (DocumentKeys.CardDeleteWords, DocumentKeys.Quoted(card.Title)) : null;

    protected override void DeleteForever()
    {
        var result = Store.Change(o => OfficeCards.Delete(o, _number, OfficeActor.Owner));
        if (result.Done)
        {
            CloseWindow();
            return;
        }

        Say(OfficeLook.Refusal(result));
    }

    private void BuildBody()
    {
        DocumentParts.Title(_title);
        DocumentParts.Paragraph(_description);
        _doneMark.Margin = new Thickness(0, 0, 10, 0);
        _doneMark.VerticalAlignment = VerticalAlignment.Top;
        var title = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_doneMark, Dock.Left);
        title.Children.Add(_doneMark);
        title.Children.Add(DocumentParts.Headed(_title, _title));

        var newItem = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 3, 0, 0) };
        _newItemRow = newItem;
        var mark = SignMark.Create(Aiko.Core.Series.StateSign.Open);
        mark.Margin = new Thickness(0, 0, DocumentParts.SignGap, 0);
        DockPanel.SetDock(mark, Dock.Left);
        newItem.Children.Add(mark);
        newItem.Children.Add(OfficeFields.Placeholder(_newItem, Strings.OfficeChecklistNew));

        foreach (var part in new FrameworkElement[] { title, _doneLine, _properties, _said, _descriptionField, _checklistHead, _bar, _items, newItem, _commentsHead, _comments, _commentField })
        {
            Body.Children.Add(part);
        }
    }

    /// The pairs: deck, release, when, session, then type and repeat.
    private void ShowProperties(OfficeData office, OfficeCard card, OfficeDeck? deck)
    {
        _properties.Children.Clear();
        Add(Strings.OfficePropDeck, DocumentParts.Deck(deck, deck?.Name ?? Strings.OfficeInbox, deck is null ? null : () => OpenDeck(deck.Code)));
        if (deck is not null)
        {
            var release = card.Release is { } r ? office.FindRelease(r) : null;
            Add(deck.Kind == DeckKind.Area ? Strings.OfficePropGoal : Strings.OfficePropRelease, ReleaseLine(office, deck, release));

            // The wave shows only for a card that is in one (D-592).
            if (release is not null && card.Wave is { } id && release.Waves.FirstOrDefault(w => w.Id == id) is { } wave)
            {
                Add(Strings.OfficePropWave, WaveLine(release, wave));
            }
        }

        Add(Strings.OfficePropWhen, When(card));
        if (CardLinks.Mentions(office, _number) is { Count: > 0 } mentions)
        {
            Add(Strings.OfficePropMentions, Mentions(mentions));
        }

        Add(Strings.OfficePropSession, SessionLine());
        Add(Strings.OfficePropType, Choice(Enum.GetValues<CardType>(), card.Type, OfficeLook.TypeWord, type => Change(o => OfficeCards.Edit(o, _number, type: type))));
        Add(Strings.OfficePropRepeat, Repeat(card));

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

    /// The cards whose words name this one, the first three and «ещё 9» that shows the rest (D-644).
    private StackPanel Mentions(IReadOnlyList<OfficeCard> cards)
    {
        var rows = new StackPanel();
        var shown = _allMentions || cards.Count <= MentionsShown + 1 ? cards.Count : MentionsShown;
        foreach (var card in cards.Take(shown))
        {
            Put(DocumentParts.Link(card.Title, "Muted", () => OpenLink(Store, null, new CardLink(CardLinkKind.Card, card.Number.ToString(CultureInfo.InvariantCulture), card.Title))));
        }

        if (shown < cards.Count)
        {
            Put(DocumentParts.Link(string.Format(OfficeLook.Culture, Strings.OfficeSettingsMore, cards.Count - shown), "QuietText", () =>
            {
                _allMentions = true;
                Refresh();
            }));
        }

        return rows;

        void Put(TextBlock row)
        {
            row.HorizontalAlignment = HorizontalAlignment.Left;
            row.Margin = new Thickness(0, rows.Children.Count == 0 ? 0 : 2, 0, 0);
            rows.Children.Add(row);
        }
    }

    /// The words of the card with the names in them that lead somewhere.
    private TextBlock Linked(string text) =>
        DocumentParts.Linked(CardLinks.Split(text, Store.Office, _number, _sources), "Muted", link => OpenLink(Store, Store.Office.FindDeck(_card?.Deck), link));

    /// «[сегодня] завтра на неделе позже»: the row of the card (D-588); a click on a word moves it
    /// there. A done card shows «готово» chosen, «готово сегодня» on the day it was done; a click on
    /// another word opens it again. Done itself is D, after the checklist.
    private WrapPanel When(OfficeCard card)
    {
        Horizon[] row = card.Done ? [.. OfficeDay.Steps, Horizon.Done] : OfficeDay.Steps;
        var words = row.Select(when => when == Horizon.Done && OfficeDay.DoneOn(card, Store.Office.Day) ? Strings.OfficeWhenDoneToday : OfficeLook.WhenWord(when));
        var choice = new BracketChoice([.. words], Array.IndexOf(row, card.When), clears: false);
        choice.Picked += at =>
        {
            if (at >= 0 && row[at] != card.When)
            {
                Change(o => OfficeCards.Move(o, _number, row[at], OfficeStore.Now));
            }
        };
        return new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left, Children = { choice } };
    }

    /// A choice of all values of a property in brackets: «бэклог [сделать] готово».
    private static BracketChoice Choice<T>(T[] values, T now, Func<T, string> word, Action<T> pick)
    {
        var choice = new BracketChoice([.. values.Select(word)], Array.IndexOf(values, now)) { HorizontalAlignment = HorizontalAlignment.Left };
        choice.Picked += at => pick(values[at]);
        return choice;
    }

    /// «[нет] каждый день раз в неделю», and for a card that repeats when it comes again and a
    /// skip of this time (D-507).
    private WrapPanel Repeat(OfficeCard card)
    {
        var row = new WrapPanel();
        row.Children.Add(Choice(Enum.GetValues<CardRepeat>(), card.Repeat, OfficeLook.RepeatWord, repeat => Change(o => OfficeDay.SetRepeat(o, _number, repeat, OfficeStore.Today))));
        if (card.Repeat != CardRepeat.None)
        {
            if (RepeatHint(card) is { } hint)
            {
                row.Children.Add(Aside(DocumentParts.Line(hint, "QuietText")));
            }

            row.Children.Add(Aside(DocumentParts.Link(Strings.OfficeRepeatSkip, "QuietText", () => Change(o => OfficeDay.Skip(o, _number, OfficeStore.Today)))));
        }

        return row;
    }

    /// The release by its name and the criterion the card serves (D-564). A click on the name opens
    /// the release (D-596, AIKO-654); «сменить» after it lists the releases of the deck and «без
    /// релиза». With no release the value is «без релиза» itself, and a click lists them. A long
    /// criterion is cut.
    private DockPanel ReleaseLine(OfficeData office, OfficeDeck deck, OfficeRelease? release)
    {
        var row = new DockPanel { LastChildFill = true };
        var none = deck.Kind == DeckKind.Area ? Strings.OfficeChipNoGoal : Strings.OfficeChipNoRelease;
        TextBlock? name = null;
        name = DocumentParts.Link(release?.Name ?? none, release is null ? "QuietText" : "Muted", () =>
        {
            if (release is not null)
            {
                OpenRelease(release.Number);
            }
            else
            {
                ReleaseList(name!, office, deck);
            }
        });
        if (release is not null)
        {
            // «сменить» takes its place first: in a narrow panel a long name is cut, not this word.
            TextBlock? change = null;
            change = DocumentParts.Link(Strings.OfficeChangeRelease, "QuietText", () => ReleaseList(change!, office, deck));
            var aside = Aside(change);
            DockPanel.SetDock(aside, Dock.Right);
            row.Children.Add(aside);
            name.TextWrapping = TextWrapping.NoWrap;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
        }

        DockPanel.SetDock(name, Dock.Left);
        row.Children.Add(name);
        if (release is not null && _card?.Criterion is { } id && release.Criteria.FirstOrDefault(c => c.Id == id) is { } criterion)
        {
            var words = PlanLook.Small(" · " + criterion.Text, "QuietText");
            words.TextTrimming = TextTrimming.CharacterEllipsis;
            words.ToolTip = criterion.Text;
            row.Children.Add(words);
            return row;
        }

        row.Children.Add(new FrameworkElement());
        return row;
    }

    /// The wave by its name and «на проде» when it is live. A click on the name lists the waves of
    /// the release and «без волны».
    private WrapPanel WaveLine(OfficeRelease release, ReleaseWave wave)
    {
        var row = new WrapPanel();
        TextBlock? name = null;
        name = DocumentParts.Link(wave.Name, "Muted", () => WaveList(name!, release));
        row.Children.Add(name);
        if (wave.Live)
        {
            row.Children.Add(Aside(DocumentParts.Line(Strings.OfficeWaveLive, "Positive")));
        }

        return row;
    }

    private void WaveList(FrameworkElement under, OfficeRelease release)
    {
        var rows = release.Waves
            .Select(w => (UIElement)OfficeParts.ChoiceRow(w.Name, _card?.Wave == w.Id, () => SetWave(w.Id)))
            .Append(OfficeParts.ChoiceRow(Strings.OfficeNoWave, _card?.Wave is null, () => SetWave(null)));
        CloseList();
        _list = OfficeParts.ChoiceList(under, rows);
        PopupZoom.Fit(_list);
        _list.IsOpen = true;
    }

    private void SetWave(int? wave)
    {
        CloseList();
        Change(o => OfficeWaves.Put(o, _number, wave));
    }

    /// The releases to pick from, and «без релиза».
    private void ReleaseList(FrameworkElement under, OfficeData office, OfficeDeck deck)
    {
        var none = deck.Kind == DeckKind.Area ? Strings.OfficeChipNoGoal : Strings.OfficeChipNoRelease;
        var rows = OfficeReleases.Roadmap(office, deck.Code, OfficeStore.Today)
            .Select(x => (UIElement)OfficeParts.ChoiceRow(x.Name, _card?.Release == x.Number, () => SetRelease(x.Number)))
            .Append(OfficeParts.ChoiceRow(none, _card?.Release is null, () => SetRelease(null)));
        CloseList();
        _list = OfficeParts.ChoiceList(under, rows);
        PopupZoom.Fit(_list);
        _list.IsOpen = true;
    }

    /// For --try-office-keys: the list that a click on the release or the wave opened, or null.
    internal System.Windows.Controls.Primitives.Popup? ListForCheck => _list;

    private void OpenRelease(int release)
    {
        CloseList();
        Scene.OpenRelease(Store, release);
    }

    private void SetRelease(int? release)
    {
        CloseList();
        // The same release keeps the criterion the card serves; another one starts without it.
        var criterion = release is not null && release == _card?.Release ? _card.Criterion : null;
        Change(o => OfficeCards.SetRelease(o, _number, release, OfficeActor.Owner, criterion));
    }

    private void CloseList()
    {
        if (_list is not null)
        {
            _list.IsOpen = false;
            _list = null;
        }
    }

    /// Quiet words after a value, 16 apart.
    private static FrameworkElement Aside(FrameworkElement words)
    {
        words.Margin = new Thickness(16, 0, 0, 0);
        return words;
    }

    /// When a repeating card comes again: a day for a daily one, a week for a weekly one.
    private static string? RepeatHint(OfficeCard card)
    {
        if (card.RepeatsOn is not { } on)
        {
            return null;
        }

        var culture = OfficeLook.Culture;
        var week = OfficeDay.WeekStart(on);
        string Day(DateOnly day) => DateWords.DayMonth(day.ToDateTime(TimeOnly.MinValue));
        return card.Repeat == CardRepeat.Daily
            ? string.Format(culture, Strings.OfficeRepeatAgainDay, Day(on))
            : string.Format(culture, Strings.OfficeRepeatAgainWeek, Day(week), Day(week.AddDays(6)));
    }

    /// The card goes to the archive and its window closes; the search brings it back (D-555).
    private void Archive()
    {
        var result = Store.ChangeBook(book => OfficeArchiving.Archive(book, [_number], OfficeStore.Now, OfficeActor.Owner));
        if (result.Done)
        {
            CloseWindow();
            return;
        }

        Say(OfficeLook.Refusal(result));
    }

    private void RemoveItem(int index)
    {
        if (_card is not { Done: false } card || Checklist.Items(card.Description) is not { Count: > 0 } items || index >= items.Count)
        {
            return;
        }

        Change(o => OfficeCards.RemoveChecklistItem(o, _number, items[index].Index));
    }

    /// «нет», or the environment of the linked session and how long it works on the card.
    private TextBlock SessionLine() => Session() is { } link
        ? DocumentParts.Line(DocumentKeys.Session(EnvironmentOf(link)!, OfficeStore.Now - link.Since), "Ink")
        : DocumentParts.Line(Strings.OfficeNoSession, "Muted");

    /// The open session that works on this card now (D-509).
    private SessionLink? Session() => Scene.SessionOf(Store, WorkKind.Card, _number);

    private string? EnvironmentOf(SessionLink link) =>
        Scene.SessionEnvironment is { } lookup ? lookup(link.Session) : Store.Environment.Name;

    /// «Чек-лист 0 из 4», the bar, and the items; a click ticks one, the cross takes it out.
    private void ShowChecklist(IReadOnlyList<Aiko.Core.Office.ChecklistItem> items, OfficeDeck? deck)
    {
        Fill(_checklistHead, items.Count == 0 ? null : DocumentParts.Head(Strings.OfficeChecklistHead, ProgressWords.Of(items, i => i.Done)));
        _bar.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _bar.Show(DocumentParts.Divisions(items.Select(i => i.Done), OfficeLook.DeckBrush(deck?.Color), _lit));
        _items.Children.Clear();
        foreach (var item in items)
        {
            var at = _items.Children.Count;
            var done = _card?.Done == true;
            var line = DocumentParts.Ticked(item.Done, item.Text, "Muted", () => Tick(at), done ? null : () => RemoveItem(at), Strings.OfficeChecklistDelete, linked: Linked(item.Text));
            if (at > 0)
            {
                line.Margin = new Thickness(0, 3, 0, 0);
            }

            _items.Children.Add(line);
        }
    }

    /// «Комментарии 2» and the comments, or the line that says C writes the first one; «C
    /// комментарий» stands in the keys line.
    private void ShowComments(OfficeCard card)
    {
        Fill(_commentsHead, DocumentParts.Head(Strings.OfficeCommentsHead, card.Comments.Count.ToString(CultureInfo.InvariantCulture)));
        _comments.Children.Clear();
        if (card.Comments.Count == 0)
        {
            _comments.Children.Add(DocumentParts.Link(Strings.OfficeNoComments, "Muted", WriteComment));
            return;
        }

        foreach (var comment in card.Comments)
        {
            var author = comment.Author switch
            {
                "agent" => Strings.OfficeCommentAgent,
                "owner" => Strings.OfficeCommentOwner,
                var other => other,
            };
            var by = DocumentParts.Line(author + " · " + OfficeLook.When(comment.At, OfficeStore.Now), "QuietText");
            by.Margin = new Thickness(0, _comments.Children.Count == 0 ? 0 : 8, 0, 0);
            _comments.Children.Add(by);
            _comments.Children.Add(Linked(comment.Body));
        }
    }

    /// «Готово в 16:20 · Что изменилось: …»: when, and what the one who closed it said (AIKO-626).
    private static TextBlock DoneLine(DateTimeOffset at, string? changed) => changed is null
        ? DocumentParts.Line(DoneWords(at), "Muted")
        : DocumentParts.Said(DoneWords(at) + " · ", "Muted", string.Format(OfficeLook.Culture, Strings.OfficeChanged, changed));

    /// «Готово в 16:20» today, «Готово 6 декабря» on another day.
    private static string DoneWords(DateTimeOffset at)
    {
        var local = at.ToLocalTime();
        var culture = OfficeLook.Culture;
        return local.Date == OfficeStore.Now.ToLocalTime().Date
            ? string.Format(culture, Strings.OfficeDoneAt, DateWords.Time(local.DateTime))
            : string.Format(culture, Strings.OfficeDoneOn, DateWords.DayMonth(local.DateTime));
    }

    /// The field of a new comment in a thin frame. It shows on C and goes when it is sent or left
    /// empty with Esc.
    private FrameworkElement CommentField() => new PixelBorder
    {
        BorderBrush = Tokens.Brush("Hairline"),
        BorderThickness = new Thickness(1),
        Padding = new Thickness(10, 6, 10, 6),
        Margin = new Thickness(0, 8, 0, 0),
        Visibility = Visibility.Collapsed,
        Child = OfficeFields.Placeholder(_comment, Strings.OfficeCommentField),
    };

    private void WriteComment()
    {
        _writing = true;
        _commentField.Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(() => Keyboard.Focus(_comment), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void StopWriting()
    {
        _writing = false;
        _comment.Text = "";
        _commentField.Visibility = Visibility.Collapsed;
        InputKeys.LeaveField(this);
    }

    private void WireFields()
    {
        OfficeFields.SaveOnLeave(_title, () => _card?.Title ?? "", title => Change(o => OfficeCards.Edit(o, _number, title: title)));

        _description.AcceptsReturn = true;
        _description.KeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Back) && _card is not null && _description.Text != Checklist.Prose(_card.Description))
            {
                e.Handled = true;
                _description.Text = Checklist.Prose(_card.Description);
            }
        };
        _description.LostKeyboardFocus += (_, _) => SaveDescription();

        // Enter adds the item and empties the field; Esc empties it.
        _newItem.KeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Open) && _newItem.Text.Trim().Length > 0)
            {
                e.Handled = true;
                var text = _newItem.Text;
                _newItem.Text = "";
                Change(o => OfficeCards.AddChecklistItem(o, _number, text));
            }
            else if (InputKeys.IsKey(e.Key, InputAction.Back) && _newItem.Text.Length > 0)
            {
                e.Handled = true;
                _newItem.Text = "";
            }
        };

        // Enter sends; Shift+Enter starts a new line of the comment; Esc empties it, then closes it.
        _comment.AcceptsReturn = true;
        _comment.PreviewKeyDown += (_, e) =>
        {
            if (InputKeys.Is(e, InputAction.Open))
            {
                e.Handled = true;
                SendComment();
            }
            else if (InputKeys.IsKey(e.Key, InputAction.Back) && _writing)
            {
                e.Handled = true;
                if (_comment.Text.Length > 0)
                {
                    _comment.Text = "";
                }
                else
                {
                    StopWriting();
                }
            }
        };
    }

    private void SaveDescription()
    {
        if (_card is null || _description.Text.Trim() == Checklist.Prose(_card.Description))
        {
            return;
        }

        var description = Checklist.WithProse(_card.Description, _description.Text);
        Change(o => OfficeCards.Edit(o, _number, description: description));
    }

    private void SendComment()
    {
        if (_comment.Text.Trim().Length == 0)
        {
            return;
        }

        var body = _comment.Text;
        StopWriting();
        Change(o => OfficeCards.Comment(o, _number, body, "owner", OfficeStore.Now));
    }

    /// A done card keeps its checklist as it was.
    private void Tick(int index)
    {
        if (_card is not { Done: false } card || Checklist.Items(card.Description) is not { Count: > 0 } items || index >= items.Count)
        {
            return;
        }

        var item = items[index];
        Change(o => OfficeCards.SetChecklistItem(o, _number, item.Index, !item.Done));
    }

    /// The Office under the window goes to the deck, and the main window comes forward.
    private void OpenDeck(string code)
    {
        Scene.Go(new OfficePlace(OfficePage.Deck, code, Environment: Store.Environment.Name));
        Window.GetWindow(this)?.Owner?.Activate();
    }

    /// One change by the person. A refusal is said under the properties until the next change.
    private void Change(Func<OfficeData, OfficeResult> change)
    {
        _refusal = null;
        Say(OfficeLook.Refusal(Store.Change(change)));
    }

    private void Say(string? words)
    {
        _refusal = words;
        if (_refusal is not null)
        {
            Refresh();
        }
    }
}
