using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.Checks;

/// --try-steady: the guard of the one rule of redraws (DrawGate, D-566). The window is drawn again
/// with the same view, and with the same view a few seconds later, as every line of a status does:
/// not one element may be made anew, or the hover and an open tip under the mouse blink. A part of
/// the window that rebuilds itself without need fails here. A real change still draws.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class SteadyRedrawCheck
{
    public static int Run(string reportPath, string? officeFolder)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok)
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}");
        }

        // The mouse rests on a division: its tip opens, for the done cards as for the spend. A tip set
        // on the bar as the mouse moved never showed (AIKO-690).
        async Task TipsOf(string chart, List<FlatBar> bars)
        {
            var named = bars.Where(bar => bar.DivisionAt(Middle(bar))?.Tip is not null).ToList();
            var tips = 0;
            foreach (var bar in named)
            {
                bar.Point(Middle(bar));
                await Task.Delay(1200);
                tips += bar.TipForCheck is null ? 0 : 1;
                bar.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = System.Windows.Input.Mouse.MouseLeaveEvent });
                Check($"the tip of {chart} goes with the mouse", bar.TipForCheck is null);
            }

            Check($"a division of {chart} under the mouse says what it is ({tips} of {named.Count})", named.Count > 0 && tips == named.Count);
        }

        var application = AppLook.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += async (_, _) =>
        {
            var (panel, window) = TerminalColumnCheck.Open(null);
            await Task.Delay(500);
            var view = panel.ShownView!;

            var before = Elements(panel);
            panel.Show(view);
            await Task.Delay(200);
            var made = Elements(panel).Except(before, ReferenceEqualityComparer.Instance).ToList();
            Check($"the same view makes no element anew ({made.Count}: {Names(made)})", made.Count == 0);

            before = Elements(panel);
            panel.Show(view with { Now = view.Now.AddSeconds(5) });
            await Task.Delay(200);
            made = Elements(panel).Except(before, ReferenceEqualityComparer.Instance).ToList();
            Check($"five seconds later with nothing else changed, no element is made anew ({made.Count}: {Names(made)})", made.Count == 0);

            before = Elements(panel);
            panel.Show(view with { Tabs = [.. view.Tabs.Select(tab => tab with { Limit = tab.Limit is { } limit ? limit with { Percent = limit.Percent + 1 } : null })] });
            await Task.Delay(200);
            made = Elements(panel).Except(before, ReferenceEqualityComparer.Instance).ToList();
            Check("a new limit draws the title bar again", made.Count > 0);

            window.Close();

            // A fading picture is the screen one to one (D-572): a short text in a wide area stays as
            // it is, not stretched over the whole picture.
            var host = new Grid { Width = 300, Height = 200, Background = System.Windows.Media.Brushes.Black };
            var area = new Border { Width = 300, Height = 200, Background = System.Windows.Media.Brushes.Black, Child = new TextBlock { Text = "ab", Foreground = System.Windows.Media.Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top } };
            host.Children.Add(area);
            var fade = new Crossfade(host);
            var shot = new Window { Left = -10000, Top = -10000, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = host };
            shot.Show();
            await Task.Delay(300);
            fade.Keep(area);
            var ghost = Tree.Walk(host).OfType<System.Windows.Controls.Image>().FirstOrDefault()?.Source as System.Windows.Media.Imaging.BitmapSource;
            var truth = new System.Windows.Media.Imaging.RenderTargetBitmap(ghost?.PixelWidth ?? 1, ghost?.PixelHeight ?? 1, ghost?.DpiX ?? 96, ghost?.DpiY ?? 96, System.Windows.Media.PixelFormats.Pbgra32);
            truth.Render(area);
            var differ = ghost is null ? -1 : Differ(ghost, truth);
            Check($"the picture of a fade is the area one to one ({differ} pixels differ)", differ == 0);
            shot.Close();

            // The Office, on a copy: a file saved with the same text and a click on the section
            // already open leave the screen as it is; a new card draws it.
            if (officeFolder is not null)
            {
                var copy = CheckFolder.Fresh("steady-office");
                if (Directory.Exists(copy))
                {
                    Directory.Delete(copy, recursive: true);
                }

                Directory.CreateDirectory(copy);
                foreach (var file in Directory.GetFiles(officeFolder, "*.json"))
                {
                    File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
                }

                var store = new OfficeStore(new AikoEnvironment("Steady", ["steady"]) { OfficeFolder = copy }, Dispatcher.CurrentDispatcher);
                var scene = new OfficeScene(store, new OfficePlace(OfficePage.Plan));
                var office = new Window { Left = -10000, Top = -10000, Width = 1100, Height = 700, ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = scene };
                office.Show();
                await Task.Delay(800);

                before = Elements(scene);
                var path = Path.Combine(copy, OfficeFile.OfficeName);
                File.WriteAllText(path, File.ReadAllText(path));
                await Task.Delay(800);
                made = Elements(scene).Except(before, ReferenceEqualityComparer.Instance).ToList();
                Check($"the Office saved with the same text draws nothing anew ({made.Count}: {Names(made)})", made.Count == 0);

                before = Elements(scene);
                scene.Go(new OfficePlace(OfficePage.Plan));
                await Task.Delay(300);
                made = Elements(scene).Except(before, ReferenceEqualityComparer.Instance).ToList();
                Check($"a click on the section already open draws nothing anew ({made.Count}: {Names(made)})", made.Count == 0);

                before = Elements(scene);
                store.Change(o => OfficeCards.Add(o, null, "Steady check", OfficeStore.Now, OfficeActor.Owner, when: Horizon.Today));
                await Task.Delay(800);
                made = Elements(scene).Except(before, ReferenceEqualityComparer.Instance).ToList();
                Check("a new card draws the screen again", made.Count > 0);

                // The light of a deck on the dashboard fades a layer: no bar is drawn again on the
                // frames of the fade, only once when another deck comes into the light (D-595).
                scene.Go(new OfficePlace(OfficePage.Dashboard));
                await Task.Delay(800);
                var bars = Tree.Walk(scene).OfType<FlatBar>().ToList();

                var deck = store.Office.Decks.FirstOrDefault();
                if (deck is not null && bars.Count > 0)
                {
                    var drawn = bars.Sum(bar => bar.DrawnForCheck);
                    scene.LightForCheck(new DeckId(store.Environment.Name, deck.Code));
                    await Task.Delay(500);
                    var first = bars.Sum(bar => bar.DrawnForCheck) - drawn;
                    Check($"the light of a deck draws each bar at most once ({first} drawings for {bars.Count} bars)", first <= bars.Count);
                    drawn = bars.Sum(bar => bar.DrawnForCheck);
                    scene.LightForCheck(null);
                    await Task.Delay(500);
                    Check($"the light going away draws no bar again ({bars.Sum(bar => bar.DrawnForCheck) - drawn})", bars.Sum(bar => bar.DrawnForCheck) == drawn);
                }

                async Task<List<FlatBar>> DashboardAnew()
                {
                    scene.Go(new OfficePlace(OfficePage.Plan));
                    scene.Go(new OfficePlace(OfficePage.Dashboard));
                    await Task.Delay(800);
                    return Tree.Walk(scene).OfType<FlatBar>().ToList();
                }

                // The week before this one: on a Monday the new week has no done card yet.
                OfficeDashboardView.TryBack = 1;
                await TipsOf("the done cards", await DashboardAnew());
                OfficeDashboardView.TryBack = 0;
                OfficeDashboardView.TrySpend = true;
                await TipsOf("the spend", await DashboardAnew());
                OfficeDashboardView.TrySpend = false;

                // The light is one rule on every screen (Spotlight, D-595): only the opacity of a
                // veil moves, so a fade there and back lays nothing out and draws no bar again, on
                // the Plan as on the dashboard. The time of a frame is not measured here: a window
                // off the screen ticks at its own pace and the processor time is noise.
                foreach (var page in new[] { OfficePage.Plan, OfficePage.Dashboard })
                {
                    scene.Go(new OfficePlace(page));
                    await Task.Delay(800);
                    var (layouts, drawings) = await Fades(scene, new DeckId(store.Environment.Name, store.Office.Decks[0].Code));
                    Check($"the light on {page} fades a veil only ({layouts} layouts, {drawings} bars drawn after the first light)", layouts == 0 && drawings == 0);
                }

                // Every screen of the Office at rest: the same file saved again makes nothing anew,
                // and three seconds with no change lay nothing out. Only the Plan was checked once,
                // so a screen that drew itself at rest would have gone unseen.
                var firstDeck = store.Office.Decks[0].Code;
                var release = store.Office.Releases.FirstOrDefault(r => r.Deck == firstDeck)?.Number;
                var places = new List<OfficePlace>
                {
                    new(OfficePage.Plan),
                    new(OfficePage.Dashboard),
                    new(OfficePage.Deck, Deck: firstDeck, Environment: store.Environment.Name),
                    new(OfficePage.Search),
                };
                if (release is { } number)
                {
                    places.Add(new(OfficePage.Release, Deck: firstDeck, Release: number, Environment: store.Environment.Name));
                }

                foreach (var place in places)
                {
                    scene.Go(place);
                    await Task.Delay(800);
                    before = Elements(scene);
                    File.WriteAllText(path, File.ReadAllText(path));
                    await Task.Delay(800);
                    made = Elements(scene).Except(before, ReferenceEqualityComparer.Instance).ToList();
                    Check($"{place.Page}: the Office saved with the same text draws nothing anew ({made.Count}: {Names(made)})", made.Count == 0);

                    var layouts = 0;
                    void Count(object? sender, EventArgs e) => layouts++;
                    scene.LayoutUpdated += Count;
                    await Task.Delay(3000);
                    scene.LayoutUpdated -= Count;
                    Check($"{place.Page}: three seconds at rest lay nothing out ({layouts})", layouts == 0);
                }

                office.Close();
                store.Dispose();
                Directory.Delete(copy, recursive: true);
            }

            File.WriteAllLines(reportPath, report);
            application.Shutdown();
        };
        application.Run();
        return failed ? 1 : 0;
    }

    private static Point Middle(FlatBar bar) => new(bar.ActualWidth / 2, bar.ActualHeight - 2);

    /// The light of a deck there and back three times, after a first light that may cut the veils
    /// of the bars once: how many layouts the scene had and how many times a bar was drawn.
    private static async Task<(int Layouts, int Drawings)> Fades(OfficeScene scene, DeckId deck)
    {
        scene.LightForCheck(deck);
        await Task.Delay(400);
        scene.LightForCheck(null);
        await Task.Delay(400);
        var bars = Tree.Walk(scene).OfType<FlatBar>().ToList();
        var drawn = bars.Sum(bar => bar.DrawnForCheck);
        var layouts = 0;
        void Laid(object? sender, EventArgs e) => layouts++;
        scene.LayoutUpdated += Laid;
        for (var round = 0; round < 3; round++)
        {
            scene.LightForCheck(deck);
            await Task.Delay(400);
            scene.LightForCheck(null);
            await Task.Delay(400);
        }

        scene.LayoutUpdated -= Laid;
        return (layouts, bars.Sum(bar => bar.DrawnForCheck) - drawn);
    }

    /// How many pixels of two pictures of one size differ.
    private static int Differ(System.Windows.Media.Imaging.BitmapSource a, System.Windows.Media.Imaging.BitmapSource b)
    {
        if (a.PixelWidth != b.PixelWidth || a.PixelHeight != b.PixelHeight)
        {
            return int.MaxValue;
        }

        var stride = a.PixelWidth * 4;
        var one = new byte[stride * a.PixelHeight];
        var two = new byte[stride * b.PixelHeight];
        a.CopyPixels(one, stride, 0);
        b.CopyPixels(two, stride, 0);
        var count = 0;
        for (var at = 0; at < one.Length; at += 4)
        {
            count += one[at] != two[at] || one[at + 1] != two[at + 1] || one[at + 2] != two[at + 2] ? 1 : 0;
        }

        return count;
    }

    private static List<object> Elements(DependencyObject root) => [.. Tree.Walk(root).Cast<object>()];

    /// The kinds of the elements made anew and where the first one stands, to find the part.
    private static string Names(IEnumerable<object> made)
    {
        var list = made.ToList();
        var kinds = string.Join(", ", list.Select(element => element.GetType().Name).Distinct().Take(6));
        if (list.FirstOrDefault() is not DependencyObject first)
        {
            return kinds;
        }

        var chain = new List<string>();
        for (var at = first; at is not null && chain.Count < 12; at = System.Windows.Media.VisualTreeHelper.GetParent(at))
        {
            chain.Add(at.GetType().Name + (at is FrameworkElement { Name.Length: > 0 } named ? "#" + named.Name : ""));
        }

        return kinds + "; under " + string.Join(" < ", chain);
    }
}
