using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

public sealed class MemoryBlockTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 13);

    private readonly TestHome _home = new();

    public void Dispose()
    {
        SettingsScene.MemoryState = null;
        _home.Dispose();
    }

    [Fact]
    public void A_fact_goes_only_after_its_question_is_held() => Window.Run(() =>
    {
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Short answers first", "", Day));
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Tests before code", "", Day));
        SettingsScene.MemoryState = "open";
        var keys = new PageKeys();
        var block = Window.Laid(new MemoryBlock(keys));

        Press(block, Strings.MemoryRemove, 0);

        Assert.Equal(2, MemoryStore.Load().Facts.Count);
        Assert.Equal(Strings.SettingsKeyRemoveFact, keys.Asking?.Verb);
        // The question stands in the place of the row and names the fact.
        Assert.Single(Buttons(block, Strings.MemoryRemove));
        Assert.Contains(Window.All<TextBlock>(Window.Laid(block)), text => text.Inlines.OfType<System.Windows.Documents.Run>().Any(run => run.Text == "Short answers first"));

        Hold(keys);

        Assert.Equal("Tests before code", Assert.Single(MemoryStore.Load().Facts).Text);
        Assert.Null(keys.Asking);
        Assert.Single(Buttons(block, Strings.MemoryRemove));
    });

    [Fact]
    public void Esc_keeps_the_fact_and_its_row_comes_back() => Window.Run(() =>
    {
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Short answers first", "", Day));
        SettingsScene.MemoryState = "open";
        var keys = new PageKeys();
        var block = Window.Laid(new MemoryBlock(keys));
        Press(block, Strings.MemoryRemove, 0);
        Assert.Empty(Buttons(block, Strings.MemoryRemove));

        keys.Cancel();

        Assert.Single(MemoryStore.Load().Facts);
        Assert.Single(Buttons(block, Strings.MemoryRemove));
    });

    [Fact]
    public void After_a_fact_is_removed_the_keyboard_is_on_the_one_beside_it() => Window.Run(() => Window.Behind(() =>
    {
        foreach (var text in new[] { "First", "Second", "Third" })
        {
            MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, text, "", Day));
        }

        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Interests, "Paints", "", Day));
        SettingsScene.MemoryState = "open";
        var keys = new PageKeys();
        var block = new MemoryBlock(keys);
        using var window = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("memory", 700, 900) { WindowStyle = 0 }) { RootVisual = block };
        block.UpdateLayout();

        // The middle one gives the keys to the next, the last one to the one before it. With the only
        // one its category is no stop any more: the keys go to the first category that is.
        Remove(1);
        Assert.Same(Buttons(block, Strings.MemoryRemove)[1], System.Windows.Input.Keyboard.FocusedElement);
        Remove(1);
        Assert.Same(Buttons(block, Strings.MemoryRemove)[0], System.Windows.Input.Keyboard.FocusedElement);
        Remove(0);
        Assert.StartsWith(Strings.MemoryCategoryYou, Name(Assert.IsAssignableFrom<ButtonBase>(System.Windows.Input.Keyboard.FocusedElement)), StringComparison.Ordinal);

        void Remove(int at)
        {
            Press(block, Strings.MemoryRemove, at);
            Hold(keys);
            block.UpdateLayout();
        }
    }));

    [Fact]
    public void A_fact_the_model_saved_since_the_page_was_made_survives_a_click() => Window.Run(() =>
    {
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Short answers first", "", Day));
        SettingsScene.MemoryState = "open";
        var block = Window.Laid(new MemoryBlock(new PageKeys()));
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.You, "Paints", "", Day));

        Press(block, Strings.MemoryPin, 0);

        Assert.Equal(["Paints", "Short answers first"], MemoryStore.Load().Facts.Select(fact => fact.Text).Order());
        Assert.True(MemoryStore.Load().In(MemoryCategory.Work).Single().Pinned);
    });

    [Fact]
    public void The_disk_of_a_recent_fact_moves_it_to_the_long_term_shelf() => Window.Run(() =>
    {
        MemoryStore.Change(memory => new MemoryHandEdit(memory with { Facts = [new("F1", MemoryCategory.You, "Paints")] }, MemoryHandOutcome.Done));
        SettingsScene.MemoryState = "open";
        var block = Window.Laid(new MemoryBlock(new PageKeys()));
        Assert.DoesNotContain(Window.All<ButtonBase>(block), found => Name(found) == Strings.MemoryPin);

        Press(block, Strings.MemorySave, 0);

        Assert.True(Assert.Single(MemoryStore.Load().Facts).LongTerm);
        Assert.Contains(Window.All<ButtonBase>(Window.Laid(block)), found => Name(found) == Strings.MemoryPin);
    });

    [Fact]
    public void A_fact_says_its_keys_and_that_it_is_pinned() => Window.Run(() =>
    {
        MemoryStore.Change(memory => new MemoryHandEdit(memory with { Facts = [new("F1", MemoryCategory.You, "Paints") { Keys = ["Ink", "Paper"], LongTerm = true, Pinned = true }] }, MemoryHandOutcome.Done));
        SettingsScene.MemoryState = "open";
        var words = Window.All<TextBlock>(Window.Laid(new MemoryBlock(new PageKeys()))).Select(text => text.Text).ToList();

        Assert.Contains(string.Format(Strings.MemoryKeys, "Ink, Paper"), words);
        Assert.Contains(Strings.MemoryPinned, words);
    });

    [Fact]
    public void The_actions_of_a_fact_are_stops_and_a_category_with_nothing_in_it_is_not() => Window.Run(() =>
    {
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Short answers first", "", Day));
        SettingsScene.MemoryState = "open";
        var stops = Window.All<ButtonBase>(Window.Laid(new MemoryBlock(new PageKeys()))).Where(stop => stop.Focusable).Select(Name).ToList();

        Assert.Equal([$"{Strings.MemoryCategoryYou}, 0/13", $"{Strings.MemoryCategoryWork}, 1/19", Strings.MemoryPin, Strings.MemoryEdit, Strings.MemoryRemove], stops);
    });

    [Fact]
    public void What_is_typed_stays_when_another_category_is_picked() => Window.Run(() =>
    {
        SettingsScene.MemoryState = "add";
        var block = Window.Laid(new MemoryBlock(new PageKeys()));
        Window.All<TextBox>(block).First().Text = "Likes tea";
        Press(block, Strings.MemoryTabInterests, 0);

        Assert.Equal("Likes tea", Window.All<TextBox>(Window.Laid(block)).First().Text);
    });

    [Fact]
    public void An_empty_memory_shows_its_words_and_no_erase() => Window.Run(() =>
    {
        var block = Window.Laid(new MemoryBlock(new PageKeys()));
        var words = Window.All<TextBlock>(block).Select(text => text.Text).ToList();

        Assert.Contains(Strings.MemoryEmpty, words);
        Assert.Contains(SettingsKeys.AddFact.Verb, words);
        Assert.DoesNotContain(SettingsKeys.EraseMemory.Verb, words);
    });

    private static string Name(ButtonBase button) => AutomationProperties.GetName(button);

    private static List<ButtonBase> Buttons(MemoryBlock block, string name) =>
        [.. Window.All<ButtonBase>(block).Where(found => Name(found) == name)];

    /// The open question held for its time.
    private static void Hold(PageKeys keys)
    {
        keys.Press();
        var frame = new System.Windows.Threading.DispatcherFrame();
        var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        wait.Tick += (_, _) => frame.Continue = false;
        wait.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        wait.Stop();
        keys.Release();
    }

    private static void Press(MemoryBlock block, string name, int at)
    {
        var button = Window.All<ButtonBase>(block).Where(found => Name(found) == name).ElementAt(at);
        button.RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent));
    }
}
