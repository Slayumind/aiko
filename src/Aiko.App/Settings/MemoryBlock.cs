using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The memory on the Personality page (D-278, D-634): what Aiko remembers for long and the recent
/// facts, each shelf with four categories and their quotas, opening into their facts, and everything
/// a person may do to a fact by hand. The actions of the whole
/// memory are pairs «key action» under the list, erasing asks with a red strip (D-558). The actions of
/// one fact are words at its right, seen while the mouse or the keyboard is on the fact.
///
/// What to show is decided in Aiko.Core.MemoryPage and what a click does in Aiko.Core.MemoryHand.
/// This class draws and wires. It is rebuilt whole after every change: the list is short, and a
/// rebuilt list cannot disagree with the file. The keyboard comes back to the stop it was on.
sealed class MemoryBlock : StackPanel
{
    private readonly HashSet<(bool LongTerm, MemoryCategory Category)> _open = [];

    private MemoryFile _memory = Load();

    /// The fact shown as two fields instead of two lines.
    private string? _editing;

    /// The category of the fact being typed in, or null when the form is closed.
    private MemoryCategory? _adding;

    /// What is typed in the form of a new fact: another category draws the form anew.
    private (string Text, string Meaning) _draft = ("", "");

    private readonly PageKeys _keys;
    private readonly SettingsQuestion _erase;

    /// The question before one fact goes, and the fact: it stands in the place of its row.
    private readonly SettingsQuestion _remove;
    private string? _removing;

    /// A stop of the keyboard in the list: the category it belongs to, and the fact and the action.
    private sealed record Stop(bool LongTerm, MemoryCategory Category, string? Fact = null, string? Action = null);

    private readonly List<(Stop Stop, FrameworkElement Part)> _stops = [];

    /// What went wrong with the last click, in the person's words. Shown once, above the buttons.
    private string? _problem;

    public MemoryBlock(PageKeys keys)
    {
        _keys = keys;
        _erase = new SettingsQuestion(keys, Strings.SettingsKeyEraseMemory, "");
        _erase.Opening += () => _erase.SetWords(Strings.MemoryEraseAsk, MemoryPage.From(_memory).Count.ToString(System.Globalization.CultureInfo.CurrentCulture));
        _erase.Confirmed += () => Apply(MemoryHand.EraseAll, then: _open.Clear);
        _remove = new SettingsQuestion(keys, Strings.SettingsKeyRemoveFact, "") { Margin = new Thickness(FactIndent, Tokens.Get<double>("Space6"), 0, Tokens.Get<double>("Space6")) };
        _remove.Confirmed += RemoveAsked;
        keys.Changed += KeepAsked;
        TryState();
        Build();
        TryAsk();

        // The model may have saved a fact since the page was built.
        Loaded += (_, _) => Reload();
    }

    private void TryState()
    {
        var state = SettingsScene.MemoryState;
        if (string.IsNullOrEmpty(state))
        {
            return;
        }

        _open.UnionWith(MemoryRules.Categories.SelectMany(category => new[] { (true, category), (false, category) }));
        _editing = state == "edit" ? _memory.In(MemoryCategory.Work).FirstOrDefault()?.Id : null;
        _adding = state == "add" ? MemoryCategory.Work : null;
        if (state is "add" or "erase")
        {
            _open.Clear();
        }
    }

    /// The question a snapshot asks for. A page drawn without a window is never loaded, so it opens at once.
    private void TryAsk()
    {
        if (SettingsScene.MemoryState == "erase")
        {
            _erase.Ask();
        }
        else if (SettingsScene.MemoryState == "remove" && _memory.Facts.Count > 0)
        {
            AskRemove(_memory.Facts[0]);
        }
    }

    private void Reload()
    {
        _memory = Load();
        Build();
    }

    private static MemoryFile Load() =>
        string.IsNullOrEmpty(SettingsScene.MemoryFile)
            ? MemoryStore.Load()
            : MemoryFile.FromJson(System.IO.File.ReadAllText(SettingsScene.MemoryFile)).Memory;

