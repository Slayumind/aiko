using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;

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

        _ = AppLook.Install(new Application());
        var width = args.Length > 4 && double.TryParse(args[4], out var w) ? w : 640;
        var height = args.Length > 5 && double.TryParse(args[5], out var h) ? h : 560;

        var scene = new OfficeScene(new OfficeStore(OfficeDocumentDoors.EnvironmentFor(folder), Dispatcher.CurrentDispatcher), new OfficePlace(OfficePage.Plan));
        OfficeDocumentDoors.Card(scene.Stores[0], number);
        OfficeDocumentPage page = new OfficeCardPage(scene, scene.Stores[0], number, () => Log.Write($"--snapshot-office-card: no card {number}"));
        if (OfficeDocumentDoors.Door.StartsWith("D-", StringComparison.Ordinal))
        {
            var office = scene.Stores[0].Office;
            page = new OfficeDecisionPage(scene, scene.Stores[0], office.FindDeck(office.FindCard(number)?.Deck), OfficeDocumentDoors.Door, () => { });
        }

        OfficeDocumentDoors.Ask(page);
        WaitForLinks(scene.Stores[0], number);
        var frame = new Border { Width = width, Height = height, Child = page };
        Snapshot.Write(frame, path, scale: 1);
        scene.Leave();
        return 0;
    }

    /// The decisions and the files of the deck are read on a thread of their own, and the page draws
    /// its links once they are there (D-644).
    private static void WaitForLinks(OfficeStore store, int number)
    {
        var deck = store.Office.FindDeck(store.Office.FindCard(number)?.Deck);
        var until = DateTime.UtcNow.AddSeconds(10);
        while (DeckProjects.Get(deck, () => { }) == DeckSources.None && DateTime.UtcNow < until)
        {
            Thread.Sleep(20);
        }

        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }
}
