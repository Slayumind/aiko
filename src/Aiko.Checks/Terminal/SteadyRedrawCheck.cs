using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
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

        var application = Tips.Install(new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown });
        application.Startup += async (_, _) =>
        {
            var (panel, window) = TerminalTitleTabsCheck.Open(null);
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

            // The Office, on a copy: a file saved with the same text and a click on the section
            // already open leave the screen as it is; a new card draws it.
            if (officeFolder is not null)
            {
                var copy = Path.Combine(Path.GetTempPath(), "aiko-steady-office");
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
                store.Change(o => OfficeCards.Add(o, null, "Steady check", OfficeStore.Now, OfficeActor.Owner, status: CardStatus.Todo));
                await Task.Delay(800);
                made = Elements(scene).Except(before, ReferenceEqualityComparer.Instance).ToList();
                Check("a new card draws the screen again", made.Count > 0);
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
