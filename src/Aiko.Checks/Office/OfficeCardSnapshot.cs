using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --snapshot-office-card out.png <office folder> <card number> [width] [height]: the window of one
/// card drawn from the files of an Office folder, at the size the window opens with (640 by 560); the states of OfficeDocumentDoors.
/// Nothing is written to the folder.
static class OfficeCardSnapshot
{
    public static int Run(string[] args)
    {
        if (args is not [_, var path, var folder, var numberText, ..] || !int.TryParse(numberText, out var number))
        {
            Log.Write("--snapshot-office-card: out.png <office folder> <card number> [width] [height]");
            return 1;
        }

        _ = Tips.Install(new Application());
        var width = args.Length > 4 && double.TryParse(args[4], out var w) ? w : 640;
        var height = args.Length > 5 && double.TryParse(args[5], out var h) ? h : 560;

        var scene = new OfficeScene(new OfficeStore(OfficeDocumentDoors.EnvironmentFor(folder), Dispatcher.CurrentDispatcher), new OfficePlace(OfficePage.Decks));
        OfficeDocumentDoors.Card(scene.Stores[0], number);
        var page = new OfficeCardPage(scene, scene.Stores[0], number, () => Log.Write($"--snapshot-office-card: no card {number}"));
        OfficeDocumentDoors.Ask(page);
        var frame = new Border { Width = width, Height = height, Child = page };
        Snapshot.Write(frame, path, scale: 1);
        scene.Leave();
        return 0;
    }
}