    private void Build()
    {
        var page = MemoryPage.From(_memory);
        var stop = _stops.FirstOrDefault(at => at.Part.IsKeyboardFocusWithin).Stop;
        _stops.Clear();
        Children.Clear();
        (_remove.Parent as Panel)?.Children.Remove(_remove);
        if (page.Empty)
        {
            Children.Add(Head(page.LongTerm));
            Children.Add(Hint(Strings.MemoryEmpty));
        }
        else
        {
            foreach (var shelf in page.Shelves)
            {
                Children.Add(Head(shelf));
                Children.Add(Hint(shelf.Note, bottom: Tokens.Get<double>("Space4")));
                Children.Add(Sections(shelf));
            }
        }

        if (page.TooLong > 0)
        {
            Children.Add(Caution(string.Format(Strings.MemoryTooLongNote, MemoryRules.MaxLength)));
        }

        if (page.SetAside > 0)
        {
            Children.Add(Caution(string.Format(Strings.MemoryAsideNote, page.SetAside)));
        }

        if (_adding is { } category)
        {
            Children.Add(AddForm(page.LongTerm, category));
        }

        if (_problem is not null)
        {
            Children.Add(Caution(_problem));
        }

        Children.Add(Foot(page));
        (_erase.Parent as Panel)?.Children.Remove(_erase);
        Children.Add(_erase);
        Children.Add(Hint(Strings.AikoOnWhat, top: Tokens.Get<double>("Space14")));
        if (stop is not null)
        {
            // The fact is gone or moved: the keyboard goes to its category.
            (At(stop) ?? At(stop with { Fact = null, Action = null }))?.Focus();
        }

        FrameworkElement? At(Stop wanted) => _stops.FirstOrDefault(at => at.Stop == wanted).Part;
    }

    // ---- the head of a shelf: its name and how much is on it ----

    private static TextBlock Head(MemoryShelf shelf) => new() { Text = shelf.Title, Style = SettingsStyles.Of("BlockLabel") };

    /// The form opens on "How to work with me": that is what people most often tell by hand. What they
    /// tell goes to the long-term shelf.
    private static MemoryCategory FirstWithRoom(MemoryPage page) =>
        page.LongTerm.Sections.Where(s => !s.Full).Select(s => (MemoryCategory?)s.Category)
            .OrderBy(c => c == MemoryCategory.Work ? 0 : 1).FirstOrDefault() ?? MemoryCategory.Work;

    // ---- the list ----

    private StackPanel Sections(MemoryShelf shelf)
    {
        var rows = new StackPanel();
        foreach (var section in shelf.Sections)
        {
            rows.Children.Add(QuotaRow(shelf, section));
            if (!IsOpen(shelf, section))
            {
                continue;
            }

            if (HasNote(shelf, section))
            {
                rows.Children.Add(new Border { Padding = new Thickness(FactIndent, 0, 0, 0), Child = Hint(Strings.MemoryYouNote) });
            }

            foreach (var fact in section.Facts)
            {
                rows.Children.Add(
                    fact.Fact.Id == _editing ? EditForm(fact)
                    : fact.Fact.Id == _removing ? _remove
                    : FactRow(shelf, fact));
            }
        }

        return rows;
    }

    private bool IsOpen(MemoryShelf shelf, MemoryPageSection section) => _open.Contains((shelf.LongTerm, section.Category));

