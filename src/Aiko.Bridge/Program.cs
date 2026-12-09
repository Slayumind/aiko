using System.Diagnostics;
using System.Text;
using Aiko.Core;
using Aiko.Core.Office;

// Claude Code runs this on every status line update and waits for its output, so two rules hold
// above everything else: be quick, and never fail. Whatever goes wrong, the exit code is 0 and
// the user's own status line still gets printed.
// Claude Code runs "Aiko.Bridge.exe plugin aiko-persona" to get the persona plugin (D-201). It
// sends nothing on stdin, so this is decided before any input is read: waiting for input that
// never comes would hang the install. Unlike the status line, a failure here must show as one.
var job = BridgeWork.JobFor(args);
if (job == BridgeJob.PersonaPlugin)
{
    return BuildPersonaPlugin();
}

if (job == BridgeJob.OfficePlugin)
{
    return BuildOfficePlugin();
}

// The memory server talks over stdin for as long as the session lives. Reading the input to its
// end, as every other job does, would wait for the session to close before the first answer.
var memoryMode = MemoryBridge.ModeFor(args);
if (memoryMode == MemoryBridgeMode.Serve)
{
    return ServeMemory();
}

// The Office server lives as long as the session too.
var officeMode = OfficeBridge.ModeFor(args);
if (officeMode == OfficeBridgeMode.Serve)
{
    return ServeOffice(OfficeBridge.ConfigDirectoryFrom(args) ?? ConfigDirectory());
}

