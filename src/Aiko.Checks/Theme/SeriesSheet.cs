using System.Windows;
using System.Windows.Controls;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.Checks;

/// --snapshot-series out.png: the shared parts of the screens of the series on one sheet, as the
/// screens use them: the keys line in every tone, the red strip half held, a session row asking
/// "close?" half filled, flat bars at every step, free, faded, merged and empty, the state signs,
/// the choice in brackets and the split of a screen. Nothing is read.
static class SeriesSheet
{
    public static void Write(string path)
    {
        var sheet = new StackPanel { Width = 640 };
        sheet.Children.Add(Keys([
            new KeyAction(new KeyPair("Enter", Strings.KeysSearch), () => { }),
            new KeyAction(new KeyPair("Space", "ready", KeyTone.Ready), () => { }),
            new KeyAction(KeyPairs.Closed("D", "done", 4), () => { }),
            new KeyAction(KeyPairs.Delete, () => { }),
            new KeyAction(KeyPairs.Cancel, () => { }),
        ]));
        sheet.Children.Add(Gap());
        sheet.Children.Add(Keys([new KeyAction(KeyPairs.HoldToDelete, () => { }), new KeyAction(KeyPairs.Cancel, () => { })]));
        sheet.Children.Add(Gap());

        // The strip and the row held for one second of two: half full.
        var start = DateTimeOffset.Now;
        var clock = start;
        var stripFill = new HoldFill(() => clock);
        var strip = new HoldStrip(stripFill, "Карточку {0} и её {1} комментария вернуть будет нельзя.", "«Собрать 3D-модель дома и навык рендера»", "2")
        {
            Margin = new Thickness(20, 0, 20, 0),
        };
        var rowFill = new HoldFill(() => clock);
        stripFill.Press();
        rowFill.Press();
        clock = start.AddSeconds(1);
        stripFill.Follow();
        rowFill.Follow();
        sheet.Children.Add(strip);
        sheet.Children.Add(Gap());
        sheet.Children.Add(Row(rowFill));
        sheet.Children.Add(Gap());

        sheet.Children.Add(Signs());
        sheet.Children.Add(Gap());
        foreach (var bar in Bars())
        {
            bar.Margin = new Thickness(20, 0, 20, 10);
            sheet.Children.Add(bar);
        }

        var choice = new BracketChoice(["день", "месяц"], 0) { Margin = new Thickness(20, 4, 20, 10) };
        sheet.Children.Add(choice);
        sheet.Children.Add(new StageSplit(Pane.Plan, new PaneMemory())
        {
            Height = 120,
            Stage = Widgets.Text("stage", "TextSmall", "QuietText", FontWeights.Normal),
            Panel = Widgets.Text("panel 280", "TextSmall", "QuietText", FontWeights.Normal),
        });
        Snapshot.Write(sheet, path);
    }

    private static KeysLine Keys(IReadOnlyList<KeyAction> actions)
    {
        var line = new KeysLine();
        line.Show(actions);
        return line;
    }

    private static FrameworkElement Gap() => new Border { Height = 14 };

    /// A session row that asks "close?": red ground and words, the fill under them.
    private static FrameworkElement Row(HoldFill fill)
    {
        var row = new Grid { Width = 250, Height = 30, Background = HoldFill.AskingGround, HorizontalAlignment = HorizontalAlignment.Left };
        row.Children.Add(fill);
        var words = new DockPanel { Margin = new Thickness(0, 0, 18, 0) };
        var ask = Widgets.Text("закрыть?", "TextSmall", "Destructive", FontWeights.Normal);
        DockPanel.SetDock(ask, Dock.Right);
        words.Children.Add(ask);
        var sign = SignMark.Create(StateSign.YourTurn);
        sign.Foreground = Tokens.Brush("Destructive");
        words.Children.Add(sign);
        words.Children.Add(Widgets.Text("diary-table-gallery", "TextBody", "Destructive", FontWeights.Normal));
        row.Children.Add(words);
        return row;
    }

    private static FrameworkElement Signs()
    {
        var row = new WrapPanel { Margin = new Thickness(20, 0, 20, 0) };
        foreach (var sign in Enum.GetValues<StateSign>())
        {
            row.Children.Add(SignMark.Create(sign));
            row.Children.Add(Widgets.Text(StateSigns.Word(sign), "TextSmall", "QuietText", FontWeights.Normal));
            row.Children.Add(new Border { Width = 12 });
        }

        return row;
    }

    private static IEnumerable<FlatBar> Bars()
    {
        var blue = Tokens.Brush("DeckIndigo");
        var rose = Tokens.Brush("DeckRose");
        var steps = new FlatBar();
        steps.Show([.. Enumerable.Range(0, StepBars.Levels).Select(level => new FlatDivision(blue, level)), FlatBar.Free(), FlatBar.Free()]);
        yield return steps;

        var faded = new FlatBar();
        faded.Show([new FlatDivision(rose, 4), new FlatDivision(blue, 4, Dim: true), new FlatDivision(blue, 2, Dim: true), FlatBar.Free()]);
        yield return faded;

        // 30 cards: one division per deck, as wide as its count.
        var items = Enumerable.Range(0, 30).Select(at => new BarItem(at % 3 == 0 ? "ROSE" : "BLUE", at % 2)).ToList();
        var merged = new FlatBar();
        merged.Show(FlatBar.From(StepBars.Layout(items, 2), group => group == "ROSE" ? rose : blue));
        yield return merged;

        var empty = new FlatBar();
        empty.Show([]);
        yield return empty;

        var column = new FlatBar { Orientation = Orientation.Vertical, Width = 60, Height = 120, HorizontalAlignment = HorizontalAlignment.Left };
        column.Show([new FlatDivision(rose, 4), new FlatDivision(rose, 4), new FlatDivision(blue, 4), new FlatDivision(blue, 4), new FlatDivision(blue, 4)]);
        yield return column;
    }
}
