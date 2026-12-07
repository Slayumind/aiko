using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The window of a card (mock-cw2, D-479, D-553): the title; the properties as pairs — the deck and
/// the release open with a click, «when» is chosen in brackets, the session says where it runs; the
/// description; the checklist with its flat bar, an item ticked by a click or Space; the comments,
/// C writes one. The actions are pairs of the keys line (DocumentKeys). Done is a moment: the
/// divisions light up one by one and the title gets «[x]». It draws itself again when the Office
/// changes, also when an agent edits the card.
sealed class OfficeCardPage : OfficeDocumentPage
{
    private readonly int _number;

    private readonly TextBlock _doneMark = Text("[x]", "TextTitle", "Positive", FontWeights.Normal);
    private readonly TextBox _title = OfficeFields.Bare("TextTitle", "Ink", FontWeights.Medium);
    private readonly Border _doneLine = new() { Margin = new Thickness(0, 10, 0, 8) };
    private readonly StackPanel _properties = new();
    private readonly Border _said = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _description = OfficeFields.Bare("TextSmall", "Muted", FontWeights.Normal);
    private readonly Border _checklistHead = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly FlatBar _bar = new() { Height = 8, Margin = new Thickness(0, 8, 0, 8) };
    private readonly StackPanel _items = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _newItem = OfficeFields.Bare("TextSmall", "Ink", FontWeights.Normal);
    private readonly Border _commentsHead = new() { Margin = new Thickness(0, 16, 0, 0) };
    private readonly StackPanel _comments = new() { Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBox _comment = OfficeFields.Bare("TextSmall", "Ink", FontWeights.Normal);
    private readonly FrameworkElement _commentField;
    private readonly FrameworkElement _descriptionField;
    private FrameworkElement? _newItemRow;

    private OfficeCard? _card;
    private bool _gone;
    private bool? _wasDone;
    private int _lit = int.MaxValue;
    private int _current;
    private bool _writing;
    private string? _refusal;

    public OfficeCardPage(OfficeScene scene, OfficeStore store, int number, Action close)
        : base(scene, close)
    {
        Store = store;
        _number = number;
        _descriptionField = OfficeFields.Placeholder(_description, Strings.OfficeCardDescription);
        _descriptionField.Margin = new Thickness(0, 16, 0, 6);
        _commentField = CommentField();
        BuildBody();
        WireFields();
        Refresh();
    }

    /// The store of the environment the card lives in.
    private OfficeStore Store { get; }

    public override string WindowTitle => _card?.Title ?? "";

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
        var done = card.Status == CardStatus.Done;
        Where(Store.Environment.Name + " · " + Strings.OfficeWindowCard);
        if (!_title.IsKeyboardFocusWithin)
        {
            _title.Text = card.Title;
        }

        if (!_description.IsKeyboardFocusWithin)
        {
            _description.Text = Checklist.Prose(card.Description);
        }

        _doneMark.Visibility = done ? Visibility.Visible : Visibility.Collapsed;
        Fill(_doneLine, done && card.DoneAt is { } at ? DocumentParts.Line(DoneWords(at), "Muted") : null);
        _properties.Margin = new Thickness(0, done && card.DoneAt is not null ? 0 : 14, 0, 0);
        ShowProperties(office, card, deck);
        Fill(_said, _refusal is null ? null : DocumentParts.Line(_refusal, "Caution"));

        var items = Checklist.Items(card.Description);
        _current = Math.Clamp(_current, 0, Math.Max(0, items.Count - 1));
        ShowChecklist(items, deck);
        _newItemRow!.Visibility = done ? Visibility.Collapsed : Visibility.Visible;
        ShowComments(card);

        // Done is a moment when it happens while the window is open (mock-judge).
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

        var items = Checklist.Items(card.Description);
        return DocumentKeys.Card(new CardWindowState(items.Count, items.Count(i => !i.Done), card.Status == CardStatus.Done, Session() is not null, Deleting));
    }

