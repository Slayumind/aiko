using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --snapshot-office out.png <office folder> <page> [deck] [width] [height] [other office]: one screen of the Office
/// drawn from the files of an Office folder, the way the window shows it. Nothing is written to the
/// folder: the screen only reads. Pages: Decks, Deck, Focus, Roadmap, Archive.
static class OfficeSnapshot
{
    public static int Run(string[] args)
    {
        if (args is not [_, var path, var folder, var pageName, ..] || !Enum.TryParse<OfficePage>(pageName, ignoreCase: true, out var page))
        {
            Log.Write("--snapshot-office: out.png <office folder> <Decks | Deck | Focus | Roadmap | Archive> [deck] [width] [height] [other office folder]");
            return 1;
        }

        _ = Tips.Install(new Application());
        var deck = args.Length > 4 && args[4] != "-" ? args[4] : null;
        var width = args.Length > 5 && double.TryParse(args[5], out var w) ? w : 1200;
        var height = args.Length > 6 && double.TryParse(args[6], out var h) ? h : 760;

        // The Office of the other environment, for the count of both on Focus: given, or none. The
        // snapshot never reads the settings of this computer.
        var other = args.Length > 7 && args[7] != "-" ? args[7] : null;
        OfficeFocusView.OtherOffices = _ => other is null ? [] : [other];

        var environment = new AikoEnvironment("Snapshot", ["snapshot"]) { OfficeFolder = folder };
        var scene = new OfficeScene(new OfficeStore(environment, Dispatcher.CurrentDispatcher), new OfficePlace(page, deck));
        var frame = new Border { Width = width, Height = height, Child = scene };
        Snapshot.Write(frame, path, scale: 1);
        scene.Leave();
        return 0;
    }
}
