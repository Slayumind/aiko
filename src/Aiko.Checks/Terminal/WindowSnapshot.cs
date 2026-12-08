using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// The window from two branches in the states of its mockup (D-595), to lay beside the snapshot of
/// the same state of the artifact: --snapshot-window out.png <state> <office folder> <other office
/// folder>. The states are the buttons over the mockup: ss, ss-wait, ss-open, ss-many, ss-many-open,
/// ss-empty, ss-panel, ss-90, ss-fold, of-plan, of-plan-hov, of-dash, of-dash-hov, of-spend,
/// of-spend-hov, of-deck, of-deck-month, of-deck-month-rel, of-deck-card, of-deck-rel, of-plan-card,
/// of-plan-rel, of-rel-open, of-wait, of-many. The agents are made up after the mockup; the Office
/// is read from the folders given and nothing is written. The environments are Personal and
/// Kodiaks, as on the mockup. AIKO_TRY_LANGUAGE draws it in another language.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class WindowSnapshot
{
    private const string Personal = "Personal";
    private const string Kodiaks = "Kodiaks";

    public static void Write(string path, string state, string[] folders)
    {
        if (System.Windows.Application.Current is null)
        {
            _ = Tips.Install(new System.Windows.Application());
        }

        Snapshot.Write(Build(state, folders), path);
    }

    private static TerminalPanel Build(string state, string[] folders)
    {
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        var now = DateTimeOffset.Now;
        var seconds = now.ToUnixTimeSeconds();
        var many = state is "ss-many" or "ss-many-open" or "of-many";
        var waits = state is "ss-wait" or "ss-open" or "of-wait";
        var kodiaksChosen = state is "ss-open" or "ss-empty" or "ss-many-open";

        SessionRow Row(string id, string name, RowState rowState, int minutes) =>
            new(id, name, rowState, "", seconds - (minutes * 60)) { Since = seconds - (minutes * 60) };

        RowGroup[] personal =
        [
            new(@"C:\Users\me\Aiko\office-aiko", "office-aiko",
            [
                Row("p1", "Personal Office", RowState.Asleep, 9 * 60),
                Row("p2", "Cleaning", RowState.Asleep, 8 * 60),
                Row("p3", "Market Snapshot", RowState.Read, 0),
            ]),
            new(@"C:\work\aiko", "aiko",
            [
                Row("p4", "Aiko Updates", RowState.Working, 0),
                Row("p5", "aiko 1", RowState.Read, 0),
            ]),
            new(@"C:\work\personal projects", "personal projects", []),
        ];
        RowGroup[] kodiaks = many
            ?
            [
                new(@"C:\Users\me\Aiko\office-kodiaks", "office-kodiaks", [Row("k1", "Office", RowState.Done, 5), Row("k2", "Clocks: Docker", RowState.Working, 0)]),
                new(@"C:\work\kodiaks", "kodiaks", [Row("k3", "План месяца", RowState.Waiting, 8), Row("k4", "Сайт: ревью PR", RowState.Done, 1), Row("k5", "Поход: снаряжение", RowState.Done, 20)]),
                new(@"C:\work\gpa", "gpa", [Row("k6", "Движок поиска", RowState.Stopped, 12), Row("k7", "Список идей", RowState.Waiting, 3)]),
            ]
            :
            [
                new(@"C:\Users\me\Aiko\office-kodiaks", "office-kodiaks", []),
                new(@"C:\work\kodiaks", "kodiaks", []),
                new(@"C:\work\gpa", "gpa", waits ? [Row("k6", "Движок поиска", RowState.Waiting, 2)] : []),
            ];

        var kodiaksCounts = many ? new SessionCounts(1, 2, 3, 1, null) : waits ? new SessionCounts(0, 1, 0, 0, "k6") : SessionCounts.None;
        TabView[] tabs =
        [
            new(Personal, !kodiaksChosen, new SessionCounts(1, 0, 0, 0, null), new LimitBadge(LimitKind.FiveHour, state == "ss-90" ? 91 : 42, state == "ss-90" ? LimitTone.Critical : LimitTone.Normal)),
            new(Kodiaks, kodiaksChosen, kodiaksCounts, new LimitBadge(LimitKind.SevenDay, 82, LimitTone.Caution) { ResetsAt = now.AddDays(3) }),
        ];

        var aikoDeck = new OfficeDeck { Code = "AIKO", Name = "Aiko", Icon = "aiko", Color = "indigo" };
        var gpaDeck = new OfficeDeck { Code = "GPA", Name = "Garden Planner App", Icon = "search", Color = "orchid" };
        var chosen = kodiaksChosen ? (state == "ss-empty" ? null : "k6") : "p5";
        var name = chosen is null ? null : (kodiaksChosen ? kodiaks : personal).SelectMany(group => group.Rows).First(row => row.Id == chosen).Name;
        var line = kodiaksChosen
            ? new OfficeLineView(new SessionLine("GPA", 7, null, "Engine & Search", 0, 7), gpaDeck)
            : new OfficeLineView(new SessionLine("AIKO", 44, null, "Harness for two", 14, 28), aikoDeck);

        if (state.StartsWith("of-", StringComparison.Ordinal))
        {
            return Office(panel, state, folders, tabs, personal, now);
        }

        var view = new TerminalView(tabs, null, kodiaksChosen ? kodiaks : personal, kodiaksChosen ? Kodiaks : Personal, chosen, name,
            state == "ss-empty" ? MainView.NoSessions : MainView.Terminal, null, null, now)
        {
            ListFolded = state == "ss-fold",
            Persona = true,
            OfficeLine = chosen is null ? null : line,
        };
        panel.Show(view);
        if (state != "ss-empty")
        {
            panel.ShowTerminalFramesForSnapshot(editor: false);
        }

        if (state == "ss-panel" && folders.Length > 0)
        {
            var store = new OfficeStore(new AikoEnvironment(Personal, ["snapshot"]) { OfficeFolder = folders[0] }, System.Windows.Threading.Dispatcher.CurrentDispatcher);
            var work = new SessionWork(store, panel.WorkHolder, _ => null, panel.ShowWork, _ => { }, _ => { }, (_, _, _) => { });
            panel.ShowWork(work.Page(WorkKind.Release, 44, () => { }));
        }

        return panel;
    }

    /// A state of the Office: its screen, what is selected on it and the deck under the pointer.
    private static TerminalPanel Office(TerminalPanel panel, string state, string[] folders, TabView[] tabs, RowGroup[] groups, DateTimeOffset now)
    {
        OfficeSnapshot.OpenDoors();
        var (page, deck) = state switch
        {
            "of-dash" or "of-dash-hov" or "of-spend" or "of-spend-hov" => (OfficePage.Dashboard, (string?)null),
            "of-deck" or "of-deck-month" or "of-deck-month-rel" or "of-deck-card" or "of-deck-rel" => (OfficePage.Deck, "AIKO"),
            "of-rel-open" => (OfficePage.Release, null),
            _ => (OfficePage.Plan, null),
        };
        OfficePlanView.TryScale = state == "of-plan-rel" ? PlanScale.Month : PlanScale.Day;
        OfficePlanView.TryPick = state switch
        {
            "of-plan-card" => "card:" + Personal + ":592",
            "of-plan-rel" => "release:" + Personal + ":44",
            _ => null,
        };
        OfficeDashboardView.TrySpend = state.StartsWith("of-spend", StringComparison.Ordinal);
        OfficeDeckView.TryScale = state.StartsWith("of-deck-month", StringComparison.Ordinal) ? DeckScale.Month : DeckScale.Day;
        OfficeDeckView.TryPick = state switch
        {
            "of-deck-card" => "card:600",
            "of-deck-rel" or "of-deck-month-rel" => "release:44",
            _ => null,
        };

        var scene = OfficeSnapshot.Scene(folders[0], folders.Length > 1 ? folders[1] : null, page == OfficePage.Release ? OfficePage.Plan : page, deck, null, (Personal, Kodiaks));
        if (page == OfficePage.Release)
        {
            scene.OpenWhole(scene.Stores[0], 44);
        }

        panel.Show(new TerminalView(tabs, page, groups, Personal, null, null, MainView.NoSessions, null, null, now)
        {
            Persona = true,
            OfficeLens = scene.Lens,
        });
        panel.ShowOffice(scene);
        panel.Measure(new System.Windows.Size(panel.Width, panel.Height));
        panel.Arrange(new System.Windows.Rect(0, 0, panel.Width, panel.Height));
        panel.UpdateLayout();
        var lit = state switch
        {
            "of-plan-hov" or "of-spend-hov" => new DeckId(Personal, "AIKO"),
            "of-dash-hov" => new DeckId(Kodiaks, "SP"),
            _ => null,
        };
        if (lit is not null)
        {
            scene.LightForCheck(lit);
        }

        return panel;
    }
}
