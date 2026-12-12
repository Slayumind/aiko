using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.Checks;

/// --try-office-keys: the keys of the Office as a person presses them, on copies of the Offices. The
/// register without a pick has no panel (D-572); a click picks a deck, its panel comes, and Enter
/// opens it, also with the keyboard nowhere in the window (D-573); a deck picked in the Plan opens
/// with Enter too. ↑↓ select the neighbour row on the Plan, a deck and the dashboard, and the card
/// in the panel has the pairs of the mockup: no Space, C writes, E edits (D-585). The keys go to the
/// element that has the keyboard, as a real press does.
static class OfficeKeysCheck
{
    public static int Run(string reportPath, IReadOnlyList<string> officeFolders)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok)
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}");
        }

        var application = Tips.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += async (_, _) =>
        {
            // Every Office named, as the window holds both environments.
            var stores = new List<OfficeStore>();
            var copies = new List<string>();
            foreach (var (folder, at) in officeFolders.Select((folder, at) => (folder, at)))
            {
                var copy = CheckFolder.Fresh("keys-office-" + at);
                if (Directory.Exists(copy))
                {
                    Directory.Delete(copy, recursive: true);
                }

                Directory.CreateDirectory(copy);
                foreach (var file in Directory.GetFiles(folder, "*.json"))
                {
                    File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
                }

                copies.Add(copy);
                stores.Add(new OfficeStore(new AikoEnvironment("Keys" + at, ["keys" + at]) { OfficeFolder = copy }, Dispatcher.CurrentDispatcher));
            }

            var scene = new OfficeScene(stores, new OfficePlace(OfficePage.Plan));
            // The column of decks at the left and the keys line along the bottom, as the window has them (D-595).
            var host = new DockPanel();
            var legend = new Border { Width = 252, Child = scene.Legend };
            DockPanel.SetDock(legend, Dock.Left);
            host.Children.Add(legend);
            DockPanel.SetDock(scene.KeysHost, Dock.Bottom);
            host.Children.Add(scene.KeysHost);
            host.Children.Add(scene);
            Root = host;
            var window = new Window { Left = -10000, Top = -10000, Width = 1300, Height = 800, ShowInTaskbar = false, ShowActivated = true, WindowStyle = WindowStyle.None, Content = host };

            // The window hands its keys to the Office, as the window of the terminal does (D-573).
            window.PreviewKeyDown += (_, e) => e.Handled |= scene.KeyDownInWindow(e);
            window.Show();
            window.Activate();
            scene.Focus();
            await Task.Delay(600);

            // Nothing picked: no panel at the right (D-572, D-595).
            Check("the Plan without a pick has no panel", Split(scene)?.Panel is null);

            // ↓ with nothing picked takes the first row, Esc clears (D-585).
            Keyboard.ClearFocus();
            Press(Key.Down, window);
            await Task.Delay(300);
            Check("↓ on the Plan picks the first row and its panel comes", Split(scene)?.Panel is not null);
            Keyboard.ClearFocus();
            Press(Key.Escape, window);
            await Task.Delay(300);
            Check("Esc clears the row picked by the arrow", Split(scene)?.Panel is null);

            // A click on a deck of the column opens it (D-595).
            var row = Tree.Walk(scene.Legend).OfType<Border>().FirstOrDefault(border => border.ToolTip is string && border.Cursor == Cursors.Hand);
            Check("the column has a deck row to click", row is not null);
            if (row is not null)
            {
                Click(row);
                await Task.Delay(500);
                Check($"a click on a deck of the column opens it (now {scene.Place.Page})", scene.Place.Page == OfficePage.Deck);
            }

            // The Plan with a deck picked: Enter opens the deck (D-572).
            var deck = stores.SelectMany(store => store.Office.Decks).FirstOrDefault(d => d.Code.Length > 0)?.Code;
            if (deck is not null)
            {
                OfficePlanView.TryPick = "deck:" + deck;
                scene.Go(new OfficePlace(OfficePage.Plan));
                await Task.Delay(500);
                OfficePlanView.TryPick = null;
                Keyboard.ClearFocus();
                Press(Key.Enter, window);
                await Task.Delay(500);
                Check($"Enter on a deck picked in the Plan opens it (now {scene.Place.Page} {scene.Place.Deck})", scene.Place.Page == OfficePage.Deck && scene.Place.Deck == deck);
            }

            await EnterSession(scene, stores, report, Check);
            await CardInPanel(scene, window, Check);
            await Arrows(scene, stores, window, report, Check);
            await ReleaseFromCard(scene, stores, report, Check);
            await NewDeckFolder(scene, stores, host, Check);

            window.Close();

            foreach (var store in stores)
            {
                store.Dispose();
            }

            foreach (var copy in copies)
            {
                Directory.Delete(copy, recursive: true);
            }
            if (Held.Count > 0)
            {
                report.Add("  keys held by the person during the check: " + string.Join(", ", Held));
            }

            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();
        return failed ? 1 : 0;
    }

    /// Ctrl+Enter on a card picked in the Plan, by its pair of the keys line (the pair runs what the
    /// key runs): without a session one starts; with an open one linked to it, that one comes
    /// forward and no second one starts, and the pair says it runs.
    private static async Task EnterSession(OfficeScene scene, List<OfficeStore> stores, List<string> report, Action<string, bool> check)
    {
        var offices = stores.Select(store => new PlanOffice(store.Environment.Name, store.Office)).ToList();
        if (OfficePlan.Board(offices, PlanScale.Day, OfficeStore.Today).Rows.FirstOrDefault() is not { } row)
        {
            report.Add("  no card in the Plan: Ctrl+Enter not checked");
            return;
        }

        var started = 0;
        var opened = new List<string>();
        scene.SessionAsked += (_, _) => started++;
        scene.SessionOpenAsked += opened.Add;
        scene.SessionEnvironment = id => id == "live" ? "Elsewhere" : null;

        OfficePlanView.TryPick = $"card:{row.Key.Environment}:{row.Key.Number}";
        scene.Go(new OfficePlace(OfficePage.Plan));
        await Task.Delay(400);
        OfficePlanView.TryPick = null;
        check("a picked card offers Ctrl+Enter to session", SessionPair(scene)?.Verb == Strings.KeysSession);
        Run(SessionPair(scene));
        check($"Ctrl+Enter without a session starts one (started {started}, opened {opened.Count})", started == 1 && opened.Count == 0);

        var store = scene.StoreOf(row.Key.Environment);
        store.Change(office => OfficeSessions.LinkToCard(office, "live", row.Key.Number, OfficeStore.Now));
        await Task.Delay(400);
        check("a card with an open session says it runs", SessionPair(scene)?.Verb == Strings.KeysToSession);
        Run(SessionPair(scene));
        check($"Ctrl+Enter with an open session goes to it (started {started}, opened {string.Join(",", opened)})", started == 1 && opened.SequenceEqual(["live"]));
    }

    /// The card selected in the Plan stands in the panel (D-579): the window shows one keys line,
    /// the pairs of the card; Del puts the red strip in the panel, Esc takes it away, a second Esc
    /// clears the selection and the panel goes.
    private static async Task CardInPanel(OfficeScene scene, Window window, Action<string, bool> check)
    {
        static int Lines(DependencyObject scene) => Tree.Walk(Root ?? scene).OfType<KeysLine>().Count(line => line.IsVisible);
        static bool Strip(DependencyObject scene) => Split(scene)?.Panel is { } panel && Tree.Walk(panel).OfType<HoldStrip>().Any();

        check("a picked card stands in the panel", Split(scene)?.Panel is OfficeDocumentPage);
        check($"the window shows one keys line (now {Lines(scene)})", Lines(scene) == 1);
        var clear = Aiko.Core.Strings.PlanKeyClear;
        check("the keys line has the pairs of the card", PairVerbs(scene).Contains(Aiko.Core.Strings.KeysDelete) && PairVerbs(scene).Contains(clear));

        Keyboard.ClearFocus();
        Press(Key.Delete, window);
        await Task.Delay(300);
        check("Del puts the red strip in the panel", Strip(scene));
        Press(Key.Escape, window);
        await Task.Delay(300);
        check("Esc takes the strip away and keeps the card", !Strip(scene) && Split(scene)?.Panel is OfficeDocumentPage);
        Press(Key.Escape, window);
        await Task.Delay(400);
        check("a second Esc clears the selection, the panel goes", Split(scene)?.Panel is null);
    }

    /// ↑↓ on the Plan, a deck and the dashboard (D-585): with nothing selected ↓ takes the first row,
    /// the next ↓ its neighbour, the last row of a column leads to the next column. The card in the
    /// panel has the pairs of the mockup; Space ticks nothing, C opens the field of a comment, E puts
    /// the caret in the title.
    private static async Task Arrows(OfficeScene scene, List<OfficeStore> stores, Window window, List<string> report, Action<string, bool> check)
    {
        bool Shows(PlanKey key) => Split(scene)?.Panel is OfficeDocumentPage page && page.Shows(scene.StoreOf(key.Environment), key.Number);
        async Task Down()
        {
            Keyboard.ClearFocus();
            Press(Key.Down, window);
            await Task.Delay(300);
        }

        var offices = stores.Select(store => new PlanOffice(store.Environment.Name, store.Office)).ToList();
        var board = OfficePlan.Board(offices, PlanScale.Day, OfficeStore.Today);
        var shown = board.Columns.Where(column => !OfficePlan.Hides(board.Scale, column, OfficeStore.Today)).ToList();
        var rows = shown.SelectMany(column => column.Rows).ToList();
        if (rows.Count < 2)
        {
            report.Add("  fewer than two cards in the Plan: the arrows not checked");
            return;
        }

        scene.Go(new OfficePlace(OfficePage.Plan));
        await Task.Delay(400);
        check("the Plan starts with nothing selected", Split(scene)?.Panel is null);
        await Down();
        check($"↓ with nothing selected takes the first card ({rows[0].Key.Number})", Shows(rows[0].Key));
        await Down();
        check($"the next ↓ takes its neighbour ({rows[1].Key.Number})", Shows(rows[1].Key));

        if (shown.FirstOrDefault(column => column.Rows.Count > 0) is { } first && shown.SkipWhile(column => column != first).Skip(1).FirstOrDefault(column => column.Rows.Count > 0) is { } next)
        {
            var last = first.Rows[^1].Key;
            OfficePlanView.TryPick = $"card:{last.Environment}:{last.Number}";
            scene.Go(new OfficePlace(OfficePage.Dashboard));
            scene.Go(new OfficePlace(OfficePage.Plan));
            await Task.Delay(400);
            OfficePlanView.TryPick = null;
            await Down();
            check($"↓ on the last card of a column takes the first of the next ({next.Rows[0].Key.Number})", Shows(next.Rows[0].Key));
        }

        var verbs = PairVerbs(scene);
        report.Add("  the pairs of the card: " + string.Join(" · ", verbs));
        check("the card has ↑↓, C, E and A, and no pair of an item",
            new[] { Strings.KeysCard, Strings.KeysComment, Strings.KeysEdit, Strings.KeysArchive }.All(verbs.Contains) && !verbs.Contains(Strings.KeysItem));

        var card = Split(scene)?.Panel is OfficeDocumentPage ? rows.First(row => Shows(row.Key)).Key : rows[0].Key;
        var store = scene.StoreOf(card.Environment);
        var before = store.Office.FindCard(card.Number)?.Description;
        Keyboard.ClearFocus();
        Press(Key.Space, window);
        await Task.Delay(300);
        check("Space ticks nothing", store.Office.FindCard(card.Number)?.Description == before);

        Keyboard.ClearFocus();
        Press(Key.C, window);
        await Task.Delay(300);
        check("C opens the field of a comment in the panel", Keyboard.FocusedElement is TextBox { AcceptsReturn: true } comment && Ancestors(comment).Contains(Split(scene)!.Panel));
        Press(Key.Escape);
        await Task.Delay(200);

        Keyboard.ClearFocus();
        Press(Key.E, window);
        await Task.Delay(300);
        check("E puts the caret in the title", Keyboard.FocusedElement is TextBox { AcceptsReturn: false } title && title.Text == store.Office.FindCard(card.Number)?.Title);

        // Enter saves the title and gives the keyboard to the window, not back to the title and not
        // to nobody: the next key has to reach the screen.
        Press(Key.Enter, window);
        await Task.Delay(200);
        check($"Enter in the title gives the keyboard to the window (now {Keyboard.FocusedElement?.GetType().Name ?? "nobody"})", Keyboard.FocusedElement is not null and not TextBox);
        Keyboard.ClearFocus();

        // A deck with nothing selected: ↓ takes its first card.
        if (store.Office.FindCard(card.Number)?.Deck is { Length: > 0 } code && OfficeBoard.Board(store.Office, code, OfficeStore.Today) is { } deck
            && BoardStep.Deck(deck, null, 1) is { } firstCard)
        {
            scene.Go(new OfficePlace(OfficePage.Deck, code, Environment: store.Environment.Name));
            await Task.Delay(400);
            await Down();
            check($"↓ on a deck takes its first card ({firstCard.Number})", Shows(new PlanKey(store.Environment.Name, firstCard.Number)));
        }

        // The dashboard: ↓ takes the first thing done in the window.
        var dash = OfficeDashboard.Board([.. stores.Select(s => new DashOffice(s.Environment.Name, s.Office, s.Archive))], DashScale.Week, 0, OfficeStore.Now);
        scene.Go(new OfficePlace(OfficePage.Dashboard));
        await Task.Delay(500);
        await Down();
        if (dash.Items.FirstOrDefault() is { } done)
        {
            check($"↓ on the dashboard takes the first card done ({done.Key.Number})", Shows(done.Key));
        }
        else
        {
            report.Add("  nothing done in the week of the dashboard: ↓ there not checked");
        }
    }

    /// While the name of a new deck is typed, N belongs to the name: the folder shows its verb with
    /// no key. With the keyboard out of the name the key is back (sandbox, 12.12).
    private static async Task NewDeckFolder(OfficeScene scene, IReadOnlyList<OfficeStore> stores, DependencyObject host, Action<string, bool> check)
    {
        scene.NewDeck(stores[0]);
        await Task.Delay(400);
        var panel = Tree.Walk(host).OfType<OfficeNewDeckPanel>().FirstOrDefault();
        check("the panel of a new deck opens", panel is not null);
        if (panel is null)
        {
            return;
        }

        string? KeyOfFolder() => Tree.Walk(panel).OfType<StackPanel>()
            .Where(row => row.Children.Count == 2 && row.Children[1] is TextBlock verb && verb.Text == Aiko.Core.Strings.OfficeNewDeckFolderPick)
            .Select(row => ((TextBlock)row.Children[0]).Text).FirstOrDefault();
        var name = Tree.Walk(panel).OfType<TextBox>().First();
        Keyboard.Focus(name);
        await Task.Delay(100);
        check($"no key at the folder while the name is typed (now «{KeyOfFolder()}»)", KeyOfFolder() == "");
        InputKeys.LeaveField(name);
        await Task.Delay(100);
        check($"N at the folder with the keyboard out of the name (now «{KeyOfFolder()}»)", KeyOfFolder() == "N");
        Keyboard.Focus(name);
    }

    /// The release of a card is three actions away (D-586): a click on it in the panel of the card
    /// selects it on the Plan in the month scale, Ctrl+Enter is its pair, and the Plan opens in that
    /// scale again after another screen.
    private static async Task ReleaseFromCard(OfficeScene scene, List<OfficeStore> stores, List<string> report, Action<string, bool> check)
    {
        var offices = stores.Select(store => new PlanOffice(store.Environment.Name, store.Office)).ToList();
        var month = OfficePlan.Board(offices, PlanScale.Month, OfficeStore.Today);
        var row = OfficePlan.Board(offices, PlanScale.Day, OfficeStore.Today).Rows.FirstOrDefault(r => r.Release is { } release && month.Find(release) is not null);
        if (row?.Release is not { } key)
        {
            report.Add("  no card of a planned release in the Plan: the way to a release not checked");
            return;
        }

        var name = scene.StoreOf(key.Environment).Office.FindRelease(key.Number)!.Name;
        OfficePlanView.TryPick = $"card:{row.Key.Environment}:{row.Key.Number}";
        scene.Go(new OfficePlace(OfficePage.Dashboard));
        scene.Go(new OfficePlace(OfficePage.Plan));
        await Task.Delay(400);
        OfficePlanView.TryPick = null;
        var link = Split(scene)?.Panel is { } panel ? Tree.Walk(panel).OfType<TextBlock>().FirstOrDefault(text => text.Text == name) : null;
        check($"the panel of the card names its release «{name}»", link is not null);
        if (link is null)
        {
            return;
        }

        // A click on the release opens it at once (D-596, AIKO-654): the Plan selects it in the month
        // scale with its page in the panel, so the release is one action from the card.
        link.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        await Task.Delay(400);
        var shows = Split(scene)?.Panel is OfficeReleasePage page && page.Shows(scene.StoreOf(key.Environment), key.Number);
        check($"a click on the release of the card selects it on the Plan (now {scene.Place.Page})", scene.Place.Page == OfficePage.Plan && shows);

        check("the release offers Ctrl+Enter to session", SessionPair(scene) is not null);

        // Enter opens the release whole in the main zone, Esc brings the Plan back (D-595).
        Keyboard.ClearFocus();
        Press(Key.Enter, Window.GetWindow(scene)!);
        await Task.Delay(400);
        check($"Enter opens the selected release whole (now {scene.Place.Page})", scene.Place.Page == OfficePage.Release);
        Keyboard.ClearFocus();
        Press(Key.Escape, Window.GetWindow(scene)!);
        await Task.Delay(400);
        check($"Esc goes back from the release whole (now {scene.Place.Page})", scene.Place.Page == OfficePage.Plan);

        scene.Go(new OfficePlace(OfficePage.Dashboard));
        await Task.Delay(300);
        scene.Go(new OfficePlace(OfficePage.Plan));
        await Task.Delay(400);
        check("the Plan opens again in the month scale", scene.PlanScale == PlanScale.Month);
        scene.PlanScale = PlanScale.Day;
    }

    /// The verbs of the pairs of the keys lines on the screen.
    private static List<string> PairVerbs(DependencyObject scene) =>
        [.. Tree.Walk(Root ?? scene).OfType<KeysLine>().SelectMany(line => Tree.Walk(line).OfType<StackPanel>())
            .Select(row => row.Children.OfType<TextBlock>().ToList()).Where(texts => texts.Count == 2).Select(texts => texts[1].Text)];

    /// The pair of Ctrl+Enter in the keys line of the screen, with its verb.
    private static (TextBlock Key, string Verb)? SessionPair(DependencyObject scene) =>
        Tree.Walk(Root ?? scene).OfType<KeysLine>().SelectMany(line => Tree.Walk(line).OfType<TextBlock>())
            .Where(text => text.Text == Aiko.Core.Series.InputMap.Key(Aiko.Core.Series.InputAction.ToSession))
            .Select(text => ((TextBlock Key, string Verb)?)(text, ((StackPanel)text.Parent).Children.OfType<TextBlock>().Last().Text))
            .FirstOrDefault();

    /// A click on a pair runs what its key runs.
    private static void Run((TextBlock Key, string Verb)? pair)
    {
        if (pair is { } found && Ancestors(found.Key).OfType<Border>().FirstOrDefault() is { } button)
        {
            button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        }
    }

    /// A press and a release of the left button over the element, as the mouse sends them.
    private static void Click(UIElement element)
    {
        element.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
        element.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        element.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
    }

    private static readonly List<string> Held = [];

    /// The key to the element that has the keyboard, the preview first, as a real press goes.
    /// A modifier the person at the computer holds now would turn Esc into another key: the press
    /// counts it, and the report says it.
    private static void Press(Key key, UIElement? nowhere = null)
    {
        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            Held.Add($"{key} with {Keyboard.Modifiers}");
        }

        if ((Keyboard.FocusedElement as UIElement ?? nowhere) is not UIElement target || PresentationSource.FromVisual(target) is not { } source)
        {
            return;
        }

        var preview = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(preview);
        if (!preview.Handled)
        {
            target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        }
    }

    /// The words of a text, with the runs it is made of.
    private static string Words(TextBlock text) =>
        text.Inlines.Count == 0 ? text.Text : string.Concat(text.Inlines.OfType<System.Windows.Documents.Run>().Select(run => run.Text));

    /// The parts of a popup by the logical tree: its visual tree is drawn only once it is shown.
    private static IEnumerable<DependencyObject> Logical(DependencyObject root)
    {
        yield return root;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            foreach (var part in Logical(child))
            {
                yield return part;
            }
        }
    }

    /// The window of the check: the scene with the column of decks and the keys line beside it.
    private static DependencyObject? Root { get; set; }

    private static StageSplit? Split(DependencyObject scene) => Tree.Walk(scene).OfType<StageSplit>().FirstOrDefault();

    private static IEnumerable<DependencyObject> Ancestors(DependencyObject child)
    {
        for (var at = System.Windows.Media.VisualTreeHelper.GetParent(child); at is not null; at = System.Windows.Media.VisualTreeHelper.GetParent(at))
        {
            yield return at;
        }
    }

    private static string Describe(IInputElement? element) => element switch
    {
        null => "nobody",
        FrameworkElement named => named.GetType().Name + (named.Name.Length > 0 ? "#" + named.Name : ""),
        _ => element.GetType().Name,
    };
}