try
{
    var input = ReadAllInput();

    // Without the variable Claude Code works in ~\.claude, so the bridge does too. Naming that case
    // anything else made the app look for a file that was never written.
    var configDirectory = ClaudeConfigFolder.Resolve(
        Environment.GetEnvironmentVariable(ClaudeConfigFolder.VariableName),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    switch (job)
    {
        case BridgeJob.Memory when memoryMode is { } memoryHook:
            AnswerMemoryHook(memoryHook, input);
            break;
        case BridgeJob.WorkingAgreement:
            WriteOutput(WorkingAgreement.HookOutput());
            break;
        case BridgeJob.Office:
            AnswerOfficeStart(OfficeBridge.ConfigDirectoryFrom(args) ?? configDirectory, input);
            break;
        case BridgeJob.SessionStart:
            RemindAboutBinding(input);
            break;
        case BridgeJob.TerminalHook:
            // It comes with --settings, so it runs in every environment, with the personality or without it.
            RecordTerminalEvent(input);
            break;
        case BridgeJob.Hook:
            RecordActivity(configDirectory, input);
            break;
        case BridgeJob.Guard:
            return GuardCommand(input);
        case BridgeJob.Judge:
            JudgeTurn(OfficeJudge.ConfigDirectoryFrom(args) ?? configDirectory, input);
            break;
        default:
            RunStatusLine(configDirectory, input);
            break;
    }
}
catch (Exception)
{
    // A status line that throws would show a stack trace under the prompt. Silence is better.
}

return 0;

/// The hook before a command that cannot be undone (D-594). Outside the terminal of Aiko Claude Code
/// asks itself; inside it the question goes to the window and the hook waits for the answer.
/// Anything that goes wrong is a refusal: exit code 2 blocks the command.
static int GuardCommand(string input)
{
    try
    {
        if (Aiko.Core.Guard.GuardHook.Read(input) is not { } call)
        {
            return 0;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var folder = call.Folder.Length > 0 ? call.Folder : Environment.CurrentDirectory;
        if (Aiko.Core.Guard.CommandGuard.Check(call.Command, folder, home, Path.GetTempPath()) is not { } risk)
        {
            return 0;
        }

        var session = Environment.GetEnvironmentVariable(Aiko.Core.Terminal.TerminalEvent.SessionVariable);
        var verdict = Aiko.Core.Guard.GuardAsk.AskFile(session) is { } askFile && Aiko.Core.Guard.GuardAsk.AnswerFile(session) is { } answerFile
            ? AllowedForSession(session, risk) ?? AskWindow(Path.Combine(ThisComputer.Folders.PermissionsFolder, askFile), Path.Combine(ThisComputer.Folders.PermissionsFolder, answerFile), risk, folder)
            : Aiko.Core.Guard.GuardVerdict.AskClaude;
        WriteOutput(Aiko.Core.Guard.GuardHook.Output(verdict, risk) + "\n");
        return 0;
    }
    catch (Exception)
    {
        Console.Error.WriteLine(Aiko.Core.Guard.GuardHook.FailedReason);
        return 2;
    }
}

/// A kind the owner allowed for this session runs without a question (D-598). The window writes
/// the file; the hook only reads it.
static Aiko.Core.Guard.GuardVerdict? AllowedForSession(string? session, Aiko.Core.Guard.GuardRisk risk)
{
    if (Aiko.Core.Guard.GuardAsk.AllowFile(session) is not { } file)
    {
        return null;
    }

    var path = Path.Combine(ThisComputer.Folders.PermissionsFolder, file);
    return Aiko.Core.Guard.GuardHook.Allowed(risk, Aiko.Core.Guard.GuardAllowance.FromJson(File.Exists(path) ? ReadShared(path) : null));
}

/// Writes the question, waits for the answer of the window and takes both files away.
static Aiko.Core.Guard.GuardVerdict AskWindow(string askPath, string answerPath, Aiko.Core.Guard.GuardRisk risk, string folder)
{
    var ask = new Aiko.Core.Guard.GuardAsk(Guid.NewGuid().ToString("N"), risk.Kind, risk.Command, folder, DateTimeOffset.Now.ToUnixTimeMilliseconds());
    Directory.CreateDirectory(Path.GetDirectoryName(askPath)!);
    File.Delete(answerPath);
    AtomicFile.Replace(askPath, ask.ToJson());
    try
    {
        while (true)
        {
            var answer = File.Exists(answerPath) ? Aiko.Core.Guard.GuardAnswer.FromJson(ReadShared(answerPath)) : null;
            if (Aiko.Core.Guard.GuardHook.Answered(ask, answer, DateTimeOffset.Now.ToUnixTimeMilliseconds()) is { } verdict)
            {
                return verdict;
            }

            Thread.Sleep(250);
        }
    }
    finally
    {
        File.Delete(askPath);
        File.Delete(answerPath);
    }
}

/// The judge of done at the end of a turn (D-603): for each card this session moved to Done, one run
/// of the cheap model on the end of the session, and the verdicts into the card. Nothing waits: the
/// hook says nothing. A run of the judge itself never calls the judge.
static void JudgeTurn(string configDirectory, string input)
{
    if (Environment.GetEnvironmentVariable(OfficeJudge.RunningVariable) is not null
        || OfficeJudge.HookInput(input) is not { } hook
        || LocateOffice(configDirectory) is not { } environments)
    {
        return;
    }

    var who = OfficeBridge.SessionId(Environment.GetEnvironmentVariable(Aiko.Core.Terminal.TerminalEvent.SessionVariable)) ?? hook.Folder ?? Environment.CurrentDirectory;
    var now = DateTimeOffset.Now;
    var today = DateOnly.FromDateTime(now.DateTime);
    var offices = new[] { environments.Here }.Concat(environments.Others)
        .Where(environment => environment.OfficeFolder is { } folder && Directory.Exists(folder))
        .Select(environment => environment.OfficeFolder!)
        .Where(folder => OfficeJudge.Waiting(OfficeDisk.Read(folder, today).Office, who).Count > 0)
        .ToList();
    if (offices.Count == 0)
    {
        return;
    }

    var language = ReadIfThere(ThisComputer.Folders.SettingsFile) is { } settings ? AppSettings.FromJson(settings).Language : AikoLanguage.System;
    Strings.Language = SessionReminder.IsRussian(language, WindowsLanguage.UserInterface()) ? StringLanguage.Russian : StringLanguage.English;
    var excerpt = SessionExcerpt.Of(ReadShared(hook.Transcript) ?? "");
    var outcomes = new List<(JudgeOutcome Outcome, string Reference)>();
    foreach (var folder in offices)
    {
        foreach (var card in OfficeJudge.Waiting(OfficeDisk.Read(folder, today).Office, who))
        {
            var output = AskJudge(OfficeJudge.Prompt(card, excerpt, Strings.Language), hook.Folder);
            var verdicts = output is null ? null : OfficeJudge.Parse(output, card);
            NoteJudgeRun(OfficeJudge.LogLine(now, OfficeRefs.Of(card), verdicts, output is null ? null : OfficeJudge.Cost(output)));
            var outcome = OfficeDisk.Change(folder, today, (book, spoiled) =>
            {
                // The card may have changed meanwhile: only a card still waiting takes the verdict.
                if (spoiled is not null || book.Office.FindCard(card.Number) is not { Judging: not null } still || still.Judging.Who != who)
                {
                    return (book, (JudgeOutcome?)null);
                }

                var (office, result) = OfficeJudge.Apply(book.Office, card.Number, verdicts ?? OfficeJudge.Failed(still, Strings.JudgeFailed), now);
                return (book with { Office = office }, result);
            });
            if (outcome is not null)
            {
                outcomes.Add((outcome, OfficeRefs.Of(card)));
            }
        }
    }

    if (OfficeJudge.HookOutput(outcomes.Select(o => o.Outcome), number => outcomes.First(o => o.Outcome.Number == number).Reference) is { } block)
    {
        WriteOutput(block + "\n");
    }
}

/// A line of the judge log; a log that cannot be written is left alone.
static void NoteJudgeRun(string line)
{
    try
    {
        Directory.CreateDirectory(ThisComputer.Folders.LocalFolder);
        File.AppendAllText(ThisComputer.Folders.JudgeLog, line + Environment.NewLine);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    {
    }
}

/// One run of `claude -p` with the cheap model, the words on standard input; null when it did not
/// answer in time or could not start. The run is marked so its own Stop hook does nothing.
static string? AskJudge(string prompt, string? folder)
{
    try
    {
        var start = new ProcessStartInfo("claude")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = folder is { } here && Directory.Exists(here) ? here : Environment.CurrentDirectory,
        };
        foreach (var argument in OfficeJudge.ClaudeArguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment[OfficeJudge.RunningVariable] = "1";
        start.Environment.Remove(Aiko.Core.Terminal.TerminalEvent.SessionVariable);
        using var process = Process.Start(start);
        if (process is null)
        {
            return null;
        }

        process.StandardInput.Write(prompt);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync();
        _ = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(OfficeJudge.ModelTimeout))
        {
            process.Kill(entireProcessTree: true);
            return null;
        }

        return output.Result;
    }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
    {
        return null;
    }
}

static string? ReadShared(string path)
{
    try
    {
        return File.ReadAllText(path);
    }
    catch (IOException)
    {
        return null;
    }
}

/// The snapshot of the limits, then the status line the user already had.
static void RunStatusLine(string configDirectory, string input)
{
    var settings = Path.Combine(configDirectory, "settings.json");
    var snapshotFile = ThisComputer.Folders.SnapshotFile(SnapshotName.For(configDirectory));
    var plan = BridgeWork.StatusLine(ThisComputer.Folders, configDirectory, ReadIfThere(settings), input, DateTimeOffset.Now, ReadIfThere(snapshotFile));
    if (plan.Snapshot is { } snapshot)
    {
        Directory.CreateDirectory(ThisComputer.Folders.SnapshotsFolder);
        AtomicFile.Replace(snapshot.Path, snapshot.Text);
    }

    var output = plan.WrappedCommand is { } wrapped ? RunWrapped(wrapped, input) : "";
    if (output.Length > 0)
    {
        WriteOutput(output);
    }
}

/// Read the payload as bytes: Console.In would decode it with the OEM code page, and on a
/// Russian Windows that turns Cyrillic paths into rubbish.
///
/// A leading byte order mark is dropped here as well as in the parser. The same text goes on to
/// the status line the user already had, and a mark in front of it would break that one too.
static string ReadAllInput()
{
    using var stdin = Console.OpenStandardInput();
    using var buffer = new MemoryStream();
    stdin.CopyTo(buffer);
    return Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('﻿');
}

/// The session start hook. Prints a system message only when a command overrode a folder binding,
/// and nothing at all otherwise: an empty hook answer changes nothing in Claude Code.
static void RemindAboutBinding(string input)
{
    var output = BridgeWork.SessionStart(
        input,
        Environment.GetEnvironmentVariable(SessionReminder.LaunchVariable),
        Environment.GetEnvironmentVariable(SessionReminder.EnvironmentVariable),
        ReadIfThere(ThisComputer.Folders.EnvironmentsFile),
        ReadIfThere(ThisComputer.Folders.SettingsFile),
        language => SessionReminder.IsRussian(language, WindowsLanguage.UserInterface()));

    if (output is not null)
    {
        WriteOutput(output);
    }
}

/// One small file per session for the face in the tray. An event that means nothing for the face
/// writes nothing, and the same activity is not written again every few seconds.
static void RecordActivity(string configDirectory, string input)
{
    var step = BridgeWork.Activity(ThisComputer.Folders, configDirectory, input, path => File.Exists(path) ? File.ReadAllText(path) : null, DateTimeOffset.Now);
    if (step.Remove is { } gone)
    {
        File.Delete(gone);
    }
    else if (step.Write is { } write)
    {
        Directory.CreateDirectory(ThisComputer.Folders.ActivityFolder);
        AtomicFile.Replace(write.Path, write.Text);
    }
}

/// The last event of a session of the terminal, for its row. The session is named by the variable
/// Aiko gave it, not by the id in the input: a file name never comes from what Claude Code sends.
static void RecordTerminalEvent(string input)
{
    var file = Aiko.Core.Terminal.TerminalEvent.FileName(Environment.GetEnvironmentVariable(Aiko.Core.Terminal.TerminalEvent.SessionVariable));
    if (file is null || Aiko.Core.Terminal.TerminalEvent.FromHook(input, DateTimeOffset.Now.ToUnixTimeMilliseconds()) is not { } terminalEvent)
    {
        return;
    }

    var folder = ThisComputer.Folders.TerminalEventsFolder;
    var path = Path.Combine(folder, file);
    var written = File.Exists(path) ? Aiko.Core.Terminal.TerminalEvent.FromJson(File.ReadAllText(path)) : null;
    if (!terminalEvent.Replaces(written))
    {
        return;
    }

    Directory.CreateDirectory(folder);
    AtomicFile.Replace(path, terminalEvent.ToJson());
}

/// The memory hooks of the persona plugin. The rules and the facts go to the model at the start of
/// a session; a message of the person refreshes facts by their keys and may bring a reminder.
static void AnswerMemoryHook(MemoryBridgeMode mode, string input)
{
    var today = DateOnly.FromDateTime(DateTime.Now);
    var path = ThisComputer.Folders.MemoryFile;
    if (mode == MemoryBridgeMode.Rules)
    {
        WriteOutput(MemoryBridge.RulesOutput(today));
        return;
    }

    if (mode == MemoryBridgeMode.Facts)
    {
        WriteOutput(MemoryBridge.FactsOutput(ReadIfThere(path)));
        return;
    }

    MemoryBridgeStep step;
    using (MemoryDisk.TakeLock(ThisComputer.Folders.MemoryFile))
    {
        step = MemoryBridge.OnPrompt(input, ReadIfThere(path), today);
        if (step.MemoryJson is { } json)
        {
            MemoryDisk.Write(ThisComputer.Folders.MemoryFile, json, step.BadFile);
        }
    }

    if (step.Output is { } output)
    {
        WriteOutput(output);
    }
}

/// The MCP server with the memory tools: one JSON-RPC message per line, until Claude Code closes
/// the input. The file is read again for every message, because hooks of other sessions and the
/// app write it too.
static int ServeMemory()
{
    using var stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
    using var stdout = Console.OpenStandardOutput();
    var version = typeof(MemoryServer).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    while (stdin.ReadLine() is { } line)
    {
        if (string.IsNullOrWhiteSpace(line) || AnswerServerLine(line, version) is not { } reply)
        {
            continue;
        }

        stdout.Write(Encoding.UTF8.GetBytes(reply + "\n"));
        stdout.Flush();
    }

    return 0;
}

/// A change that could not be written is answered as a failed tool call: the model must not read
/// "Saved" for a fact that is not in the file.
static string? AnswerServerLine(string line, string version)
{
    try
    {
        using var gate = MemoryDisk.TakeLock(ThisComputer.Folders.MemoryFile);
        var path = ThisComputer.Folders.MemoryFile;
        var step = MemoryBridge.OnServerLine(line, ReadIfThere(path), DateOnly.FromDateTime(DateTime.Now), version);
        if (step.MemoryJson is { } json)
        {
            MemoryDisk.Write(ThisComputer.Folders.MemoryFile, json, step.BadFile);
        }

        return step.Output;
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    {
        return MemoryBridge.WriteFailedReply(line);
    }
}

/// The environments Aiko knows: the real file, or the copy AIKO_TRY_ENVIRONMENTS names for a
/// manual run against a copy of an Office.
static EnvironmentSettings LoadEnvironments() =>
    EnvironmentSettings.FromJson(ReadIfThere(
        Environment.GetEnvironmentVariable(OfficeBridge.EnvironmentsFileVariable) is { Length: > 0 } tried
            ? tried
            : ThisComputer.Folders.EnvironmentsFile));

/// The environment of the Claude Code folder this session runs in, found the same way as the
/// status line finds it: by CLAUDE_CONFIG_DIR, or ~\.claude without it.
static OfficeEnvironments? LocateOffice(string configDirectory) => OfficeBridge.Locate(LoadEnvironments(), configDirectory);

static string ConfigDirectory() =>
    ClaudeConfigFolder.Resolve(
        Environment.GetEnvironmentVariable(ClaudeConfigFolder.VariableName),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

/// The session start hook of the Office plugin: a few lines for the model, and the work of the
/// session when Aiko's terminal linked it (D-547). Nothing at all when this folder is not an
/// environment with an Office.
static void AnswerOfficeStart(string configDirectory, string input)
{
    if (LocateOffice(configDirectory) is not { } environments || !Directory.Exists(environments.Here.OfficeFolder))
    {
        return;
    }

    var office = OfficeDisk.Read(environments.Here.OfficeFolder!, DateOnly.FromDateTime(DateTime.Now)).Office;
    var session = Environment.GetEnvironmentVariable(Aiko.Core.Terminal.TerminalEvent.SessionVariable);
    WriteOutput(OfficeBridge.StartOutput(office, OfficeBridge.StartFrom(environments.Here.Name, input, session)));
}

/// The MCP server with the Office tools: one JSON-RPC message per line, until Claude Code closes
/// the input. The Office is read again for every call under its lock, because the window and
/// the sessions of both environments change it too.
static int ServeOffice(string configDirectory)
{
    using var stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
    using var stdout = Console.OpenStandardOutput();
    var version = typeof(OfficeServer).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
    var session = OfficeBridge.SessionId(Environment.GetEnvironmentVariable(Aiko.Core.Terminal.TerminalEvent.SessionVariable));

    while (stdin.ReadLine() is { } line)
    {
        if (string.IsNullOrWhiteSpace(line) || AnswerOfficeLineSafely(line, version, session, configDirectory) is not { } reply)
        {
            continue;
        }

        stdout.Write(Encoding.UTF8.GetBytes(reply + "\n"));
        stdout.Flush();
    }

    return 0;
}

static string? AnswerOfficeLine(string line, string version, string? session, string configDirectory)
{
    var now = DateTimeOffset.Now;
    var today = DateOnly.FromDateTime(now.DateTime);
    var empty = new OfficeServerInput(new OfficeBook(OfficeData.Empty, OfficeArchive.Empty), now, version, "", session, Environment.CurrentDirectory);
    if (!OfficeServer.ReadsOffice(line))
    {
        return OfficeServer.Answer(line, empty).Line;
    }

    try
    {
        if (LocateOffice(configDirectory) is not { } environments || !Directory.Exists(environments.Here.OfficeFolder))
        {
            return OfficeServer.NoOfficeReply(line);
        }

        // The agent of any environment works with the whole Office (D-563): only the environments
        // with an Office folder take part.
        var all = new[] { environments.Here }.Concat(environments.Others)
            .Where(environment => environment.OfficeFolder is { } folder && Directory.Exists(folder))
            .ToList();
        if (OfficeServer.Spans(line))
        {
            var inputs = all.Select(environment => empty with
            {
                Environment = environment.Name,
                Book = OfficeDisk.Read(environment.OfficeFolder!, today),
                Others = () => OfficeDisk.ReadOthers(all.Where(other => other != environment), today),
            }).ToList();
            return OfficeServer.AnswerAcross(line, inputs);
        }

        var decks = all.Select(environment => new OfficeRouteEnvironment(
            environment.Name,
            [.. OfficeDisk.Read(environment.OfficeFolder!, today).Office.Decks.Select(deck => deck.Code)])).ToList();
        var target = OfficeServer.TargetOf(line, decks, environments.Here.Name);
        var there = all.First(environment => environment.Name == target);
        if (OfficeServer.MoveTarget(line) is { } to)
        {
            // The deck comes from the environment that has it, whatever environment the call names.
            var from = OfficeServer.MoveSource(line, decks) is { } source ? all.First(environment => environment.Name == source) : there;
            return MoveDeck(line, from, all.FirstOrDefault(environment => string.Equals(environment.Name, to, StringComparison.OrdinalIgnoreCase)), today);
        }


        var input = empty with { Environment = there.Name, Judge = !environments.Here.JudgeOff, Others = () => OfficeDisk.ReadOthers(all.Where(other => other != there), today) };
        return OfficeDisk.Change(there.OfficeFolder!, today, (book, spoiled) =>
        {
            // A spoiled file reads as an empty Office: the agent must neither read it nor fill it.
            if (spoiled is not null)
            {
                return (book, OfficeServer.SpoiledReply(line, spoiled));
            }

            var reply = OfficeServer.Answer(line, input with { Book = book });
            return (reply.Book, reply.Line);
        });
    }
    catch (OfficePartlyWrittenException e)
    {
        return OfficeServer.PartlyWrittenReply(line, e.Written, e.NotWritten);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    {
        return OfficeServer.WriteFailedReply(line);
    }
}

/// office_deck_move: two Offices under their locks. The Office the deck comes to is written
/// first, so a failed second write leaves the deck in both Offices and never in neither.
static string? MoveDeck(string line, AikoEnvironment from, AikoEnvironment? to, DateOnly today)
{
    if (to is null)
    {
        return OfficeServer.UnknownEnvironmentReply(line);
    }

    return OfficeDisk.Change(from.OfficeFolder!, today, (fromBook, fromSpoiled) =>
    {
        if (fromSpoiled is not null)
        {
            return (fromBook, OfficeServer.SpoiledReply(line, fromSpoiled));
        }

        OfficeBook? after = null;
        var reply = OfficeDisk.Change(to.OfficeFolder!, today, (toBook, toSpoiled) =>
        {
            if (toSpoiled is not null)
            {
                return (toBook, OfficeServer.SpoiledReply(line, toSpoiled));
            }

            var (answer, fromAfter, toAfter) = OfficeServer.AnswerMove(line, fromBook, from.Name, toBook, to.Name);
            after = fromAfter;
            return (toAfter, answer);
        });
        return (after ?? fromBook, reply);
    });
}

/// One line, whatever happens in it: a call that fails in a way nobody foresaw is answered as a
/// failed tool call, and the server goes on. Without this one bad call would end the server, and
/// the session would lose every Office tool.
static string? AnswerOfficeLineSafely(string line, string version, string? session, string configDirectory)
{
    try
    {
        return AnswerOfficeLine(line, version, session, configDirectory);
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"Aiko Office: {e.GetType().Name}");
        return OfficeServer.FailedReply(line);
    }
}

/// The Office plugin for the environment of this run, the same way as the persona plugin.
static int BuildOfficePlugin()
{
    try
    {
        var configDirectory = ConfigDirectory();
        var bridge = Environment.ProcessPath ?? throw new InvalidOperationException("the bridge does not know its own path");

        var files = OfficePlugin.Files(bridge, configDirectory);
        var hash = PersonaPlugin.ContentHash(files);
        var folder = OfficePlugin.VersionFolder(ThisComputer.Folders, configDirectory, hash);
        if (!Directory.Exists(folder))
        {
            WritePluginFolder(folder, files);
        }

        ClearOldPluginFolders(Path.GetDirectoryName(folder)!, hash);
        WriteOutput(folder + "\n");
        return 0;
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"Aiko could not build the Office plugin: {e.Message}");
        return 1;
    }
}

/// Writes the plugin folder for the environment this run belongs to and prints its path.
/// Exit code 1 with a reason on stderr when that is not possible: Claude Code then keeps the
/// version it already has.
static int BuildPersonaPlugin()
{
    try
    {
        var configDirectory = ClaudeConfigFolder.Resolve(
            Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        var bridge = Environment.ProcessPath ?? throw new InvalidOperationException("the bridge does not know its own path");

        var persona = PersonaSettings.FromJson(ReadIfThere(ThisComputer.Folders.PersonaFile));
        var files = PersonaPlugin.Files(persona.Temperament, bridge);
        var hash = PersonaPlugin.ContentHash(files);
        var folder = PersonaPluginOutput.VersionFolder(ThisComputer.Folders, configDirectory, hash);

        if (!Directory.Exists(folder))
        {
            WritePluginFolder(folder, files);
        }

        ClearOldPluginFolders(Path.GetDirectoryName(folder)!, hash);
        WriteOutput(folder + "\n");
        return 0;
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"Aiko could not build the persona plugin: {e.Message}");
        return 1;
    }
}

/// Written into a temporary folder first and moved into place in one step, so Claude Code never
/// copies a folder with half the files in it. Two runs racing for the same hash write the same
/// content; the one that loses the move just drops its copy.
static void WritePluginFolder(string folder, IReadOnlyDictionary<string, string> files)
{
    var temporary = folder + "." + Environment.ProcessId + ".tmp";
    foreach (var (relative, content) in files)
    {
        var path = Path.Combine(temporary, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    try
    {
        Directory.Move(temporary, folder);
    }
    catch (IOException) when (Directory.Exists(folder))
    {
        Directory.Delete(temporary, recursive: true);
    }
}

static void ClearOldPluginFolders(string environmentFolder, string currentHash)
{
    var folders = new DirectoryInfo(environmentFolder).GetDirectories()
        .Select(d => (d.Name, (DateTimeOffset)d.LastWriteTimeUtc));
    foreach (var stale in PersonaPluginOutput.StaleFolders(folders, currentHash, DateTimeOffset.UtcNow))
    {
        try
        {
            Directory.Delete(Path.Combine(environmentFolder, stale), recursive: true);
        }
        catch (IOException)
        {
            // Busy right now; the next run tries again.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

static string ReadIfThere(string path) => File.Exists(path) ? File.ReadAllText(path) : "";

static void WriteOutput(string text)
{
    using var stdout = Console.OpenStandardOutput();
    var bytes = Encoding.UTF8.GetBytes(text);
    stdout.Write(bytes, 0, bytes.Length);
    stdout.Flush();
}

/// The status line the user had before Aiko. It gets the same input and its output is printed
/// as is, so nothing the user built is lost.
///
/// It runs through the shell Claude Code itself would have used, not through cmd.exe. Claude Code
/// runs status lines with Git Bash and falls back to PowerShell, so a line the user wrote is a
/// bash line on almost every machine. Through cmd.exe such a line prints nothing, and the promise
/// in the readme and in the wizard that an existing status line keeps working would be false.
///
/// The looking only happens when there is something to run, which is never for most people.
static string RunWrapped(string command, string input)
{
    // How long the status line of the person may take, the same 2 s as on the Mac.
    const int WrappedWait = 2000;

    var gitBash = WindowsGitBash.Find(
        File.Exists,
        WindowsGitBash.Places(ThisComputer.SystemFolders, Environment.GetEnvironmentVariable("PATH") ?? string.Empty));
    var (fileName, arguments) = ClaudeShellLookup.CallFor(ThisComputer.Platform, gitBash, command);

    var start = new ProcessStartInfo(fileName)
    {
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        UseShellExecute = false,
        CreateNoWindow = true,
        StandardOutputEncoding = Encoding.UTF8,
    };

    // Handed over one by one so the runtime quotes them. The command is somebody else's text and
    // may hold quotes of its own; escaping it by hand is a bug waiting to be written.
    foreach (var argument in arguments)
    {
        start.ArgumentList.Add(argument);
    }

    using var process = Process.Start(start);
    if (process is null)
    {
        return "";
    }

    // The output is read in pieces until a deadline, as the Mac bridge does: a command that starts
    // something in the background leaves that program holding the pipe, and waiting for the end of
    // the output would stop the status line until it exits.
    var deadline = Stopwatch.StartNew();
    var text = new StringBuilder();
    var reading = Task.Run(async () =>
    {
        var piece = new char[4096];
        int read;
        while ((read = await process.StandardOutput.ReadAsync(piece, 0, piece.Length).ConfigureAwait(false)) > 0)
        {
            lock (text)
            {
                text.Append(piece, 0, read);
            }
        }
    });

    // The input goes over on another thread: a command that never reads it would otherwise fill
    // the pipe and stop the bridge.
    _ = Task.Run(() =>
    {
        try
        {
            process.StandardInput.Write(input);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The command may exit without reading its input; that is its right.
        }
    });

    if (!process.WaitForExit(WrappedWait))
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
    }

    reading.Wait(TimeSpan.FromMilliseconds(Math.Max(0, WrappedWait - deadline.ElapsedMilliseconds)));
    lock (text)
    {
        return text.ToString();
    }
}
