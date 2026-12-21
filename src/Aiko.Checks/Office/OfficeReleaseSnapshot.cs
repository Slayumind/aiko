using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --snapshot-office-release out.png <office folder> <release number | new | new:DECK> [width] [height]:
/// the window of one release, or of a new one, drawn from the files of an Office folder at the size
/// the window opens with (640 by 560); the states of OfficeDocumentDoors. Nothing is written to the folder.
static class OfficeReleaseSnapshot
{
    public static int Run(string[] args)
    {
        if (args is not [_, var path, var folder, var which, ..])
        {
            Log.Write("--snapshot-office-release: out.png <office folder> <release number | new | new:DECK> [width] [height]");
            return 1;
        }

        _ = AppLook.Install(new Application());
        var width = args.Length > 4 && double.TryParse(args[4], out var w) ? w : 640;
        var height = args.Length > 5 && double.TryParse(args[5], out var h) ? h : 560;
        int? number = int.TryParse(which, out var n) ? n : null;
        var deck = which.StartsWith("new:", StringComparison.Ordinal) ? which[4..] : null;

        var scene = new OfficeScene(new OfficeStore(OfficeDocumentDoors.EnvironmentFor(folder), Dispatcher.CurrentDispatcher), new OfficePlace(OfficePage.Plan));
        if (number is { } known)
        {
            OfficeDocumentDoors.Release(scene.Stores[0], known);
        }

        var page = new OfficeReleasePage(scene, scene.Stores[0], number, deck, () => Log.Write($"--snapshot-office-release: no release {which}"));
        OfficeDocumentDoors.Ask(page);
        var frame = new Border { Width = width, Height = height, Child = page };

        Snapshot.Write(frame, path, scale: 1);
        scene.Leave();
        return 0;
    }
}
