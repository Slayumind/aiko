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

        _ = AppLook.Install(new Application());
        var deck = args.Length > 4 && args[4] != "-" ? args[4] : null;
        var newDeck = deck;
        var width = args.Length > 5 && double.TryParse(args[5], out var w) ? w : 1200;
        var height = args.Length > 6 && double.TryParse(args[6], out var h) ? h : 760;

        // The Office of the other environment: given, or none. With it the scene shows both
        // environments, as the window does (D-521), the first one named Aiko and the other Work. The
        // snapshot never reads the settings of this computer.
        var other = args.Length > 7 && args[7] != "-" ? args[7] : null;
        OpenDoors();
        // A deck «+new…» opens the panel of a new deck over the Plan, as the «+» of the column does.
        var tryNewDeck = deck?.StartsWith("+new", StringComparison.Ordinal) == true;
        if (tryNewDeck)
        {
            deck = null;
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var scene = Scene(folder, other, page, deck, TryLimits());
        var frame = new Border { Width = width, Height = height, Child = scene };
        frame.Measure(new Size(width, height));
        frame.Arrange(new Rect(0, 0, width, height));
        frame.UpdateLayout();
        var firstDraw = watch.ElapsedMilliseconds;

        if (tryNewDeck)
        {
            scene.NewDeck(scene.Stores[0]);
            frame.UpdateLayout();
            TypeNewDeck(frame, newDeck!);
        }

        // AIKO_TRY_DECK_FOLDER=<path> puts a folder into the open panel of a deck, as the dialog would.
        if (Environment.GetEnvironmentVariable("AIKO_TRY_DECK_FOLDER") is { Length: > 0 } deckFolder
            && Tree.Find<OfficeNewDeckPanel>(frame, _ => true) is { } panel)
        {
            panel.SetFolder(deckFolder);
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
    /// «card:Aiko:592», «release:Work:64», «deck:SL» or «column:1». AIKO_TRY_DECKS_PICK=<code> selects
    /// a deck of the register, AIKO_TRY_DECK_PICK=card:<n> or release:<n> a card or a release of a
    /// deck, AIKO_TRY_DECK_SCALE=month a deck by months, AIKO_TRY_EDIT=1 opens the deck panel on a deck, AIKO_TRY_NEW_CARD=1 the field of a new
    /// card.
    public static void OpenDoors()
    {
        OfficePlanView.TryScale = Environment.GetEnvironmentVariable("AIKO_TRY_PLAN_SCALE") is "month" or "Month" ? Aiko.Core.Office.PlanScale.Month : Aiko.Core.Office.PlanScale.Day;
        OfficePlanView.TryPick = Environment.GetEnvironmentVariable("AIKO_TRY_PLAN_PICK");
        // AIKO_TRY_DASH_SCALE=quarter opens the dashboard on 90 days, AIKO_TRY_DASH_BACK=<n> rolls
        // its window n days or months back, AIKO_TRY_DASH_PICK selects «column:6», «card:Aiko:592»,
        // «release:Work:64» or «deck:SL».
        OfficeDashboardView.TryScale = Environment.GetEnvironmentVariable("AIKO_TRY_DASH_SCALE") is "quarter" or "Quarter" ? Aiko.Core.Office.DashScale.Quarter : Aiko.Core.Office.DashScale.Week;
        OfficeDashboardView.TryBack = int.TryParse(Environment.GetEnvironmentVariable("AIKO_TRY_DASH_BACK"), out var back) ? back : 0;
        OfficeDashboardView.TryPick = Environment.GetEnvironmentVariable("AIKO_TRY_DASH_PICK");

        // AIKO_TRY_DASH_SPEND=1 opens the dashboard on the spend, from the journals beside the Offices.
        OfficeDashboardView.TrySpend = Environment.GetEnvironmentVariable("AIKO_TRY_DASH_SPEND") == "1";

        // AIKO_TRY_DASH_LIGHT=<code> lights a deck, as the pointer on it in the column of decks does.
        OfficeDashboardView.TryLight = Environment.GetEnvironmentVariable("AIKO_TRY_DASH_LIGHT");
        OfficeDeckView.TryScale = Environment.GetEnvironmentVariable("AIKO_TRY_DECK_SCALE") is "month" or "Month" ? Aiko.Core.Office.DeckScale.Month : null;
        OfficeDeckView.TryPick = Environment.GetEnvironmentVariable("AIKO_TRY_DECK_PICK");
        OfficeDeckView.TryEdit = Environment.GetEnvironmentVariable("AIKO_TRY_EDIT") == "1";
        OfficeDeckView.TryAdding = Environment.GetEnvironmentVariable("AIKO_TRY_NEW_CARD") == "1";
        OfficeSearchView.TryQuery = Environment.GetEnvironmentVariable("AIKO_TRY_SEARCH");
        OfficeSearchView.TryPick = Environment.GetEnvironmentVariable("AIKO_TRY_PICK");
        OfficeSearchView.TryAsk = Number("AIKO_TRY_ASK");
        OfficeSearchView.TryReturn = Number("AIKO_TRY_RETURN");
    }

    /// AIKO_TRY_PANE=<width> gives the panel on the right of the screen the width a drag would (D-560).
    private static PaneMemory Panes(OfficePage page)
    {
        var panes = new PaneMemory();
        var asked = Environment.GetEnvironmentVariable("AIKO_TRY_PANE");
        if (Enum.TryParse<Aiko.Core.Series.Pane>(page.ToString(), out var pane)
            && double.TryParse(asked, System.Globalization.CultureInfo.InvariantCulture, out var width))
        {
            panes.Save(pane, width);
        }

        return panes;
    }

    private static int? Number(string name) => int.TryParse(Environment.GetEnvironmentVariable(name), out var number) ? number : null;

    /// The scene of one or two Office folders at a page, as the window opens it. With the other
    /// folder the first environment is named Aiko and the other Work, as on the mockups (D-521).
    /// AIKO_TRY_CONVERSATIONS=<config folder>;<config folder> gives the search the conversations
    /// Claude Code keeps there, one folder per environment in their order, as the window reads them.
    /// AIKO_TRY_LIMITS=75,90 gives the first environment a five-hour window at 75% and the second at
    /// 90%, as the status line of Claude would: the summary of the dashboard and the chips show their
    /// steps. AIKO_TRY_LIMITS_CODEX=40 gives each environment Codex too, at that percent: with two
    /// agents the limit names its agent by its sign.
    private static OfficeLive? TryLimits()
    {
        if (Environment.GetEnvironmentVariable("AIKO_TRY_LIMITS") is not { Length: > 0 } asked)
        {
            return null;
        }

        var percents = asked.Split(',').Select(p => int.TryParse(p, out var n) ? n : 0).ToList();
        var now = DateTimeOffset.Now;
        IReadOnlyList<Aiko.Core.Terminal.AgentLimit> Limits(string environment)
        {
            var at = environment is "Aiko" or "Snapshot" ? 0 : 1;
            if (at >= percents.Count)
            {
                return [];
            }

            var windows = new List<LimitWindow> { new(LimitKind.FiveHour, percents[at], now.AddHours(2)), new(LimitKind.SevenDay, 40, now.AddDays(3)) };
            var claude = new Aiko.Core.Terminal.AgentLimit(Aiko.Core.AgentCatalog.ClaudeId, new LimitSnapshot(environment, LimitSource.StatusLine, now, windows));
            if (!int.TryParse(Environment.GetEnvironmentVariable("AIKO_TRY_LIMITS_CODEX"), out var codex))
            {
                return [claude];
            }

            var other = new List<LimitWindow> { new(LimitKind.FiveHour, codex, now.AddHours(1)) };
            return [claude, new Aiko.Core.Terminal.AgentLimit("codex", new LimitSnapshot(environment, LimitSource.StatusLine, now, other))];
        }

        return new OfficeLive(Limits, () => Aiko.Core.Terminal.SessionCounts.None);
    }

    public static OfficeScene Scene(string folder, string? other, OfficePage page, string? deck, OfficeLive? live = null, (string First, string Second)? names = null)
    {
        var (first, second) = names ?? ("Aiko", "Work");
        var environment = new AikoEnvironment(other is null ? "Snapshot" : first, ["snapshot"]) { OfficeFolder = folder };
        List<OfficeStore> stores = [new OfficeStore(environment, Dispatcher.CurrentDispatcher)];
        if (other is not null)
        {
            stores.Add(new OfficeStore(new AikoEnvironment(second, ["snapshot-work"]) { OfficeFolder = other }, Dispatcher.CurrentDispatcher));
        }

        // A deck is looked up in every environment: its code is one in the whole Office (D-529).
        var home = deck is null ? null : stores.FirstOrDefault(store => store.Office.FindDeck(deck) is not null)?.Environment.Name;
        var scene = new OfficeScene(stores, new OfficePlace(page, deck, Environment: home), live, Panes(page));

        // AIKO_TRY_NOTICE: the line of a finished first run over the Plan (D-602).
        if (Environment.GetEnvironmentVariable("AIKO_TRY_NOTICE") is { Length: > 0 } notice)
        {
            scene.Notice = notice;
        }

        // AIKO_TRY_SESSION_SIGN=YourTurn: every linked session is open and shows that sign (D-578).
        if (Enum.TryParse<Aiko.Core.Series.StateSign>(Environment.GetEnvironmentVariable("AIKO_TRY_SESSION_SIGN"), out var sessionSign))
        {
            scene.SessionSign = _ => sessionSign;
        }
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
    private static void TypeNewDeck(FrameworkElement frame, string deck)
    {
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
        if (Tree.Find<Canvas>(frame, canvas => canvas.Tag is ColumnDrag drag && drag.Hold(id, by)) is null)
        {
            Log.Write($"AIKO_TRY_DRAG: no row {id} to hold");
        }

        frame.UpdateLayout();
    }
}
