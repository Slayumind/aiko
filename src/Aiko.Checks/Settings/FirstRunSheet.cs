using System.IO;
using System.Windows;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;

namespace Aiko.Checks;

/// --try-first-run-sheet: every step of the first run in both languages, a picture in a wide window and one in a narrow window. It runs in
/// the made up home of the checks, not in a copy of the person's files as a snapshot does, so no real
/// account and no real folder is in a picture.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class FirstRunSheet
{
    private static readonly ChecklistAnswers Answered = new()
    {
        SecondSkipped = true,
        Access = true,
        Commands = false,
        FoldersVisited = true,
        Persona = true,
        Office = true,
        Stats = false,
        AccountsSeen = true,
        PlaceSeen = true,
    };

    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder);

        // The focus of the keyboard is a resource of the application.
        _ = AppLook.Install(new Application());
        Motion.TurnOff();

        // A new computer: nothing is set up yet, and the accounts of the made up home stay to be found.
        SettingsStore.SaveEnvironments(new EnvironmentSettings([]));
        var first = Path.Combine(ThisComputer.Home, ClaudeConfigFolder.DefaultFolderName);
        var second = first + "-work";
        var project = Path.Combine(ThisComputer.Home, "projects", "app");
        var two = Answered with { SecondSkipped = false, SecondFolder = second, SecondName = "Work" };

        foreach (var (language, code) in new[] { (StringLanguage.Russian, "ru"), (StringLanguage.English, "en") })
        {
            Strings.Language = language;
            void Draw(string name, ChecklistAnswers? answers, ChecklistItem? open)
            {
                var given = answers is null ? null : answers with { Opened = open };
                Step(Path.Combine(folder, $"{code}-{name}.png"), given, open, 1000, 640);
                Step(Path.Combine(folder, $"{code}-narrow-{name}.png"), given, open, 640, 480);
            }

            ClaudeLauncher.Missing = true;
            Draw("01-no-claude", null, ChecklistItem.Install);
            ClaudeLauncher.Missing = false;
            Draw("02-claude", null, ChecklistItem.Install);

            var credentials = ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, first);
            File.Delete(credentials);
            Draw("03-signed-out", null, ChecklistItem.FirstAccount);
            File.WriteAllText(credentials, "{}");
            foreach (var stage in new[] { AccountStage.NotConnected, AccountStage.Waiting, AccountStage.Connected, AccountStage.NotInstalled, AccountStage.NotFinished })
            {
                SettingsScene.AgentStage = stage;
                Draw($"04-signed-in-{stage}", null, ChecklistItem.FirstAccount);
            }

            SettingsScene.AgentStage = AccountStage.NotConnected;
            Draw("05-second", null, ChecklistItem.SecondEnvironment);
            Draw("06-second-new", new ChecklistAnswers { Creating = true, NewName = "Studio" }, ChecklistItem.SecondEnvironment);
            Draw("07-access", null, ChecklistItem.Access);
            Draw("08-commands", two with { Commands = null }, ChecklistItem.Commands);
            Draw("09-folders", two with { Folders = [project] }, ChecklistItem.ProjectFolders);
            Draw("10-meet", two with { Persona = null }, ChecklistItem.MeetAiko);
            Draw("11-office", two with { Office = null }, ChecklistItem.Office);
            Draw("12-privacy", two with { Stats = null }, ChecklistItem.Privacy);
            Draw("13-place", two with { Place = 1 }, ChecklistItem.Place);
            Draw("14-end-office", two with { Place = 1 }, null);
            Draw("15-end", Answered with { Office = false }, null);
        }
    }

    private static void Step(string path, ChecklistAnswers? answers, ChecklistItem? open, double width, double height)
    {
        var checklist = new SettingsPanel(SettingsPanel.ChecklistPageKey, firstRun: true, answers);
        if (answers is null && open is { } item)
        {
            checklist.OpenChecklist(item);
        }

        var window = new TerminalPanel { Width = width, Height = height };
        window.ShowSettings(checklist);

        // The list brings the open step in sight on the dispatcher, once it has a size.
        window.Measure(new Size(width, height));
        window.Arrange(new Rect(0, 0, width, height));
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Snapshot.Write(window, path, scale: 1);
        checklist.Leave();
    }
}
