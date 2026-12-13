using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The memory on the Personality page (D-278, D-634): what Aiko remembers for long and the recent
/// facts, each shelf with four categories and their quotas, opening into their facts, and everything
/// a person may do to a fact by hand. The actions of the whole
/// memory are pairs «key action» under the list, erasing asks with a red strip (D-558).
///
/// What to show is decided in Aiko.Core.MemoryPage and what a click does in Aiko.Core.MemoryHand.
/// This class draws and wires. It is rebuilt whole after every change: the list is short, and a
/// rebuilt list cannot disagree with the file.
sealed class MemoryBlock : StackPanel
{
    private readonly HashSet<(bool LongTerm, MemoryCategory Category)> _open = [];

    private MemoryFile _memory = Load();

    /// The fact shown as two fields instead of two lines.
    private string? _editing;

    /// The category of the fact being typed in, or null when the form is closed.
    private MemoryCategory? _adding;

    private readonly PageKeys _keys;
    private readonly SettingsQuestion _erase;

    /// What went wrong with the last click, in the person's words. Shown once, above the buttons.
    private string? _problem;

    public MemoryBlock(PageKeys keys)
    {
        _keys = keys;
        _erase = new SettingsQuestion(keys, Strings.SettingsKeyEraseMemory, "");
        _erase.Opening += () => _erase.SetWords(Strings.MemoryEraseAsk, MemoryPage.From(_memory).Count.ToString(System.Globalization.CultureInfo.CurrentCulture));
        _erase.Confirmed += () => Apply(MemoryHand.EraseAll, then: _open.Clear);
        TryState();
        Build();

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

        if (state == "erase")
        {
            Loaded += (_, _) => _erase.Ask();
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
        Children.Clear();
        foreach (var shelf in page.Shelves)
        {
            Children.Add(Head(shelf));
            Children.Add(Sections(shelf));
            Children.Add(Hint(shelf.Note, new Thickness(0, 6, 0, 0)));
        }

        if (page.TooLong > 0)
        {
            Children.Add(Warning(string.Format(Strings.MemoryTooLongNote, MemoryRules.MaxLength)));
        }

        if (page.SetAside > 0)
        {
            Children.Add(Warning(string.Format(Strings.MemoryAsideNote, page.SetAside)));
        }

        if (_problem is not null)
        {
            Children.Add(Warning(_problem));
        }

        Children.Add(Foot(page));
        Children.Add(Hint(Strings.AikoOnWhat, new Thickness(0, 6, 0, 0)));
        (_erase.Parent as Panel)?.Children.Remove(_erase);
        Children.Add(_erase);
    }

    // ---- the head of a shelf: its name and how much is on it ----

    private static TextBlock Head(MemoryShelf shelf) => new()
    {
        Text = shelf.Title,
        Style = StyleOf("SectionLabel"),
        Margin = new Thickness(0, shelf.LongTerm ? 0 : 18, 0, 8),
    };

    /// The form opens on "How to work with me": that is what people most often tell by hand. What they
    /// tell goes to the long-term shelf.
    private static MemoryCategory FirstWithRoom(MemoryPage page) =>
        page.LongTerm.Sections.Where(s => !s.Full).Select(s => (MemoryCategory?)s.Category)
            .OrderBy(c => c == MemoryCategory.Work ? 0 : 1).FirstOrDefault() ?? MemoryCategory.Work;

    // ---- the list ----

    private Border Sections(MemoryShelf shelf)
    {
        var rows = new StackPanel();
        if (shelf.LongTerm && _adding is { } category)
        {
            rows.Children.Add(Lined(AddForm(shelf, category), first: true));
        }

        foreach (var section in shelf.Sections)
        {
            rows.Children.Add(Lined(QuotaRow(shelf, section), first: rows.Children.Count == 0));
            if (_open.Contains((shelf.LongTerm, section.Category)))
            {
                foreach (var fact in section.Facts)
                {
                    rows.Children.Add(Lined(fact.Fact.Id == _editing ? EditForm(fact) : FactRow(fact), first: false, indent: 14));
                }

                if (HasNote(shelf, section))
                {
                    rows.Children.Add(Lined(Hint(Strings.MemoryYouNote, new Thickness(0, 10, 12, 10)), first: false, indent: 14));
                }
            }
        }

        return new PixelBorder
        {
            BorderBrush = Tokens.Brush("Hairline"),
            BorderThickness = new Thickness(1),
            Background = Tokens.Brush("Background"),
            Child = rows,
        };
    }

    private static PixelBorder Lined(UIElement child, bool first, double indent = 0) => new()
    {
        BorderBrush = Tokens.Brush("Hairline"),
        BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
        Margin = new Thickness(indent, 0, 0, 0),
        Child = child,
    };

    /// The name, a thin bar and the count. The whole row opens and closes its facts.
    private Border QuotaRow(MemoryShelf shelf, MemoryPageSection section)
    {
        var grid = new Grid { Margin = new Thickness(14, 10, 14, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });

        grid.Children.Add(new TextBlock { Text = Title(section.Category), Style = StyleOf("RowName"), FontSize = Tokens.Get<double>("TextBody") });

        // The quota as the bars of the window: a division a place, the filled ones bright.
        var bar = new FlatBar { Height = FlatBar.Thin, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Background = Brushes.Transparent };
        bar.Show(DocumentParts.Divisions(Enumerable.Range(0, section.Quota).Select(at => at < section.Count), Tokens.Brush("Muted")));
        Grid.SetColumn(bar, 1);
        grid.Children.Add(bar);

        var count = new TextBlock
        {
            Text = $"{section.Count}/{section.Quota}",
            Style = StyleOf("RowHint"),
            FontFamily = Tokens.Mono,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(count, 2);
        grid.Children.Add(count);

        var row = new Border { Background = Brushes.Transparent, Child = grid, Focusable = true };
        var canOpen = section.Count > 0 || HasNote(shelf, section);
        if (canOpen)
        {
            row.Cursor = Cursors.Hand;
            AutomationProperties.SetName(row, $"{Title(section.Category)}, {section.Count}/{section.Quota}");
            row.MouseLeftButtonUp += (_, _) => Toggle(shelf, section);
            row.KeyDown += (_, e) =>
            {
                if (InputKeys.IsKey(e.Key, InputAction.Open))
                {
                    e.Handled = true;
                    Toggle(shelf, section);
                }
            };
        }

        return row;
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

    private Grid FactRow(MemoryPageFact shown)
    {
        var fact = shown.Fact;
        var words = new StackPanel { Margin = new Thickness(0, 10, 8, 10) };
        words.Children.Add(new TextBlock { Text = fact.Text, Style = StyleOf("RowName"), FontSize = Tokens.Get<double>("TextBody"), TextWrapping = TextWrapping.Wrap });
        if (fact.Meaning.Length > 0)
        {
            words.Children.Add(Hint(fact.Meaning, new Thickness(0, 2, 0, 0)));
        }

        if (fact.Keys.Count > 0 || shown.Marks.Length > 0)
        {
            var keys = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
            foreach (var key in fact.Keys)
            {
                keys.Children.Add(new PixelBorder
                {
                    Style = StyleOf("Chip"),
                    Margin = new Thickness(0, 0, 8, 4),
                    Child = new TextBlock { Text = key, Style = StyleOf("ChipText") },
                });
            }

            if (shown.Marks.Length > 0)
            {
                var marks = Hint(shown.Marks, new Thickness(0, 0, 0, 4));
                marks.VerticalAlignment = VerticalAlignment.Center;
                keys.Children.Add(marks);
            }

            words.Children.Add(keys);
        }

        // A word and a colour: never the colour alone (DESIGN.md).
        if (shown.TooLong)
        {
            words.Children.Add(new TextBlock
            {
                Text = string.Format(Strings.MemoryTooLong, shown.Length, MemoryRules.MaxLength),
                Style = StyleOf("RowHint"),
                FontFamily = Tokens.Mono,
                Foreground = Tokens.Brush("Caution"),
                Margin = new Thickness(0, 4, 0, 0),
            });
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 7, 8, 0) };
        actions.Children.Add(fact.LongTerm
            ? IconButton(
                fact.Pinned ? "lock" : "unlock",
                fact.Pinned ? Strings.MemoryUnpin : Strings.MemoryPin,
                fact.Pinned ? "Ink" : "Muted",
                () => Apply(memory => MemoryHand.Pin(memory, fact.Id, !fact.Pinned)))
            : IconButton("disk", Strings.MemorySave, "Muted", () => Apply(memory => MemoryHand.Save(memory, fact.Id))));
        actions.Children.Add(IconButton("pencil", Strings.MemoryEdit, "Muted", () => Show(() => _editing = fact.Id)));
        actions.Children.Add(IconButton("trash", Strings.Remove, "Muted", () => Apply(memory => MemoryHand.Remove(memory, fact.Id))));

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(words);
        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);
        return grid;
    }

    // ---- the two forms ----

    private StackPanel EditForm(MemoryPageFact shown)
    {
        var fact = shown.Fact;
        return Form(
            fact.Text, fact.Meaning, fact,
            (text, meaning) => Apply(memory => MemoryHand.Edit(memory, fact.Id, text, meaning), then: () => _editing = null),
            cancel: () => _editing = null,
            new Thickness(0, 10, 12, 10));
    }

    private StackPanel AddForm(MemoryShelf shelf, MemoryCategory category)
    {
        var full = shelf.Sections.First(s => s.Category == category).Full;
        var form = Form(
            "", "", null,
            (text, meaning) => Apply(
                memory => MemoryHand.Add(memory, category, text, meaning, DateOnly.FromDateTime(DateTime.Now)),
                then: () =>
                {
                    _adding = null;
                    _open.Add((true, category));
                }),
            cancel: () => _adding = null,
            new Thickness(14, 10, 12, 10),
            canSave: !full);

        // The section is a choice among words, «Ты [Работа] Проекты Вкус», as every choice (D-493).
        var categories = MemoryRules.Categories.ToList();
        var tabs = new BracketChoice([.. categories.Select(Tab)], categories.IndexOf(category)) { Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Left };
        tabs.Picked += at => Show(() => _adding = categories[at]);
        form.Children.Insert(0, tabs);
        if (full)
        {
            form.Children.Add(Hint(Strings.MemoryFull, new Thickness(0, 6, 0, 0)));
        }

        return form;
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
        meaningBox.Margin = new Thickness(0, 6, 0, 0);

        var count = new TextBlock { Style = StyleOf("RowHint"), FontFamily = Tokens.Mono, VerticalAlignment = VerticalAlignment.Center };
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
            count.Foreground = Tokens.Brush(fits ? "Muted" : "Caution");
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

        var foot = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = false };
        DockPanel.SetDock(pairs, Dock.Right);
        foot.Children.Add(pairs);
        foot.Children.Add(count);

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
            Style = StyleOf("NameBox"),
            FontSize = Tokens.Get<double>("TextBody"),
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = false,
        };
        AutomationProperties.SetName(box, placeholder);