    protected override void Do(DocumentAction action)
    {
        switch (action)
        {
            case DocumentAction.Session when Session() is { } link:
                Scene.OpenSession(link.Session);
                break;
            case DocumentAction.Session:
                Scene.StartSession(Store, _number);
                break;
            case DocumentAction.Tick:
                Tick(_current);
                break;
            case DocumentAction.Done:
                Change(o => OfficeCards.Done(o, _number, OfficeStore.Now));
                break;
            case DocumentAction.Undone:
                Change(o => OfficeCards.Place(o, _number, CardStatus.Todo, OfficeStore.Now, OfficeActor.Owner));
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

    /// ↑ and ↓ move the current item, C opens the field of a new comment.
    protected override bool OwnKey(Key key)
    {
        if (Deleting)
        {
            return false;
        }

        switch (key)
        {
            case Key.Up or Key.Down when _card is { } card && Checklist.Items(card.Description).Count > 0:
                _current += key == Key.Up ? -1 : 1;
                Refresh();
                BringIntoSight(_items.Children.Count > _current ? _items.Children[_current] as FrameworkElement : null);
                return true;
            case Key.C:
                WriteComment();
                return true;
            default:
                return false;
        }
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
        title.Children.Add(_title);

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

    /// The pairs: deck, release, when, session, and repeat for a card that comes again.
    private void ShowProperties(OfficeData office, OfficeCard card, OfficeDeck? deck)
    {
        _properties.Children.Clear();
        Add(Strings.OfficePropDeck, DocumentParts.Deck(deck, deck?.Name ?? Strings.OfficeInbox, deck is null ? null : () => OpenDeck(deck.Code)));
        if (deck is not null)
        {
            var release = card.Release is { } r ? office.FindRelease(r) : null;
            Add(deck.Kind == DeckKind.Area ? Strings.OfficePropGoal : Strings.OfficePropRelease, release is null
                ? new TextBlock()
                : DocumentParts.Link(release.Name, "Muted", () => Scene.OpenRelease(Store, release.Number)));
        }

        Add(Strings.OfficePropWhen, When(card));
        Add(Strings.OfficePropSession, SessionLine());
        if (card.Repeat != CardRepeat.None)
        {
            Add(Strings.OfficePropRepeat, DocumentParts.Line(OfficeLook.RepeatWord(card.Repeat), "Muted"));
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

    /// «[сегодня] завтра позже на неделе»: a click on a word puts the card there.
    private BracketChoice When(OfficeCard card)
    {
        FocusList[] lists = [FocusList.Today, FocusList.Tomorrow, FocusList.Week];
        var chosen = card.Focus is { } focus ? Array.IndexOf(lists, focus.List) : -1;
        var choice = new BracketChoice([.. lists.Select(l => OfficeLook.FocusWord(l))], chosen) { HorizontalAlignment = HorizontalAlignment.Left };
        choice.Picked += at => Change(o => OfficeDay.SetFocus(o, _number, lists[at], OfficeActor.Owner));
        return choice;
    }

    /// «нет», or the environment of the linked session and how long it works on the card.
    private TextBlock SessionLine() => Session() is { } link
        ? DocumentParts.Line(DocumentKeys.Session(EnvironmentOf(link)!, OfficeStore.Now - link.Since), "Ink")
        : DocumentParts.Line(Strings.OfficeNoSession, "Muted");

    /// The open session that works on this card now (D-509).
    private SessionLink? Session() =>
        OfficeSessions.HolderOf(Store.Office, _number) is { } link && EnvironmentOf(link) is not null ? link : null;

    private string? EnvironmentOf(SessionLink link) =>
        Scene.SessionEnvironment is { } lookup ? lookup(link.Session) : Store.Environment.Name;

    /// «Чек-лист 0 из 4», the bar, and the items; the current one is ink.
    private void ShowChecklist(IReadOnlyList<Aiko.Core.Office.ChecklistItem> items, OfficeDeck? deck)
    {
        Fill(_checklistHead, items.Count == 0 ? null : DocumentParts.Head(Strings.OfficeChecklistHead, string.Format(CultureInfo.InvariantCulture, Strings.OfficeOf, items.Count(i => i.Done), items.Count)));
        _bar.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _bar.Show(DocumentParts.Divisions(items.Select(i => i.Done), OfficeLook.DeckBrush(deck?.Color), _lit));
        _items.Children.Clear();
        foreach (var item in items)
        {
            var at = _items.Children.Count;
            var line = DocumentParts.Ticked(item.Done, item.Text, "Muted", at == _current, () =>
            {
                _current = at;
                Tick(at);
            });
            if (at > 0)
            {
                line.Margin = new Thickness(0, 3, 0, 0);
            }

            _items.Children.Add(line);
        }
    }

    /// «Комментарии 2» and the comments, or the line that says C writes the first one.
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
            _comments.Children.Add(DocumentParts.Line(comment.Body, "Muted"));
        }
    }

    /// «Готово в 16:20» today, «Готово 6 декабря» on another day.
    private static string DoneWords(DateTimeOffset at)
    {
        var local = at.ToLocalTime();
        var culture = OfficeLook.Culture;
        return local.Date == OfficeStore.Now.ToLocalTime().Date
            ? string.Format(culture, Strings.OfficeDoneAt, local.ToString("t", culture))
            : string.Format(culture, Strings.OfficeDoneOn, local.ToString(Strings.Language == StringLanguage.Russian ? "d MMMM" : "MMMM d", culture));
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
        Keyboard.ClearFocus();
    }

    private void WireFields()
    {
        OfficeFields.SaveOnLeave(_title, () => _card?.Title ?? "", title => Change(o => OfficeCards.Edit(o, _number, title: title)));

        _description.AcceptsReturn = true;
        _description.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _card is not null && _description.Text != Checklist.Prose(_card.Description))
            {
                e.Handled = true;
                _description.Text = Checklist.Prose(_card.Description);
            }
        };
        _description.LostKeyboardFocus += (_, _) => SaveDescription();

        // Enter adds the item and empties the field; Esc empties it.
        _newItem.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _newItem.Text.Trim().Length > 0)
            {
                e.Handled = true;
                var text = _newItem.Text;
                _newItem.Text = "";
                Change(o => OfficeCards.AddChecklistItem(o, _number, text));
            }
            else if (e.Key == Key.Escape && _newItem.Text.Length > 0)
            {
                e.Handled = true;
                _newItem.Text = "";
            }
        };

        // Enter sends; Shift+Enter starts a new line of the comment; Esc empties it, then closes it.
        _comment.AcceptsReturn = true;
        _comment.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
            {
                e.Handled = true;
                SendComment();
            }
            else if (e.Key == Key.Escape && _writing)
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
        if (_card is not { Status: not CardStatus.Done } card || Checklist.Items(card.Description) is not { Count: > 0 } items || index >= items.Count)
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
