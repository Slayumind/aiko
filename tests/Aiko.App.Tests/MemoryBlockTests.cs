using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Aiko.Core;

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
    public void The_bin_of_a_fact_takes_it_out_of_the_file() => Window.Run(() =>
    {
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Short answers first", "", Day));
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Tests before code", "", Day));
        SettingsScene.MemoryState = "open";
        var block = Window.Laid(new MemoryBlock(new PageKeys()));

        Press(block, Strings.Remove, 0);

        Assert.Equal("Tests before code", Assert.Single(MemoryStore.Load().Facts).Text);
    });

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
        Assert.DoesNotContain(Window.All<ButtonBase>(block), found => Equals(found.ToolTip, Strings.MemoryPin));

        Press(block, Strings.MemorySave, 0);

        Assert.True(Assert.Single(MemoryStore.Load().Facts).LongTerm);
        Assert.Contains(Window.All<ButtonBase>(Window.Laid(block)), found => Equals(found.ToolTip, Strings.MemoryPin));
    });

    private static void Press(MemoryBlock block, string tip, int at)
    {
        var button = Window.All<ButtonBase>(block).Where(found => Equals(found.ToolTip, tip)).ElementAt(at);
        button.RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent));
    }
}
