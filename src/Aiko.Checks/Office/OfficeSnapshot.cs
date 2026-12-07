using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// --snapshot-office out.png <office folder> <page> [deck] [width] [height] [other office]: one screen of the Office
/// drawn from the files of an Office folder, the way the window shows it. Nothing is written to the
/// folder: the screen only reads. Pages: Plan, Decks, Deck, Dashboard, Search. The same screens in the
/// whole window, title bar included: --snapshot-terminal out.png office:<page>[:deck] <office folder>
/// [other office folder] (TerminalSnapshot).
static class OfficeSnapshot
{
    public static int Run(string[] args)
    {
        if (args is not [_, var path, var folder, var pageName, ..] || !Enum.TryParse<OfficePage>(pageName, ignoreCase: true, out var page))
        {
            Log.Write("--snapshot-office: out.png <office folder> <Plan | Decks | Deck | Dashboard | Search> [deck] [width] [height] [other office folder]");
            return 1;
        }

        _ = Tips.Install(new Application());
        var deck = args.Length > 4 && args[4] != "-" ? args[4] : null;
        var width = args.Length > 5 && double.TryParse(args[5], out var w) ? w : 1200;
        var height = args.Length > 6 && double.TryParse(args[6], out var h) ? h : 760;

        // The Office of the other environment: given, or none. With it the scene shows both
        // environments, as the window does (D-521), the first one named Aiko and the other Work. The
        // snapshot never reads the settings of this computer.
        var other = args.Length > 7 && args[7] != "-" ? args[7] : null;
        OpenDoors();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var scene = Scene(folder, other, page, deck);
        var frame = new Border { Width = width, Height = height, Child = scene };
        frame.Measure(new Size(width, height));
        frame.Arrange(new Rect(0, 0, width, height));
        frame.UpdateLayout();
        var firstDraw = watch.ElapsedMilliseconds;

        if (page == OfficePage.Decks && deck is not null && deck.StartsWith("+new", StringComparison.Ordinal))
        {
            OpenNewDeck(frame, deck);
        }

        // AIKO_TRY_EDIT=1 on a deck opens its panel by the pencil, for a look at the deck edit.
        if (page == OfficePage.Deck && Environment.GetEnvironmentVariable("AIKO_TRY_EDIT") == "1")
        {
            Tree.Find<Button>(frame, b => Equals(b.ToolTip, Strings.OfficeEditDeck))?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            frame.UpdateLayout();
        }

        // AIKO_TRY_SCROLL=<pixels> scrolls the longest list of the screen down, for a look at what
        // stays in place.
        long? scrolled = null;
        if (double.TryParse(Environment.GetEnvironmentVariable("AIKO_TRY_SCROLL"), out var scroll))
        {
            watch.Restart();
            if (Tree.Walk(frame).OfType<ScrollViewer>().MaxBy(viewer => viewer.ScrollableHeight) is { } viewer)
            {
                viewer.ScrollToVerticalOffset(scroll);
                frame.UpdateLayout();
            }

            scrolled = watch.ElapsedMilliseconds;
        }

        // AIKO_TRY_DRAG=<id>,<dx>,<dy> holds that row (a card on Today, a release on the Roadmap, a
        // card of a deck) in the air, moved by dx and dy from its middle, for a look at the drag.
        if (Environment.GetEnvironmentVariable("AIKO_TRY_DRAG") is { Length: > 0 } held)
        {
            Hold(frame, held);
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

    /// The states of the screens for a picture, from the AIKO_TRY_ variables: AIKO_TRY_SEARCH=<text>
    /// types into the search, AIKO_TRY_PICK=<group:environment:id> selects a row of it, as
    /// «Archive:Work:394» or «Releases:Aiko:12»,
    /// AIKO_TRY_ASK=<card number> asks with the red strip to delete it, and AIKO_TRY_RETURN=<card
    /// number> returns it to its column, which writes: use it on a copy of the folders.
    /// AIKO_TRY_PLAN_SCALE=month opens the Plan in the month scale; AIKO_TRY_PLAN_PICK selects on it
    /// «card:Aiko:592», «release:Work:64», «deck:SL» or «column:1».
    public static void OpenDoors()
    {
        OfficePlanView.TryScale = Environment.GetEnvironmentVariable("AIKO_TRY_PLAN_SCALE") is "month" or "Month" ? Aiko.Core.Office.PlanScale.Month : Aiko.Core.Office.PlanScale.Day;
        OfficePlanView.TryPick = Environment.GetEnvironmentVariable("AIKO_TRY_PLAN_PICK");
        OfficeSearchView.TryQuery = Environment.GetEnvironmentVariable("AIKO_TRY_SEARCH");
        OfficeSearchView.TryPick = Environment.GetEnvironmentVariable("AIKO_TRY_PICK");
        OfficeSearchView.TryAsk = Number("AIKO_TRY_ASK");
        OfficeSearchView.TryReturn = Number("AIKO_TRY_RETURN");
    }

    private static int? Number(string name) => int.TryParse(Environment.GetEnvironmentVariable(name), out var number) ? number : null;

    /// The scene of one or two Office folders at a page, as the window opens it. With the other
    /// folder the first environment is named Aiko and the other Work, as on the mockups (D-521).
    /// AIKO_TRY_CONVERSATIONS=<config folder>;<config folder> gives the search the conversations
    /// Claude Code keeps there, one folder per environment in their order, as the window reads them.
    public static OfficeScene Scene(string folder, string? other, OfficePage page, string? deck)
    {
        var environment = new AikoEnvironment(other is null ? "Snapshot" : "Aiko", ["snapshot"]) { OfficeFolder = folder };
        List<OfficeStore> stores = [new OfficeStore(environment, Dispatcher.CurrentDispatcher)];
        if (other is not null)
        {
            stores.Add(new OfficeStore(new AikoEnvironment("Work", ["snapshot-work"]) { OfficeFolder = other }, Dispatcher.CurrentDispatcher));
        }

        // A deck is looked up in every environment: its code is one in the whole Office (D-529).
        var home = deck is null ? null : stores.FirstOrDefault(store => store.Office.FindDeck(deck) is not null)?.Environment.Name;
        var scene = new OfficeScene(stores, new OfficePlace(page, deck, Environment: home));
        if (Environment.GetEnvironmentVariable("AIKO_TRY_CONVERSATIONS") is { Length: > 0 } configs)
        {
            var folders = stores.Zip(configs.Split(';'), (store, config) => (store.Environment.Name, config)).ToList();
            var conversations = new ConversationShelf().LoadAsync(folders).GetAwaiter().GetResult();
            scene.FindConversations = query => [.. Conversations(SessionSearch.Find(TerminalSessions.Empty, conversations, query))];
            scene.ConversationsRead();
        }

        return scene;
    }

    /// The conversations found, none of them a session of Aiko: all asleep.
    private static IEnumerable<SearchConversation> Conversations(SearchResult found) =>
        found.Open.Concat(found.Closed).Concat(found.Outside).Select(hit => new SearchConversation(hit, StateSign.Asleep));

    /// The deck "+new" draws the register with the panel "New deck" open. "+new=Q" also types Q as
    /// the name and presses Create, to see the words of a refusal. Use it only with a name the core
    /// refuses: a good name makes the deck in the folder.
    private static void OpenNewDeck(FrameworkElement frame, string deck)
    {
        frame.Measure(new Size(frame.Width, frame.Height));
        frame.Arrange(new Rect(0, 0, frame.Width, frame.Height));
        frame.UpdateLayout();
        Tree.Find<Button>(frame, b => Equals(b.ToolTip, Strings.OfficeNewDeck))?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        frame.UpdateLayout();
        if (deck.Split('=', 2) is [_, var name])
        {
            if (Tree.Find<TextBox>(frame, _ => true) is { } field)
            {
                field.Text = name;
            }

            DependencyObject? create = Tree.Find<TextBlock>(frame, t => t.Text == Strings.Create);
            while (create is not null and not Button)
            {
                create = VisualTreeHelper.GetParent(create);
            }

            (create as Button)?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            frame.UpdateLayout();
        }
    }

    private static void Hold(FrameworkElement frame, string held)
    {
        var parts = held.Split(',');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var id)
            || !double.TryParse(parts[1], CultureInfo.InvariantCulture, out var dx) || !double.TryParse(parts[2], CultureInfo.InvariantCulture, out var dy))
        {
            Log.Write("AIKO_TRY_DRAG: <id>,<dx>,<dy>");
            return;
        }

        var by = new Vector(dx, dy);
        var found = Tree.Find<Canvas>(frame, canvas => canvas.Tag is ColumnDrag drag && drag.Hold(id, by)) is not null
            || Tree.Find<FrameworkElement>(frame, element => element.Tag is OfficeDeckView view && view.Hold(id, by)) is not null;
        if (!found)
        {
            Log.Write($"AIKO_TRY_DRAG: no row {id} to hold");
        }

        frame.UpdateLayout();
    }
}
