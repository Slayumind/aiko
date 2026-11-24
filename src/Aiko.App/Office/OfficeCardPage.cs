using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// What the window of a card shows: a document in one column (D-479). The title, a row of chips
/// for the status, the type, the release, the focus and the repeat, each changed by a click (D-507);
/// the description with its checklist (D-480, D-493); the comments and the field of a new one. The
/// actions are icons in the bar: done, focus for today, a session for the card, archive, delete
/// (D-481). It draws itself again when the Office changes, also when an agent edits the card.
sealed class OfficeCardPage : Grid
{
    public const double BarHeight = 38;

    private readonly OfficeScene _scene;
    private readonly int _number;
    private readonly Action _close;

    private readonly Border _bar = new();
    private readonly ScrollViewer _scroll = new() { Style = OfficeParts.StyleOf("QuietScroll"), Focusable = false };
    private readonly TextBox _title = BareField("TextTitle", "Ink", FontWeights.Medium);
    private readonly Border _chips = new();
    private readonly Border _note = new();
    private readonly TextBox _description = BareField("TextBody", "Muted", FontWeights.Normal);
    private readonly Border _repeat = new();
    private readonly Border _checklist = new();
    private readonly TextBox _newItem = BareField("TextBody", "Ink", FontWeights.Normal);
    private readonly Border _comments = new();
    private readonly TextBox _comment = BareField("TextBody", "Ink", FontWeights.Normal);
    private readonly Grid _dialogLayer = new() { Visibility = Visibility.Collapsed };

    private OfficeCard? _card;
    private bool _gone;
    private FrameworkElement? _newItemRow;
    private string? _said;

    /// The list of a chip while it is open.
    private System.Windows.Controls.Primitives.Popup? _list;

    public OfficeCardPage(OfficeScene scene, int number, Action close)
    {
        _scene = scene;
        _number = number;
        _close = close;
        Background = Tokens.Brush("Background");

        var page = new DockPanel();
        var bar = new DockPanel { Height = BarHeight + 1 };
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
    }

    private OfficeStore Store => _scene.Store;

    /// Esc closes the question first, then gives the window back to close.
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

    /// Draws the card again from the store. A field the person types in keeps its text.
    public void Refresh()
    {
        if (Store.Office.FindCard(_number) is not { } card)
        {
            // Archived or deleted, here or by an agent: the window has nothing to show.
            if (!_gone)
            {
                _gone = true;
                _close();
            }

            return;
        }

        _card = card;
        var office = Store.Office;
        var deck = office.FindDeck(card.Deck);
        _bar.Child = Bar(card, deck);
        if (!_title.IsKeyboardFocusWithin)
        {
            _title.Text = card.Title;
        }

        if (!_description.IsKeyboardFocusWithin)
        {
            _description.Text = Prose(card.Description);
        }

        _chips.Child = Chips(office, card, deck);
        Fill(_note, _said is null ? null : Said(_said));
        Fill(_repeat, RepeatHint(card));
        Fill(_checklist, ChecklistItems(card));

        // The field of a new item stands right under the items, as one more line of the list.
        _newItemRow!.Margin = new Thickness(0, _checklist.Child is null ? 14 : 0, 0, 0);
        Fill(_comments, Comments(card));
    }