        var hint = new TextBlock
        {
            Text = placeholder,
            Style = StyleOf("RowHint"),
            FontSize = Tokens.Get<double>("TextBody"),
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

    /// The note on the left; on the right «A add a fact», «O open file» and the red «Del erase».
    private DockPanel Foot(MemoryPage page)
    {
        var note = page.Empty ? Strings.MemoryEmpty
            : _adding is not null ? Strings.MemoryAnyLanguageNote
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

        var foot = PageLines.Line(Hint(note, new Thickness(0)), [.. pairs]);
        foot.Margin = new Thickness(0, 8, 0, 0);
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

    /// The block draws itself in its constructor, before it sits in a page, and FindResource
    /// finds nothing there. So it reads the styles from the dictionary itself, as Tokens does.
    private static readonly ResourceDictionary Controls = new()
    {
        Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
    };

    private static Style StyleOf(string key) => (Style)Controls[key];

    private TextBlock Hint(string text, Thickness margin) => new() { Text = text, Style = StyleOf("RowHint"), Margin = margin };

    /// A line that asks for attention: a bar on the left, and the words in full colour.
    private PixelBorder Warning(string text) => new()
    {
        BorderBrush = Tokens.Brush("Caution"),
        BorderThickness = new Thickness(2, 0, 0, 0),
        Padding = new Thickness(10, 0, 0, 0),
        Margin = new Thickness(0, 10, 0, 0),
        Child = new TextBlock { Text = text, Style = StyleOf("RowHint"), Foreground = Tokens.Brush("Ink") },
    };

    /// An action of a fact: the one icon action of the window, in the square of a row, with the
    /// small icon of the set.
    private static Button IconButton(string icon, string name, string tone, Action click)
    {
        var button = Widgets.IconAction(icon, name, click, ActionSize.Row, tone: tone);
        AutomationProperties.SetName(button, name);
        return button;
    }
}
