using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --snapshot-office out.png <office folder> <page> [deck] [width] [height]: one screen of the Office
/// drawn from the files of an Office folder, the way the window shows it. Nothing is written to the
/// folder: the screen only reads. Pages: Decks, Deck, Focus, Roadmap, Archive.
static class OfficeSnapshot
{
    public static int Run(string[] args)
    {
        if (args is not [_, var path, var folder, var pageName, ..] || !Enum.TryParse<OfficePage>(pageName, ignoreCase: true, out var page))
        {
            Log.Write("--snapshot-office: out.png <office folder> <Decks | Deck | Focus | Roadmap | Archive> [deck] [width] [height]");
            return 1;
        }

        _ = Tips.Install(new Application());
        var deck = args.Length > 4 && args[4] != "-" ? args[4] : null;
        var width = args.Length > 5 && double.TryParse(args[5], out var w) ? w : 1200;
        var height = args.Length > 6 && double.TryParse(args[6], out var h) ? h : 760;

        // States of the archive for a picture: AIKO_TRY_SEARCH=<text> types into its search,
        // AIKO_TRY_ASK=<card number> opens the delete dialog of that card.
        OfficeArchiveView.TrySearch = Environment.GetEnvironmentVariable("AIKO_TRY_SEARCH");
        OfficeArchiveView.TryAsk = int.TryParse(Environment.GetEnvironmentVariable("AIKO_TRY_ASK"), out var ask) ? ask : null;

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var environment = new AikoEnvironment("Snapshot", ["snapshot"]) { OfficeFolder = folder };
        var scene = new OfficeScene(new OfficeStore(environment, Dispatcher.CurrentDispatcher), new OfficePlace(page, deck));
        var frame = new Border { Width = width, Height = height, Child = scene };
        frame.Measure(new Size(width, height));
        frame.Arrange(new Rect(0, 0, width, height));
        frame.UpdateLayout();
        var firstDraw = watch.ElapsedMilliseconds;

        // AIKO_TRY_SCROLL=<pixels> scrolls the longest list of the screen down, for a look at what
        // stays in place.
        long? scrolled = null;
        if (double.TryParse(Environment.GetEnvironmentVariable("AIKO_TRY_SCROLL"), out var scroll))
        {
            watch.Restart();
            if (Longest(frame) is { } viewer)
            {
                viewer.ScrollToVerticalOffset(scroll);
                frame.UpdateLayout();
            }

            scrolled = watch.ElapsedMilliseconds;
        }

        // AIKO_TRY_TIMING=<file> writes how long the first layout of the screen took.
        if (Environment.GetEnvironmentVariable("AIKO_TRY_TIMING") is { Length: > 0 } timing)
        {
            File.WriteAllText(timing, $"{page} first layout: {firstDraw} ms; scroll: {scrolled?.ToString() ?? "-"} ms{Environment.NewLine}");
        }

        Snapshot.Write(frame, path, scale: 1);
        scene.Leave();
        return 0;
    }

    private static ScrollViewer? Longest(DependencyObject root)
    {
        ScrollViewer? best = root as ScrollViewer;
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (Longest(System.Windows.Media.VisualTreeHelper.GetChild(root, i)) is { } found
                && (best is null || found.ScrollableHeight > best.ScrollableHeight))
            {
                best = found;
            }
        }

        return best;
    }
}