    /// A part with nothing to show takes no room.
    private static void Fill(Border slot, FrameworkElement? child)
    {
        slot.Child = child;
        slot.Visibility = child is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private FrameworkElement Body()
    {
        var body = new StackPanel { Margin = new Thickness(22, 18, 22, 18) };
        body.Children.Add(_title);
        foreach (var part in new FrameworkElement[] { _chips, _note, Placeholder(_description, Strings.OfficeCardDescription), _repeat, _checklist })
        {
            body.Children.Add(part);
        }

        _newItemRow = NewItemRow();
        body.Children.Add(_newItemRow);
        body.Children.Add(_comments);
        body.Children.Add(CommentField());

        // 14 between the parts, as in the mockup; an empty part takes no room.
        foreach (FrameworkElement part in body.Children)
        {
            if (part != _title)
            {
                part.Margin = new Thickness(0, 14, 0, 0);
            }
        }

        _note.Margin = new Thickness(0, 10, 0, 0);
        return body;
    }

    /// The bar of the window: the deck and the card on the left, the actions on the right. It is
    /// also the title bar the window is dragged by.
    private FrameworkElement Bar(OfficeCard card, OfficeDeck? deck)
    {
        var who = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        who.Children.Add(OfficeLook.DeckIcon(deck, GlyphSize.Small));
        var name = deck is null ? Strings.OfficeInbox + " · " + card.Number : $"{deck.Name} · {deck.Code}-{card.Number}";
        var words = Text(name, "TextSmall", "QuietText", FontWeights.Normal);
        words.Margin = new Thickness(8, 0, 0, 0);
        who.Children.Add(words);

        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var open = Checklist.Open(card.Description);
        actions.Children.Add(
            card.Status == CardStatus.Done ? OfficeHeader.Action("check", Strings.OfficeCardUndoneTip, () => Do(o => OfficeCards.Place(o, _number, CardStatus.Todo, OfficeStore.Now)), "Ink", "Positive", width: 40, height: BarHeight)
            : open > 0 ? OfficeHeader.Off("check", string.Format(CultureInfo.CurrentCulture, Strings.OfficeDoneRefused, open), 40, BarHeight)
            : OfficeHeader.Action("check", Strings.OfficeCardDoneTip, () => Do(o => OfficeCards.Done(o, _number, OfficeStore.Now)), "Positive", width: 40, height: BarHeight));
        actions.Children.Add(
            card.Focus?.List == FocusList.Today ? OfficeHeader.Action("location-crosshairs", Strings.OfficeMenuUnfocus, () => Do(o => OfficeDay.ClearFocus(o, _number)), tone: "Ink", width: 40, height: BarHeight)
            : card.Status == CardStatus.Done ? OfficeHeader.Off("location-crosshairs", Strings.OfficeCardFocusTip, 40, BarHeight)
            : OfficeHeader.Action("location-crosshairs", Strings.OfficeCardFocusTip, () => Do(o => OfficeDay.SetFocus(o, _number, FocusList.Today)), width: 40, height: BarHeight));
        actions.Children.Add(OfficeHeader.Action("square-terminal", Strings.OfficeCardSessionTip, () => _scene.StartSession(_number), width: 40, height: BarHeight));
        actions.Children.Add(OfficeHeader.Action("box", Strings.OfficeCardArchiveTip, Archive, width: 40, height: BarHeight));
        actions.Children.Add(OfficeHeader.Action("trash", Strings.OfficeDelete, AskDelete, "Destructive", width: 40, height: BarHeight));
        actions.Children.Add(new Rule { Orientation = Orientation.Vertical, Margin = new Thickness(4, 9, 4, 9) });
        actions.Children.Add(OfficeHeader.Action("cross", Strings.OfficeCardCloseTip, _close, width: 40, height: BarHeight));

        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(actions, Dock.Right);
        row.Children.Add(actions);
        row.Children.Add(who);
        return row;
    }

    private FrameworkElement Chips(OfficeData office, OfficeCard card, OfficeDeck? deck)
    {
        var area = deck?.Kind == DeckKind.Area;
        var chips = new WrapPanel { Margin = new Thickness(0, 0, -8, -8) };

        chips.Children.Add(Chip(Strings.OfficeChipStatus, OfficeLook.StatusWord(card.Status), quiet: false, null, chip =>
            [.. Enum.GetValues<CardStatus>().Select(s => OfficeParts.ChoiceRow(OfficeLook.StatusWord(s), card.Status == s, () => Do(o => OfficeCards.Place(o, _number, s, OfficeStore.Now))))]));

        chips.Children.Add(Chip(Strings.OfficeChipType, OfficeLook.TypeWord(card.Type), quiet: false, null, chip =>
            [.. Enum.GetValues<CardType>().Select(t => OfficeParts.ChoiceRow(OfficeLook.TypeWord(t), card.Type == t, () => Do(o => OfficeCards.Edit(o, _number, type: t))))]));

        if (deck is not null)
        {
            var release = card.Release is { } r ? office.FindRelease(r) : null;
            var none = area ? Strings.OfficeChipNoGoal : Strings.OfficeChipNoRelease;
            chips.Children.Add(Chip(area ? Strings.OfficeGoal : Strings.OfficeChipRelease, release?.Name ?? none, quiet: release is null, null, chip =>
            {
                var rows = OfficeReleases.Roadmap(office, deck.Code, OfficeStore.Today)
                    .Select(x => OfficeParts.ChoiceRow(x.Name, card.Release == x.Number, () => Do(o => OfficeCards.SetRelease(o, _number, x.Number, OfficeActor.Owner))))
                    .ToList();
                rows.Add(OfficeParts.ChoiceRow(none, card.Release is null, () => Do(o => OfficeCards.SetRelease(o, _number, null, OfficeActor.Owner))));
                return [.. rows];
            }));
        }

        chips.Children.Add(Chip(Strings.OfficeChipFocus, OfficeLook.FocusWord(card.Focus?.List), quiet: card.Focus is null, null, chip =>
        {
            var rows = new List<UIElement>
            {
                OfficeParts.ChoiceRow(OfficeLook.FocusWord(null), card.Focus is null, () => Do(o => OfficeDay.ClearFocus(o, _number))),
            };
            foreach (var list in Enum.GetValues<FocusList>())
            {
                rows.Add(OfficeParts.ChoiceRow(OfficeLook.FocusWord(list), card.Focus?.List == list, () => Do(o => OfficeDay.SetFocus(o, _number, list))));
            }

            return [.. rows];
        }));

        chips.Children.Add(Chip(Strings.OfficeChipRepeat, card.Repeat == CardRepeat.None ? Strings.OfficeRepeatOff : OfficeLook.RepeatWord(card.Repeat), quiet: card.Repeat == CardRepeat.None, card.Repeat == CardRepeat.None ? null : "rotate-right", chip =>
        {
            var rows = new List<UIElement>();
            foreach (var repeat in Enum.GetValues<CardRepeat>())
            {
                rows.Add(OfficeParts.ChoiceRow(OfficeLook.RepeatWord(repeat), card.Repeat == repeat, () => Do(o => OfficeDay.SetRepeat(o, _number, repeat, OfficeStore.Today))));
            }

            // Skipping is only for a card that repeats: it goes away until its next time (D-507).
            if (card.Repeat != CardRepeat.None)
            {
                rows.Add(OfficeParts.ListLine());
                rows.Add(OfficeParts.ChoiceRow(Strings.OfficeRepeatSkip, null, () => Do(o => OfficeDay.Skip(o, _number, OfficeStore.Today))));
            }

            return [.. rows];
        }));
        return chips;
    }

    /// A chip of a property: its name in quiet words and its value; a click opens its list.
    private Grid Chip(string key, string value, bool quiet, string? icon, Func<FrameworkElement, UIElement[]> choices)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(Mono(key, "QuietText"));
        if (icon is not null)
        {
            var glyph = Glyph.Draw(icon, GlyphSize.Small, "Ink");
            glyph.Margin = new Thickness(6, 0, 0, 0);
            content.Children.Add(glyph);
        }

        var words = Mono(value, quiet ? "QuietText" : "Ink");
        words.Margin = new Thickness(icon is null ? 6 : 4, 0, 0, 0);
        content.Children.Add(words);

        var hover = new Border { Background = Tokens.Brush("HoverLayer"), Opacity = 0 };
        var chip = new Grid { Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand };
        chip.Children.Add(OfficeLook.Chip(content));
        chip.Children.Add(hover);
        chip.MouseEnter += (_, _) => hover.Opacity = 1;
        chip.MouseLeave += (_, _) => hover.Opacity = 0;
        chip.MouseLeftButtonUp += (_, _) =>
        {
            CloseList();
            _list = OfficeParts.ChoiceList(chip, choices(chip));
            PopupZoom.Fit(_list);
            _list.IsOpen = true;
        };
        return chip;
    }