    /// The sign of the fold, the name, a thin bar and the count. The whole row opens and closes its
    /// facts. A category with nothing in it has no sign and is no stop of the keyboard.
    private FrameworkElement QuotaRow(MemoryShelf shelf, MemoryPageSection section)
    {
        var canOpen = section.Count > 0 || HasNote(shelf, section);
        var open = canOpen && IsOpen(shelf, section);
        var gap = Tokens.Get<double>("Space14");
        var room = Tokens.Get<double>("Space6");
        var grid = new Grid { Margin = new Thickness(0, room, 0, room), Background = Brushes.Transparent };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });

        var name = new TextBlock
        {
            Text = (open ? "− " : canOpen ? "+ " : "  ") + Title(section.Category),
            Style = SettingsStyles.Of("RowHint"),
            Foreground = Tokens.Brush(open ? "Ink" : "Muted"),
            Margin = new Thickness(0, 0, gap, 0),
        };
        grid.Children.Add(name);

        // The quota as the bars of the window: a division a place, the filled ones bright.
        var bar = new FlatBar { Height = FlatBar.Thin, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent };
        bar.Show(DocumentParts.Divisions(Enumerable.Range(0, section.Quota).Select(at => at < section.Count), Tokens.Brush("Ink")));
        Grid.SetColumn(bar, 1);
        grid.Children.Add(bar);

        var words = $"{section.Count}/{section.Quota}";
        var count = new TextBlock { Text = words, Style = SettingsStyles.Of("QuietHint"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(count, 2);
        grid.Children.Add(count);
        if (!canOpen)
        {
            return grid;
        }

        var row = new Button
        {
            Content = grid,
            Template = Widgets.Bare(),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Cursor = Cursors.Hand,
            FocusVisualStyle = Widgets.FocusRing(),
        };
        _stops.Add((new Stop(shelf.LongTerm, section.Category), row));
        AutomationProperties.SetName(row, $"{Title(section.Category)}, {words}");
        LightUnderMouse(row, name);
        row.Click += (_, _) => Toggle(shelf, section);
        return row;
    }

    /// The words of a button grow one step brighter while the mouse is on it.
    private static void LightUnderMouse(UIElement over, TextBlock words)
    {
        var light = Hover.Light();
        Hover.Brighten(words, light);
        over.MouseEnter += (_, _) => Hover.Fade(light, on: true);
        over.MouseLeave += (_, _) => Hover.Fade(light, on: false);
    }

    /// The note about the name and how to address the person: their facts are pinned, so it stands
    /// with the long-term ones.
    private static bool HasNote(MemoryShelf shelf, MemoryPageSection section) => shelf.LongTerm && section.Category == MemoryCategory.You;

    private void Toggle(MemoryShelf shelf, MemoryPageSection section) =>
        Show(() =>
        {
            if (!_open.Remove((shelf.LongTerm, section.Category)))
            {
                _open.Add((shelf.LongTerm, section.Category));
            }
        });

    /// How far the facts stand from the names of the categories.
    private const double FactIndent = 24;

    private Border FactRow(MemoryShelf shelf, MemoryPageFact shown)
    {
        var fact = shown.Fact;
        var words = new StackPanel();
        words.Children.Add(new TextBlock { Text = fact.Text, Style = SettingsStyles.Of("RowHint") });
        if (fact.Meaning.Length > 0)
        {
            words.Children.Add(Hint(fact.Meaning));
        }

        if (fact.Keys.Count > 0)
        {
            words.Children.Add(Hint(string.Format(Strings.MemoryKeys, string.Join(", ", fact.Keys))));
        }

        if (shown.Marks.Length > 0)
        {
            words.Children.Add(Hint(shown.Marks));
        }

        // A word and a colour: never the colour alone (DESIGN.md).
        if (shown.TooLong)
        {
            words.Children.Add(Caution(string.Format(Strings.MemoryTooLong, shown.Length, MemoryRules.MaxLength)));
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Opacity = 0 };
        void Add(string name, Action click)
        {
            var word = new TextBlock { Text = name.ToLower(System.Globalization.CultureInfo.CurrentCulture), Style = SettingsStyles.Of("RowHint") };
            var button = Widgets.TextStop(word, name, click);
            button.Margin = new Thickness(actions.Children.Count > 0 ? Tokens.Get<double>("Space14") : 0, 0, 0, 0);
            _stops.Add((new Stop(shelf.LongTerm, fact.Category, fact.Id, name), button));
            actions.Children.Add(button);
        }

        if (fact.LongTerm)
        {
            Add(fact.Pinned ? Strings.MemoryUnpin : Strings.MemoryPin, () => Apply(memory => MemoryHand.Pin(memory, fact.Id, !fact.Pinned)));
        }
        else
        {
            Add(Strings.MemorySave, () => Apply(memory => MemoryHand.Save(memory, fact.Id)));
        }

        Add(Strings.MemoryEdit, () => Show(() => _editing = fact.Id));
        Add(Strings.MemoryRemove, () => AskRemove(fact));

        var room = Tokens.Get<double>("Space6");
        var row = new Border
        {
            Background = Brushes.Transparent,
            Padding = new Thickness(FactIndent, room, 0, room),
            Child = new PairLine { Children = { words, actions } },
        };

        void Light() => Widgets.Fade(actions, on: row.IsMouseOver || row.IsKeyboardFocusWithin);
        row.MouseEnter += (_, _) => Widgets.Fade(actions, on: true);
        row.MouseLeave += (_, _) => Light();
        row.IsKeyboardFocusWithinChanged += (_, _) => Light();
        Hover.WhenBornUnderMouse(row, () => actions.Opacity = 1);
        return row;
    }

    // ---- the question before one fact goes ----

    private void AskRemove(MemoryFact fact)
    {
        _remove.SetWords(Strings.MemoryRemoveAsk, fact.Text);
        Show(() => _removing = fact.Id);
        _remove.Ask();
    }

    /// Esc, or another page: the fact is a row again, and the keyboard is back on its word.
    private void KeepAsked()
    {
        if (_removing is not { } id || _remove.IsOpen)
        {
            return;
        }

        var kept = StopOf(id);
        Show(() => _removing = null);
        Focus(kept);
    }

    /// The hold ended. The keyboard goes to the fact beside the one that went, or to the category; a
    /// fact that could not be removed keeps it.
    private void RemoveAsked()
    {
        if (_removing is not { } id)
        {
            return;
        }

        var (own, next) = (StopOf(id), NeighbourOf(id));
        _removing = null;
        Apply(memory => MemoryHand.Remove(memory, id));
        Focus(_memory.Facts.Any(fact => fact.Id == id) ? own : next);
    }

    /// The word «remove» of the next fact of the category, or of the one before the last.
    private Stop? NeighbourOf(string id)
    {
        var facts = SectionOf(id)?.Section.Facts.Select(fact => fact.Fact.Id).ToList() ?? [];
        var at = facts.IndexOf(id);
        var beside = at + 1 < facts.Count ? facts[at + 1] : at > 0 ? facts[at - 1] : null;
        return beside is not null ? StopOf(beside) : StopOf(id) is { } own ? own with { Fact = null, Action = null } : null;
    }

    private Stop? StopOf(string id) =>
        SectionOf(id) is (var shelf, var section) ? new Stop(shelf.LongTerm, section.Category, id, Strings.MemoryRemove) : null;

    private (MemoryShelf Shelf, MemoryPageSection Section)? SectionOf(string id)
    {
        foreach (var shelf in MemoryPage.From(_memory).Shelves)
        {
            if (shelf.Sections.FirstOrDefault(section => section.Facts.Any(fact => fact.Fact.Id == id)) is { } section)
            {
                return (shelf, section);
            }
        }

        return null;
    }

    /// A category with nothing left in it is no stop: the keyboard goes to the first one of the list.
    private void Focus(Stop? wanted)
    {
        var part = _stops.FirstOrDefault(at => at.Stop == wanted).Part
            ?? _stops.FirstOrDefault(at => at.Stop == (wanted is null ? null : wanted with { Fact = null, Action = null })).Part
            ?? _stops.FirstOrDefault().Part;
        part?.Focus();
    }

    // ---- the two forms ----

    private StackPanel EditForm(MemoryPageFact shown)
    {
        var fact = shown.Fact;
        return Form(
            fact.Text, fact.Meaning, fact,
            (text, meaning) => Apply(memory => MemoryHand.Edit(memory, fact.Id, text, meaning), then: () => _editing = null),
            cancel: () => _editing = null,
            new Thickness(FactIndent, Tokens.Get<double>("Space8"), 0, Tokens.Get<double>("Space8")));
    }

    private StackPanel AddForm(MemoryShelf shelf, MemoryCategory category)
    {
        var full = shelf.Sections.First(s => s.Category == category).Full;
        var form = Form(
            _draft.Text, _draft.Meaning, null,
            (text, meaning) => Apply(
                memory => MemoryHand.Add(memory, category, text, meaning, DateOnly.FromDateTime(DateTime.Now)),
                then: () =>
                {
                    Forget();
                    _open.Add((true, category));
                }),
            cancel: Forget,
            new Thickness(0, Tokens.Get<double>("Space14"), 0, 0),
            canSave: !full);

        // The section is a choice among words, «Ты [Работа] Проекты Вкус», as every choice (D-493).
        var categories = MemoryRules.Categories.ToList();
        var tabs = new BracketChoice([.. categories.Select(Tab)], categories.IndexOf(category)) { Margin = new Thickness(0, 0, 0, Tokens.Get<double>("Space8")), HorizontalAlignment = HorizontalAlignment.Left, TakesKeyboard = true };
        tabs.Picked += at => Show(() => _adding = categories[at]);
        form.Children.Insert(0, tabs);
        if (full)
        {
            form.Children.Insert(form.Children.Count - 1, Caution(Strings.MemoryFull));
        }

        return form;

        void Forget()
        {
            _adding = null;
            _draft = ("", "");
        }
    }

    /// Two fields, the count and the pairs «Enter save · Esc cancel», as every page of the settings
    /// (D-558). Save is closed while there is no text or the count is over the limit, so the person
    /// never types into a refusal. Enter and Esc work in the fields too: a field keeps its keys from
    /// the page, so it answers them itself.
    private StackPanel Form(
        string text, string meaning, MemoryFact? editing, Action<string, string> save, Action cancel, Thickness margin, bool canSave = true)
    {
        var textBox = Field(text, Strings.MemoryFactPlaceholder, out var textField);
        var meaningBox = Field(meaning, Strings.MemoryMeaningPlaceholder, out var meaningField);
        meaningBox.Margin = new Thickness(0, Tokens.Get<double>("Space6"), 0, 0);

        var count = Hint("");
        var pairs = new ContentControl { Focusable = false };
        var can = false;
        void Save()
        {
            if (can)
            {
                save(textField.Text, meaningField.Text);
            }
        }

        void Count()
        {
            var length = MemoryPage.LengthOf(textField.Text, meaningField.Text, editing);
            var fits = MemoryRules.Fits(length);
            count.Text = string.Format(Strings.MemoryCount, length, MemoryRules.MaxLength);
            count.Foreground = Tokens.Brush(fits ? "QuietText" : "Caution");
            if (editing is null)
            {
                _draft = (textField.Text, meaningField.Text);
            }

            var could = can;
            can = canSave && fits && !string.IsNullOrWhiteSpace(textField.Text);
            if (pairs.Content is null || could != can)
            {
                pairs.Content = PageLines.Pairs(
                    _keys.Pair(SettingsKeys.SaveFact(can), Save),
                    _keys.Pair(KeyPairs.Cancel, () => Show(cancel)));
            }
        }

        void Keys(object sender, KeyEventArgs e)
        {
            if (InputKeys.IsKey(e.Key, InputAction.Open))
            {
                e.Handled = true;
                Save();
            }
            else if (InputKeys.IsKey(e.Key, InputAction.Back))
            {
                e.Handled = true;
                Show(cancel);
            }
        }

        textField.TextChanged += (_, _) => Count();
        meaningField.TextChanged += (_, _) => Count();
        textField.KeyDown += Keys;
        meaningField.KeyDown += Keys;
        Count();

        if (editing is not null)
        {
            var stop = new Stop(editing.LongTerm, editing.Category, editing.Id, Strings.MemoryEdit);
            _stops.AddRange([(stop, textField), (stop, meaningField)]);
        }

        var foot = new PairLine { Margin = new Thickness(0, Tokens.Get<double>("Space8"), 0, 0), Children = { count, pairs } };
        var form = new StackPanel { Margin = margin };
        form.Children.Add(textBox);
        form.Children.Add(meaningBox);
        form.Children.Add(foot);
        form.Loaded += (_, _) => textField.Focus();
        return form;
    }

    /// A text field with a grey line that says what goes into it while it is empty.
    private Grid Field(string text, string placeholder, out TextBox field)
    {
        var box = new TextBox
        {
            Text = text,
            Style = SettingsStyles.Of("NameBox"),
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = false,
        };
        AutomationProperties.SetName(box, placeholder);

        var hint = new TextBlock
        {
            Text = placeholder,
            Style = SettingsStyles.Of("QuietHint"),
            Margin = new Thickness(10, 6, 10, 0),
            IsHitTestVisible = false,
            Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed,
        };
        box.TextChanged += (_, _) => hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

        var grid = new Grid();
        grid.Children.Add(box);
        grid.Children.Add(hint);
        field = box;
        return grid;
    }

    // ---- the foot ----

    /// The note on the left; on the right «N add a fact», «O open file» and the red «Del erase».
    private PairLine Foot(MemoryPage page)
    {
        var note = _adding is not null ? Strings.MemoryAnyLanguageNote
            : page.Empty ? ""
            : Strings.MemoryEnglishNote;

        var pairs = new List<FrameworkElement>();

        // While a new fact is being typed the pair would open what is already open.
        if (_adding is null)
        {
            pairs.Add(_keys.Pair(SettingsKeys.AddFact, () => Show(() => _adding = FirstWithRoom(page))));
        }

        pairs.Add(_keys.Pair(SettingsKeys.OpenMemoryFile, OpenFile));

        // Nothing to erase in an empty memory, so no pair that would do nothing.
        if (!page.Empty)
        {
            pairs.Add(_keys.Pair(SettingsKeys.EraseMemory, _erase.Ask));
        }

        var foot = PageLines.Line(Hint(note), [.. pairs]);
        foot.Margin = new Thickness(0, Tokens.Get<double>("Space14"), 0, 0);
        return foot;
    }

    private void OpenFile()
    {
        if (!string.IsNullOrEmpty(SettingsScene.MemoryFile))
        {
            return;
        }

        if (!MemoryStore.EnsureFile())
        {
            Show(() => _problem = Strings.MemoryWriteFailed);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(MemoryStore.Path) { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Write($"memory: the file could not be opened ({e.GetType().Name})");
        }
    }

    // ---- changes ----

    /// A change of what the block shows, with nothing written.
    private void Show(Action change)
    {
        _problem = null;
        change();
        Build();
    }

    /// A change of the memory itself. The file is read again under the lock, so a fact the model
    /// saved a moment ago is not lost, and then the block is drawn from what was written.
    private void Apply(Func<MemoryFile, MemoryHandEdit> change, Action? then = null)
    {
        if (!string.IsNullOrEmpty(SettingsScene.MemoryFile))
        {
            return;
        }

        var edit = MemoryStore.Change(change);
        _problem = edit?.Outcome switch
        {
            null => Strings.MemoryWriteFailed,
            MemoryHandOutcome.Full => Strings.MemoryFull,
            _ => null,
        };

        if (edit is not null)
        {
            _memory = edit.Memory;
            if (edit.Outcome is MemoryHandOutcome.Done or MemoryHandOutcome.NothingToDo or MemoryHandOutcome.NoFact)
            {
                _editing = null;
                then?.Invoke();
            }
        }

        Build();
    }

    // ---- small parts ----

    private static string Title(MemoryCategory category) => category switch
    {
        MemoryCategory.You => Strings.MemoryCategoryYou,
        MemoryCategory.Work => Strings.MemoryCategoryWork,
        MemoryCategory.Projects => Strings.MemoryCategoryProjects,
        _ => Strings.MemoryCategoryInterests,
    };

    private static string Tab(MemoryCategory category) => category switch
    {
        MemoryCategory.You => Strings.MemoryTabYou,
        MemoryCategory.Work => Strings.MemoryTabWork,
        MemoryCategory.Projects => Strings.MemoryTabProjects,
        _ => Strings.MemoryTabInterests,
    };

    private static TextBlock Hint(string text, double top = 0, double bottom = 0) =>
        new() { Text = text, Style = SettingsStyles.Of("QuietHint"), Margin = new Thickness(0, top, 0, bottom) };

    /// A line that asks for attention.
    private static TextBlock Caution(string text)
    {
        var line = Hint(text, top: Tokens.Get<double>("Space4"));
        line.Foreground = Tokens.Brush("Caution");
        return line;
    }
}
