using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// The terminal window on made up sessions, drawn into a file for a look at it (/look). No program
/// runs and nothing is read or written: the list shows every state of a row, the first folder
/// with its buttons and the hover of "+", and the quick pick of a folder is drawn on its own.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class TerminalSnapshot
{
    /// --snapshot-terminal out.png [folders | loader | sessions | narrow | w720 |
    /// w480 | work-w480 | office | office-w720 | office-w480 | frame | settings | settings-personality |
    /// settings-terminal | settings-privacy | settings-general]. narrow is 600 wide, a part that ends in wN as
    /// wide as they say; office lights the section Today. The settings read the real settings of this
    /// computer, as the window does. office:<page>[:deck] with an Office folder after it, and the
    /// folder of a second environment, draws that screen of the Office in the whole window
    /// (OfficeWindow).
    public static void Write(string path, string? part, string[] rest)
    {
        if (part?.StartsWith("office:", StringComparison.Ordinal) == true)
        {
            if (OfficeWindow(part, rest) is { } office)
            {
                Snapshot.Write(office, path);
            }

            return;
        }

        // work:<card or r+release> <office folder>: the window with that card or release in the
        // panel at the right of the terminal (D-590).
        if (part?.StartsWith("work:", StringComparison.Ordinal) == true && rest.Length > 0)
        {
            Snapshot.Write(Work(part["work:".Length..], rest[0]), path);
            return;
        }

        if (part == "loader")
        {
            Snapshot.Write(new System.Windows.Controls.Border
            {
                Width = 480,
                Height = 240,
                Background = Tokens.Brush("Background"),
                Child = new TerminalLoader(),
            }, path);
            return;
        }

        if (part?.StartsWith("editor", StringComparison.Ordinal) == true)
        {
            Snapshot.Write(Editor(part), path);
            return;
        }

        if (part == "folders")
        {
            Snapshot.Write(Folders(), path);
            return;
        }

        if (part == "sessions")
        {
            if (Environment.GetEnvironmentVariable("AIKO_TRY_SESSIONS") == "lifted")
            {
                Snapshot.Write(Lifted(), path);
                return;
            }

            // AIKO_TRY_GLITCH=1 shows a glitch of each kind on the names at once (D-614).
            LimitGlitches.TryShow = Environment.GetEnvironmentVariable("AIKO_TRY_GLITCH") == "1";
            Snapshot.Write(Sessions(Environment.GetEnvironmentVariable("AIKO_TRY_SESSIONS") ?? "list"), path);
            return;
        }

        Snapshot.Write(Window(part), path);
    }

    /// The window of the snapshot with its made up sessions, not yet drawn. The idle check shows the
    /// same one on the screen.
    /// The window of the snapshot with a card, or with a release given as r12, in the panel of
    /// the work. Its links lead nowhere: a picture has nowhere to go.
    private static TerminalPanel Work(string what, string folder)
    {
        var panel = Window(null);
        var store = new OfficeStore(new AikoEnvironment("Aiko", ["snapshot-aiko"]) { OfficeFolder = folder }, System.Windows.Threading.Dispatcher.CurrentDispatcher);
        var work = new SessionWork(store, panel.WorkHolder, _ => null, panel.ShowWork, _ => { }, _ => { }, (_, _, _) => { });
        var release = what.StartsWith('r');
        var number = int.Parse(release ? what[1..] : what, System.Globalization.CultureInfo.InvariantCulture);
        panel.ShowWork(work.Page(release ? Aiko.Core.Office.WorkKind.Release : Aiko.Core.Office.WorkKind.Card, number, () => { }));
        return panel;
    }

    public static TerminalPanel Window(string? part)
    {
        // "w720", "office-w720", "frame-w1360": any width at the end of the part, as on the mockups.
        var sized = part is null ? null : System.Text.RegularExpressions.Regex.Match(part, @"(?:^|-)w(\d+)$");
        int? sizedWidth = sized is { Success: true } ? int.Parse(sized.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : null;
        var width = sizedWidth ?? (part?.StartsWith("narrow", StringComparison.Ordinal) == true ? 600 : 1000);
        // The rest of the part names the state, as it does without a width.
        part = sized is { Success: true, Index: > 0 } ? part![..sized.Index] : part;
        var panel = new TerminalPanel { Width = width, Height = 620 };
        var now = DateTimeOffset.Now;
        var seconds = now.ToUnixTimeSeconds();
        // "work-…": the second environment is the chosen one.
        var active = part?.StartsWith("work", StringComparison.Ordinal) == true ? "Work · Kodiaks" : "Aiko";
        // "frame-near": the chosen environment is at 91 %, near the end of its limit (D-537);
        // "frame-at<percent>", as frame-at55, puts it at that percent, for the steps of D-608.
        var near = part?.StartsWith("frame-near", StringComparison.Ordinal) == true;
        int? at = part is { } named && named.StartsWith("frame-at", StringComparison.Ordinal) && int.TryParse(named["frame-at".Length..], out var asked) ? asked : near ? 91 : null;
        var view = new TerminalView(
            [
                // Aiko is far from its limit and names none, unless "frame-near" puts its week at 91 %;
                // Work is near the end of its five hours (D-569).
                new TabView("Aiko", active == "Aiko", new SessionCounts(2, 0, 1, 0, null), at is { } percent ? new LimitBadge(LimitKind.SevenDay, percent, CardState.ToneFor(percent, DataFreshness.Live)) { ResetsAt = now.AddDays(2) } : new LimitBadge(LimitKind.FiveHour, 42, LimitTone.Normal)),
                new TabView("Work · Kodiaks", active != "Aiko", new SessionCounts(1, 1, 0, 1, null), new LimitBadge(LimitKind.FiveHour, 82, LimitTone.Caution) { ResetsAt = now.AddMinutes(70), Agent = part?.Contains("agents", StringComparison.Ordinal) == true ? "codex" : "" }),
            ],
            part?.StartsWith("office", StringComparison.Ordinal) == true ? OfficePage.Plan : null,
            [
                // "office": the Office folder first, with no session yet (D-496).
                .. part == "office" ? new[] { new RowGroup("C:\\Users\\me\\Aiko\\office-aiko", "office-aiko", []) } : [],
                new RowGroup("C:\\work\\aiko", "aiko",
                [
                    new SessionRow("a1", "Fix the scroll of the feed", RowState.Working, Strings.TerminalEventReading.Replace("{0}", "office.mjs"), seconds) { Agent = "claude" },
                    new SessionRow("a2", "Голос в редактор", RowState.Waiting, Strings.TerminalEventAsksPermission.Replace("{0}", "npm test"), seconds) { Agent = "claude" },
                    new SessionRow("a3", "Меню значка", RowState.Done, "", seconds) { Agent = "claude" },
                    new SessionRow("a4", "bash", RowState.Read, "", seconds) { Kind = SessionKind.Shell },
                ]),
                new RowGroup("C:\\games\\code-crawler", "code-crawler",
                [
                    new SessionRow("c1", "Weapon balance", RowState.Asleep, "", seconds - 90000) { Agent = "claude" },
                    new SessionRow("c2", "Installer build", RowState.Stopped, "", seconds) { Agent = "claude" },
                ]),
                // "list-long": the list scrolls, so a lit row meets the scroll bar.
                .. part == "list-long"
                    ? new[] { new RowGroup("C:\\work\\kodiaks", "kodiaks", [.. Enumerable.Range(1, 24).Select(n => new SessionRow($"k{n}", $"Reply about the workshop {n}", RowState.Read, "", seconds) { Agent = "claude" })]) }
                    : [],
            ],
            active,
            "a1",
            "Fix the scroll of the feed",
            MainView.Terminal,
            null,
            null,
            now);

        // "frame-release" and "frame-card": the session works on a release or on a lone card (D-497, D-498).
        var deck = new Aiko.Core.Office.OfficeDeck { Code = "AIKO", Name = "Aiko", Icon = "aiko", Color = "indigo" };
        view = part switch
        {
            "frame-release" or "frame-near-release" => view with { OfficeLine = new OfficeLineView(new Aiko.Core.Office.SessionLine("AIKO", 44, null, "Cards & Decks", 2, 5), deck) },
            // The pages in place of a terminal, with their pairs (D-609): Claude Code missing, a start
            // that failed, a folder gone, and the question before every session stops.
            // Two agents (D-648): the plus open into their names, and a session of the other one; the
            // review of the hooks asked, opened and put off (D-649).
            "frame-agents" or "frame-hooks" or "frame-hooks-opened" or "frame-hooks-later" => view with
            {
                Agents = [AgentCatalog.Claude, AgentCatalog.Find("codex")!],
                // The chosen session runs in Codex, as its row says.
                Program = AgentCatalog.Find("codex")!.Program,
                Groups = [.. view.Groups.Select((group, at) => at > 0 ? group : group with { Name = "inventory-service", Rows = [.. group.Rows.Select((row, n) => n is 0 or 2 ? row with { Agent = "codex" } : row).OrderBy(row => row.Agent.Length == 0 ? 2 : row.Agent == "codex" ? 1 : 0)] })],
            },
            "no-claude" => NotStarted(view) with { Problem = Aiko.Core.Terminal.StartProblem.NoClaude },
            "start-failed" => NotStarted(view) with { Problem = Aiko.Core.Terminal.StartProblem.Failed, ProblemCode = 2 },
            "folder-gone" => NotStarted(view) with { Problem = Aiko.Core.Terminal.StartProblem.FolderGone },
            "ask-quit" => view with { Ask = StopAsk(Aiko.Core.Terminal.StopReason.Quit) },
            // "frame-stopped": the program of the chosen session stopped; Enter starts it again.
            "frame-stopped" => view with { Stopped = true },
            "frame-card" => view with { OfficeLine = new OfficeLineView(new Aiko.Core.Office.SessionLine("AIKO", null, 380, "Не вставлять подсказки при тишине в диктовке", 0, 0), deck) },
            _ => view,
        };
        panel.Show(view);
        panel.ShowGroupHoverForSnapshot();
        if (part?.StartsWith("frame", StringComparison.Ordinal) == true)
        {
            Prepare(panel.Editor, shell: false);
            panel.ShowTerminalFramesForSnapshot(editor: part != "frame-stopped");
        }

        if (part?.StartsWith("frame-hooks", StringComparison.Ordinal) == true)
        {
            panel.ShowHooks("a1", part.EndsWith("opened", StringComparison.Ordinal) ? HooksAsk.Opened : part.EndsWith("later", StringComparison.Ordinal) ? HooksAsk.Later : HooksAsk.Asking, "Codex");
        }

        if (part?.StartsWith("settings", StringComparison.Ordinal) == true)
        {
            panel.ShowSettings(new SettingsPanel(part.Length > 9 ? part[9..] : null));
        }

        return panel;
    }

    /// The card of a dragged row alone: on the screen it flies in a popup of its own.
    private static System.Windows.FrameworkElement Lifted()
    {
        var holder = (System.Windows.Controls.Border)Lift(Sessions("list"))!;
        var card = holder.Child;
        holder.Child = null;
        return new System.Windows.Controls.Border { Padding = holder.Padding, Background = Tokens.Brush("Background"), Child = card };
    }

    private static System.Windows.FrameworkElement? Lift(TerminalPanel panel)
    {
        panel.Measure(new System.Windows.Size(1000, 620));
        panel.Arrange(new System.Windows.Rect(0, 0, 1000, 620));
        panel.UpdateLayout();
        return panel.DragForCheck.HoldForCheck("a2", new System.Windows.Vector(0, 48));
    }

    /// The sessions of an environment as the mockup «Сессии среды» draws them (D-557): sessions
    /// --snapshot-terminal out.png sessions, with the door AIKO_TRY_SESSIONS = list (the chosen
    /// session working, one waiting, one asleep), close (the waiting row asks «close?», its hold a
    /// third full), name (its name is a field), drag (a row held one place lower), lifted (the card of that row), fold (Ctrl+B folded the list), empty (an
    /// environment with folders and no open session) or low (Work at 91 %, orange, mock-lx2).
    /// The sessions are made up after the mockup; no terminal runs, so its frame is empty.
    public static TerminalPanel Sessions(string state)
    {
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        var now = DateTimeOffset.Now;
        var seconds = now.ToUnixTimeSeconds();
        var low = state == "low";
        var empty = state == "empty";
        var work = low || empty;
        TabView[] tabs =
        [
            new("Aiko", !work, SessionCounts.None, new LimitBadge(LimitKind.FiveHour, low ? 6 : 42, LimitTone.Normal)),
            new("Work", work, SessionCounts.None, new LimitBadge(LimitKind.FiveHour, low ? 91 : 82, low ? LimitTone.Critical : LimitTone.Caution) { ResetsAt = now.AddMinutes(70) }),
        ];

        static SessionRow Row(string id, string name, RowState rowState, long since, string line = "", string agent = "claude") =>
            new(id, name, rowState, line, since) { Since = since, Agent = agent, Kind = agent.Length == 0 ? SessionKind.Shell : SessionKind.Agent };

        RowGroup[] groups = empty
            ?
            [
                new(@"C:\Users\me\Aiko\office-kodiaks", "office-kodiaks", []),
                new(@"C:\work\kodiaks", "kodiaks", []),
                new(@"C:\work\gpa", "gpa", []),
            ]
            : low
            ?
            [
                new(@"C:\Users\me\Aiko\office-kodiaks", "office-kodiaks", [Row("w1", "Office Hub", RowState.Asleep, seconds - 20 * 3600)]),
                new(@"C:\work\kodiaks", "kodiaks", [Row("w2", "Clocks", RowState.Waiting, seconds - 4 * 60)]),
                new(@"C:\work\gpa", "gpa", [Row("w3", "GPA", RowState.Working, seconds - 12 * 60)]),
            ]
            :
            [
                new(@"C:\work\aiko", "aiko", [Row("a1", "Aiko Updates", RowState.Working, seconds - 600, Strings.TerminalEventRunning.Replace("{0}", "dotnet test tests/Aiko.App.Tests")), Row("a4", "Weapon balance", RowState.Waiting, seconds - 120, Strings.TerminalEventAsksPermission.Replace("{0}", "git push"), "codex"), Row("a5", "Git Bash 1", RowState.Read, 0, agent: "")]),
                new(@"C:\Users\me\Aiko\office-aiko", "office-aiko",
                [
                    Row("a2", "diary-table-gallery-style", RowState.Done, seconds - 4 * 3600 - 60),
                    Row("a3", "Personal Office", RowState.Asleep, seconds - 10 * 3600 - 60),
                ]),
            ];

        var chosen = empty ? null : low ? "w2" : state is "close" or "name" ? "a2" : "a1";
        var name = groups.SelectMany(group => group.Rows).FirstOrDefault(row => row.Id == chosen)?.Name;
        var deck = new Aiko.Core.Office.OfficeDeck { Code = "AIKO", Name = "Aiko", Icon = "aiko", Color = "indigo" };
        var line = low ? new Aiko.Core.Office.SessionLine("KOD", 7, null, "Tutor Mirror", 2, 5)
            : chosen == "a1" ? new Aiko.Core.Office.SessionLine("AIKO", 44, null, "Cards & Decks", 13, 28)
            : null;
        var view = new TerminalView(tabs, null, groups, work ? "Work" : "Aiko", chosen, name,
            empty ? MainView.NoSessions : MainView.Terminal, null, null, now)
        {
            ListFolded = state == "fold",
            OfficeLine = line is null ? null : new OfficeLineView(line, deck),
        };

        panel.Show(view);
        if (!empty)
        {
            Prepare(panel.Editor, shell: false);
            panel.ShowTerminalFramesForSnapshot(editor: false);
        }

        switch (state)
        {
            case "close":
                panel.AskCloseForSnapshot(0.35);
                break;
            case "drag":
                // The first row of the Office held under the second one, which has given way.
                Lift(panel);
                break;
            case "name":
                panel.StartRename();
                break;
            case "guard":
                // A push that waits for the owner for four minutes (D-594).
                var asked = DateTimeOffset.Now.AddMinutes(-4).ToUnixTimeMilliseconds();
                panel.ShowGuardForSnapshot(
                    new Aiko.Core.Guard.GuardAsk("g1", Aiko.Core.Guard.GuardKind.Push, "git push origin main", "C:/work/aiko", asked),
                    Aiko.Core.Guard.GuardWords.Where("Aiko", "C:/work/aiko", "main"));
                break;
        }

        return panel;
    }

    /// A screen of the Office drawn from real Office folders inside the whole window, title bar
    /// included, so a screen can be laid beside its mockup: office:Plan, office:Deck:AIKO,
    /// office:Search. The tabs are Aiko at 42 % and Work at 82 %, as on the mockups, with no
    /// sessions. 1000 by 620 as the mockups; AIKO_TRY_WIDTH and AIKO_TRY_HEIGHT change it. The
    /// doors of --snapshot-office work here too (OfficeSnapshot.OpenDoors).
    public static TerminalPanel? OfficeWindow(string part, string[] folders)
    {
        var bits = part.Split(':');
        if (bits.Length < 2 || !Enum.TryParse<OfficePage>(bits[1], ignoreCase: true, out var page) || folders.Length == 0)
        {
            Log.Write("--snapshot-terminal: out.png office:<Plan | Decks | Deck | Dashboard | Search>[:deck] <office folder> [other office folder]");
            return null;
        }

        static double Size(string name, double fallback) =>
            double.TryParse(Environment.GetEnvironmentVariable(name), out var size) ? size : fallback;

        // The screens read their pictures by pack addresses, which need the application.
        if (System.Windows.Application.Current is null)
        {
            _ = AppLook.Install(new System.Windows.Application());
        }

        OfficeSnapshot.OpenDoors();
        var scene = OfficeSnapshot.Scene(folders[0], folders.Length > 1 ? folders[1] : null, page, bits.Length > 2 ? bits[2] : null, DashboardLive());
        var panel = new TerminalPanel { Width = Size("AIKO_TRY_WIDTH", 1000), Height = Size("AIKO_TRY_HEIGHT", 620) };
        TabView[] tabs =
        [
            new("Aiko", true, SessionCounts.None, new LimitBadge(LimitKind.FiveHour, 42, LimitTone.Normal)),
            new("Work", false, SessionCounts.None, new LimitBadge(LimitKind.SevenDay, 82, LimitTone.Caution) { ResetsAt = DateTimeOffset.Now.AddDays(3) }),
        ];
        panel.Show(new TerminalView(tabs, page, [], "Aiko", null, null, MainView.NoSessions, null, null, DateTimeOffset.Now));
        panel.ShowOffice(scene);

        // AIKO_TRY_NEW_DECK=1 opens the panel of a new deck, as the plus of an environment does.
        if (Environment.GetEnvironmentVariable("AIKO_TRY_NEW_DECK") == "1")
        {
            scene.NewDeck(scene.Stores[0]);
        }

        return panel;
    }

    /// The limits behind the chips of the Office picture, Aiko at 42 % and Work at 82 % as the chips
    /// say, the one of Work from Codex, for the column of decks and the spend of the dashboard.
    private static OfficeLive DashboardLive()
    {
        var now = DateTimeOffset.Now;
        LimitSnapshot Limits(string name, int percent, TimeSpan left) =>
            new(name, LimitSource.StatusLine, now, [new LimitWindow(LimitKind.FiveHour, percent, now + left), new LimitWindow(LimitKind.SevenDay, 20, now.AddDays(4))]);
        var limits = new Dictionary<string, LimitSnapshot>
        {
            ["Aiko"] = Limits("Aiko", 42, TimeSpan.FromMinutes(143.5)),
            ["Work"] = Limits("Work", 82, TimeSpan.FromMinutes(70.5)),
        };
        // An Office of one folder takes the name of its folder: an environment with no numbers.
        return new OfficeLive(name => !limits.TryGetValue(name, out var limit) ? []
            : name == "Work" ? [new AgentLimit(AgentCatalog.ClaudeId, Limits(name, 31, TimeSpan.FromMinutes(130))), new AgentLimit("codex", limit)]
            : [new AgentLimit(AgentCatalog.ClaudeId, limit)], () => new SessionCounts(1, 1, 0, 0, "a2"));
    }

    private static void Prepare(TerminalEditor editor, bool shell)
    {
        editor.Show(new EditorSession("s1", shell ? SessionKind.Shell : SessionKind.Agent, "C:\\work", '/', "C:\\work\\pictures"));
        editor.ShowVoice(new VoiceLine(VoiceWord.None, null, null, false, VoiceButton.Idle, false), VoiceNotice.None);
    }

    /// editor (empty), editor-text, editor-compose, editor-shell, editor-voice.
    private static System.Windows.FrameworkElement Editor(string part)
    {
        var editor = new TerminalEditor { Width = 760 };
        var shell = part == "editor-shell";
        Prepare(editor, shell);
        switch (part)
        {
            case "editor-text":
                editor.TypedForSnapshot("Сначала проверь, что Esc в пустом редакторе доходит до карточки.\nПотом прогони тесты.", 1);
                break;
            case "editor-compose":
                editor.Compose();
                editor.TypedForSnapshot("Сначала проверь, что Esc в пустом редакторе доходит до карточки.\nПотом прогони тесты.", 1);
                break;
            case "editor-shell":
                editor.TypedForSnapshot("git log --oneline -5", 0);
                break;
            case "editor-voice":
                editor.TypedForSnapshot("Добавь тест, что Esc в пустом редакторе", 0);
                editor.ShowVoice(new VoiceLine(VoiceWord.Listening, "0:04", VoiceEngine.Local, true, VoiceButton.Recording, true), VoiceNotice.None);
                foreach (var level in new[] { 0.2, 0.6, 0.9, 0.4, 0.7, 0.3, 0.8, 0.5, 0.95, 0.35, 0.6, 0.25, 0.7, 0.45 })
                {
                    editor.PushLevel(level);
                }

                break;
        }

        return new System.Windows.Controls.Border
        {
            Background = Tokens.Brush("Background"),
            Child = editor,
        };
    }

    /// The row of the open session, as the host gives it when its program did not start.
    private static TerminalView NotStarted(TerminalView view)
    {
        var problem = Aiko.Core.Terminal.LiveTerminal.NotStarted;
        return view with
        {
            Groups = [.. view.Groups.Select(group => group with
            {
                Rows = [.. group.Rows.Select(row => row.Id == view.SessionId ? row with { State = Aiko.Core.Terminal.RowState.Stopped, Line = problem.Line } : row)],
            })],
        };
    }

    private static AskView StopAsk(Aiko.Core.Terminal.StopReason reason) =>
        Aiko.Core.Terminal.StopQuestion.For(reason) is var question ? new AskView(question.Title, question.Body, question.Stop, question.Keep) : null!;

    /// The quick pick of a folder for a new session (D-350), on made up folders.
    private static PaletteView Folders() =>
        new(Strings.TerminalPickFolderHint, Strings.TerminalPickFolderKeys, _ =>
        [
            new PaletteGroup("",
            [
                new PaletteRow("1", [new("aiko", false)], "personal projects", []),
                new PaletteRow("2", [new("code-crawler", false)], "games", []),
                new PaletteRow("3", [new("clocks", false)], "kodiaks", []),
            ]),
            new PaletteGroup("", [new PaletteRow("0", [new(Strings.TerminalPickOtherFolder, false)], "", [], Quiet: true)]),
        ]);
}
