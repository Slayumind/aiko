using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --snapshot-office-release out.png <office folder> <release number | new | new:DECK> [width] [height]:
/// the window of one release, or of a new one, drawn from the files of an Office folder at the size
/// the window opens with (640 by 680). Nothing is written to the folder.
static class OfficeReleaseSnapshot
{
    public static int Run(string[] args)
    {
        if (args is not [_, var path, var folder, var which, ..])
        {
            Log.Write("--snapshot-office-release: out.png <office folder> <release number | new | new:DECK> [width] [height]");
            return 1;
        }

        _ = Tips.Install(new Application());
        var width = args.Length > 4 && double.TryParse(args[4], out var w) ? w : 640;
        var height = args.Length > 5 && double.TryParse(args[5], out var h) ? h : 680;
        int? number = int.TryParse(which, out var n) ? n : null;
        var deck = which.StartsWith("new:", StringComparison.Ordinal) ? which[4..] : null;

        var environment = new AikoEnvironment("Snapshot", ["snapshot"]) { OfficeFolder = folder };
        var scene = new OfficeScene(new OfficeStore(environment, Dispatcher.CurrentDispatcher), new OfficePlace(OfficePage.Decks));
        var page = new OfficeReleasePage(scene, scene.Stores[0], number, deck, () => Log.Write($"--snapshot-office-release: no release {which}"));
        var frame = new Border { Width = width, Height = height, Child = page };

        // AIKO_TRY_HOVER=criterion draws the first criterion as the mouse leaves it: its cross
        // shown with the ground of its square, for a look at how big it is beside the text.
        if (Environment.GetEnvironmentVariable("AIKO_TRY_HOVER") == "criterion")
        {
            frame.Measure(new Size(width, height));
            frame.Arrange(new Rect(0, 0, width, height));
            frame.UpdateLayout();
            if (Tree.Find<Button>(frame, b => b.ToolTip as string == Strings.OfficeCriterionDelete) is { Content: Grid { Children: [UIElement ground, ..] } } cross)
            {
                cross.Opacity = 1;
                ground.Opacity = 1;
            }
        }

        Snapshot.Write(frame, path, scale: 1);
        scene.Leave();
        return 0;
    }
}