    /// The text of the description without its checklist lines: those are drawn as the checklist.
    private static string Prose(string description) =>
        string.Join("\n", description.Replace("\r\n", "\n").Split('\n').Where(line => !IsItem(line))).Trim();

    private static bool IsItem(string line) => System.Text.RegularExpressions.Regex.IsMatch(line, @"^\s*[-*]\s\[[ xX]\]");

    /// The new prose with the checklist lines after it, as they were.
    private static string WithChecklist(string prose, string description)
    {
        var items = description.Replace("\r\n", "\n").Split('\n').Where(IsItem).ToList();
        return items.Count == 0 ? prose.Trim() : (prose.Trim().Length == 0 ? "" : prose.Trim() + "\n\n") + string.Join("\n", items);
    }

    private static FrameworkElement Said(string words)
    {
        var text = Text(words, "TextSmall", "Caution", FontWeights.Normal);
        text.TextWrapping = TextWrapping.Wrap;
        return text;
    }

    /// When a repeating card comes again (D-507): a day for a daily one, a week for a weekly one.
    private static FrameworkElement? RepeatHint(OfficeCard card)
    {
        if (card.Repeat == CardRepeat.None || card.RepeatsOn is not { } on)
        {
            return null;
        }

        var culture = CultureInfo.CurrentCulture;
        var day = Strings.Language == StringLanguage.Russian ? "d MMMM" : "MMMM d";
        var words = card.Repeat == CardRepeat.Daily
            ? string.Format(culture, Strings.OfficeRepeatAgainDay, on.ToString(day, culture))
            : string.Format(culture, Strings.OfficeRepeatAgainWeek, OfficeDay.WeekStart(on).ToString(day, culture), OfficeDay.WeekStart(on).AddDays(6).ToString(day, culture));
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Glyph.Draw("rotate-right", GlyphSize.Small, "QuietText"));
        var text = Text(words, "TextSmall", "QuietText", FontWeights.Normal);
        text.Margin = new Thickness(6, 0, 0, 0);
        row.Children.Add(text);
        return row;
    }

    /// "checklist 3 of 12" and the items: "[x]" in Positive, "[ ]" in QuietText (D-493). A click
    /// ticks an item; the cross on the right takes it out (D-480).
    private FrameworkElement? ChecklistItems(OfficeCard card)
    {
        var items = Checklist.Items(card.Description);
        if (items.Count == 0)
        {
            return null;
        }

        var list = new StackPanel();
        var head = Mono(string.Format(CultureInfo.CurrentCulture, Strings.OfficeChecklistCount, items.Count(i => i.Done), items.Count), "QuietText");
        head.Margin = new Thickness(0, 0, 0, 14);
        list.Children.Add(head);
        foreach (var item in items)
        {
            list.Children.Add(ItemRow(item));
        }

        return list;
    }

    private FrameworkElement ItemRow(Aiko.Core.Office.ChecklistItem item)
    {
        var mark = Text(item.Done ? "[x] " : "[ ] ", "TextBody", item.Done ? "Positive" : "QuietText", FontWeights.Normal);
        mark.VerticalAlignment = VerticalAlignment.Top;
        var text = Text(item.Text, "TextBody", item.Done ? "Muted" : "Ink", FontWeights.Normal);
        text.TextWrapping = TextWrapping.Wrap;
        text.VerticalAlignment = VerticalAlignment.Top;

        var cross = OfficeHeader.Action("cross", Strings.OfficeChecklistDelete, () => Do(o => OfficeCards.RemoveChecklistItem(o, _number, item.Index)), "Destructive", "QuietText", width: 24, height: 20);
        cross.Opacity = 0;
        cross.VerticalAlignment = VerticalAlignment.Top;
        cross.Margin = new Thickness(0, 0, 3, 0);

        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(cross, Dock.Right);
        line.Children.Add(cross);
        DockPanel.SetDock(mark, Dock.Left);
        line.Children.Add(mark);
        line.Children.Add(text);

        var row = new Border { Padding = new Thickness(6, 1, 0, 1), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = line };
        row.MouseEnter += (_, _) =>
        {
            row.Background = Tokens.Brush("Raised");
            cross.Opacity = 1;
        };
        row.MouseLeave += (_, _) =>
        {
            row.Background = Brushes.Transparent;
            cross.Opacity = 0;
        };
        row.MouseLeftButtonUp += (_, e) =>
        {
            if (!cross.IsMouseOver)
            {
                Do(o => OfficeCards.SetChecklistItem(o, _number, item.Index, !item.Done));
            }
        };
        return row;
    }

    /// The field of a new item at the end of the checklist: "[ ]" and the words; Enter adds it.
    private FrameworkElement NewItemRow()
    {
        var mark = Text("[ ] ", "TextBody", "QuietText", FontWeights.Normal);
        mark.VerticalAlignment = VerticalAlignment.Top;
        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(mark, Dock.Left);
        line.Children.Add(mark);
        line.Children.Add(Placeholder(_newItem, Strings.OfficeChecklistNew));
        return new Border { Padding = new Thickness(6, 1, 0, 1), Child = line };
    }

    private FrameworkElement? Comments(OfficeCard card)
    {
        if (card.Comments.Count == 0)
        {
            return null;
        }

        var list = new StackPanel();
        list.Children.Add(Mono(string.Format(CultureInfo.CurrentCulture, Strings.OfficeComments, card.Comments.Count), "QuietText"));
        foreach (var comment in card.Comments)
        {
            var author = comment.Author switch
            {
                "agent" => Strings.OfficeCommentAgent,
                "owner" => Strings.OfficeCommentOwner,
                var other => other,
            };
            var by = Mono(author + " · " + OfficeLook.When(comment.At, OfficeStore.Now), "QuietText");
            by.Margin = new Thickness(0, 14, 0, 2);
            list.Children.Add(by);
            var body = Text(comment.Body, "TextBody", "Muted", FontWeights.Normal);
            body.TextWrapping = TextWrapping.Wrap;
            list.Children.Add(body);
        }

        return list;
    }

    /// The field of a new comment in a thin frame, with the send icon on the right.
    private FrameworkElement CommentField()
    {
        var send = OfficeHeader.Action("add-comment", Strings.OfficeCommentSend, SendComment, width: 24, height: 20);
        send.VerticalAlignment = VerticalAlignment.Top;
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(send, Dock.Right);
        row.Children.Add(send);
        row.Children.Add(Placeholder(_comment, Strings.OfficeCommentField));
        return new PixelBorder
        {
            BorderBrush = Tokens.Brush("Hairline"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 6, 4, 6),
            Child = row,
        };
    }

    private void WireFields()
    {
        _title.AcceptsReturn = false;
        _title.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                SaveTitle();
                Keyboard.ClearFocus();
            }
            else if (e.Key == Key.Escape && _card is not null && _title.Text != _card.Title)
            {
                e.Handled = true;
                _title.Text = _card.Title;
            }
        };
        _title.LostKeyboardFocus += (_, _) => SaveTitle();

        _description.AcceptsReturn = true;
        _description.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _card is not null && _description.Text != Prose(_card.Description))
            {
                e.Handled = true;
                _description.Text = Prose(_card.Description);
            }
        };
        _description.LostKeyboardFocus += (_, _) => SaveDescription();

        _newItem.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _newItem.Text.Trim().Length > 0)
            {
                e.Handled = true;
                var text = _newItem.Text;
                _newItem.Text = "";
                Do(o => OfficeCards.AddChecklistItem(o, _number, text));
            }
            else if (e.Key == Key.Escape && _newItem.Text.Length > 0)
            {
                e.Handled = true;
                _newItem.Text = "";
            }
        };

        // Enter sends; Shift+Enter starts a new line of the comment.
        _comment.AcceptsReturn = true;
        _comment.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
            {
                e.Handled = true;
                SendComment();
            }
            else if (e.Key == Key.Escape && _comment.Text.Length > 0)
            {
                e.Handled = true;
                _comment.Text = "";
            }
        };
    }

    private void SaveTitle()
    {
        if (_card is null || _title.Text.Trim() == _card.Title)
        {
            return;
        }

        if (_title.Text.Trim().Length == 0)
        {
            _title.Text = _card.Title;
            return;
        }

        Do(o => OfficeCards.Edit(o, _number, title: _title.Text));
    }

    private void SaveDescription()
    {
        if (_card is null || _description.Text.Trim() == Prose(_card.Description))
        {
            return;
        }

        var description = WithChecklist(_description.Text, _card.Description);
        Do(o => OfficeCards.Edit(o, _number, description: description));
    }

    private void SendComment()
    {
        if (_comment.Text.Trim().Length == 0)
        {
            return;
        }

        var body = _comment.Text;
        _comment.Text = "";
        Do(o => OfficeCards.Comment(o, _number, body, "owner", OfficeStore.Now));
    }

    private void Archive()
    {
        var result = Store.ChangeBook(book => OfficeArchiving.Archive(book, [_number], OfficeStore.Now, OfficeActor.Owner));
        if (result.Done)
        {
            _close();
        }
    }

    /// The question before a card goes for good, in the look of the archive's question: a panel
    /// over the window without a dark layer, the buttons in words (D-485).
    private void AskDelete()
    {
        if (_card is not { } card)
        {
            return;
        }

        var deck = Store.Office.FindDeck(card.Deck);
        var body = Text(
            deck is null
                ? string.Format(CultureInfo.CurrentCulture, Strings.OfficeCardDeleteBodyInbox, card.Title)
                : string.Format(CultureInfo.CurrentCulture, Strings.OfficeCardDeleteBody, card.Title, deck.Name),
            "TextBody",
            "Muted",
            FontWeights.Normal);
        body.TextWrapping = TextWrapping.Wrap;
        body.Margin = new Thickness(0, 10, 0, 0);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        buttons.Children.Add(Flat(Strings.Cancel, () => CloseQuestion(), ghost: false));
        var delete = Flat(Strings.OfficeDelete, Delete, ghost: false, danger: true);
        delete.Margin = new Thickness(8, 0, 0, 0);
        buttons.Children.Add(delete);

        var content = new StackPanel();
        content.Children.Add(Text(Strings.OfficeCardDeleteTitle, "TextBody", "Ink", FontWeights.Medium));
        content.Children.Add(body);
        content.Children.Add(buttons);

        var panel = new FloatingPanel
        {
            Width = 420,
            Padding = new Thickness(20, 18, 20, 16),
            Margin = new Thickness(0, 120, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Child = content,
        };
        _dialogLayer.Children.Clear();

        // A click beside the panel goes nowhere: the question waits for its answer or Esc.
        _dialogLayer.Background = Brushes.Transparent;
        _dialogLayer.Children.Add(panel);
        _dialogLayer.Visibility = Visibility.Visible;
        Motion.PopIn(panel, above: false);
        buttons.Children[0].Focus();
    }

    private void Delete()
    {
        CloseQuestion();
        var result = Store.Change(o => OfficeCards.Delete(o, _number, OfficeActor.Owner));
        if (result.Done)
        {
            _close();
        }
    }

    /// One change by the person. A refusal is said under the chips until the next change.
    private void Do(Func<OfficeData, OfficeResult> change)
    {
        CloseList();
        _said = null;
        var result = Store.Change(change);
        _said = OfficeLook.Refusal(result);
        if (_said is not null)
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

    /// A text field without a frame that looks like the text around it.
    private static TextBox BareField(string size, string tone, FontWeight weight) => new()
    {
        FontFamily = Tokens.Mono,
        FontSize = Tokens.Get<double>(size),
        FontWeight = weight,
        Foreground = Tokens.Brush(tone),
        CaretBrush = Tokens.Brush("Ink"),
        Background = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Padding = new Thickness(0),
        TextWrapping = TextWrapping.Wrap,
        FocusVisualStyle = null,
    };

    /// A field with quiet words in it while it is empty.
    private static FrameworkElement Placeholder(TextBox field, string words)
    {
        var hint = new TextBlock
        {
            Text = words,
            FontFamily = Tokens.Mono,
            FontSize = field.FontSize,
            Foreground = Tokens.Brush("QuietText"),
            IsHitTestVisible = false,
            Margin = new Thickness(2, 0, 0, 0),
        };
        void Show() => hint.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        field.TextChanged += (_, _) => Show();
        Show();
        var grid = new Grid();
        grid.Children.Add(field);
        grid.Children.Add(hint);
        return grid;
    }
}
