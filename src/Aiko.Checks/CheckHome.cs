using System.IO;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.Checks;

/// Where a check finds and leaves the files of Aiko, so that the real ones stay as they are.
///
/// A check that drives the window runs in a home made for it: two environments, a bound project
/// and the Offices, all made up. A snapshot and a check that starts the real Claude Code need the
/// person's accounts: they see a copy of Aiko's files, and what they write goes into the copy. The
/// bridge is a program of its own: a check starts the one built for it (CheckBridge), which finds
/// the same home.
static class CheckHome
{
    private static readonly string[] WithAccounts = ["--try-terminal", "--try-claude", "--try-commands", "--try-editor", "--try-terminal-hooks", "--spend-scan"];

    public static void Open(string check)
    {
        var root = CheckFolder.Fresh("home");
        Environment.SetEnvironmentVariable(CheckBridge.HomeVariable, root);
        var real = ThisComputer.Folders;
        if (check.StartsWith("--snapshot", StringComparison.Ordinal) || check.StartsWith("--show", StringComparison.Ordinal) || WithAccounts.Contains(check))
        {
            ThisComputer.MoveFolders(root);
            CopyOf(real);
        }
        else
        {
            ThisComputer.MoveTo(root);
            MadeUp(root);
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) => Close(root);
    }

    private static void MadeUp(string root)
    {
        var project = Directory.CreateDirectory(Path.Combine(root, "projects", "app")).FullName;
        var first = Account("", "check@example.com");
        var second = Account("-work", "work@example.com");
        var environments = new EnvironmentSettings(
        [
            new AikoEnvironment("Main", [first]),
            new AikoEnvironment("Work", [second]) { ProjectFolders = [project] },
        ]);
        SettingsStore.SaveEnvironments(OfficeConsent.Answer(environments, wanted: true, ThisComputer.Platform, ThisComputer.Home));
        SettingsStore.Save(new AppSettings { CheckUpdates = false, SendStats = false });

        string Account(string suffix, string mail)
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, ".claude" + suffix)).FullName;
            var account = suffix.Length == 0 ? Path.Combine(root, ".claude.json") : Path.Combine(folder, ".claude.json");
            File.WriteAllText(account, $$"""{ "oauthAccount": { "emailAddress": "{{mail}}" } }""");

            // Signed in, as the first run looks: the file is there, and no token is in it.
            File.WriteAllText(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, folder), "{}");
            File.WriteAllText(Path.Combine(folder, "history.jsonl"), "");
            return folder;
        }
    }

    /// Everything Aiko keeps except the programs and the speech models: one is half a gigabyte, so an
    /// empty file of its size stands for each, and the settings show it as downloaded.
    private static void CopyOf(AikoFolders real)
    {
        var copy = ThisComputer.Folders;
        Copy(Path.GetDirectoryName(real.SettingsFile)!, Path.GetDirectoryName(copy.SettingsFile)!);
        Copy(Path.GetDirectoryName(real.LogFile)!, Path.GetDirectoryName(copy.LogFile)!, except: [real.LogFile, real.CommandsFolder, real.VoiceModelsFolder]);
        foreach (var model in Aiko.Core.Terminal.VoiceModel.Local.Where(model => !model.Inside))
        {
            if (new FileInfo(real.VoiceModelFile(model)) is { Exists: true } file)
            {
                Directory.CreateDirectory(copy.VoiceModelsFolder);
                using var empty = File.Create(copy.VoiceModelFile(model));
                empty.SetLength(file.Length);
            }
        }
    }

    private static void Copy(string from, string to, params string[] except)
    {
        Directory.CreateDirectory(to);
        if (!Directory.Exists(from))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(from).Where(file => !except.Contains(file, StringComparer.OrdinalIgnoreCase)))
        {
            try
            {
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            }
            catch (IOException)
            {
                // The running Aiko holds it or has just replaced it: the check goes without it.
            }
        }

        foreach (var folder in Directory.EnumerateDirectories(from).Where(folder => !except.Contains(folder, StringComparer.OrdinalIgnoreCase)))
        {
            Copy(folder, Path.Combine(to, Path.GetFileName(folder)), except);
        }
    }

    private static void Close(string root)
    {
        try
        {
            if (File.Exists(Log.FilePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CheckFolder.KeptLog)!);
                File.AppendAllText(CheckFolder.KeptLog, File.ReadAllText(Log.FilePath));
            }

            Directory.Delete(root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A file still held stays in the temp folder.
        }
    }
}
