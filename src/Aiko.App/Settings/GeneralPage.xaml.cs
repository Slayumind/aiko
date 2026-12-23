using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

public partial class GeneralPage : UserControl, IKeyedPage, IHeadedPage
{
    private const string ReleasesPage = "https://github.com/Slayumind/aiko/releases/latest";

    private static string Home => ThisComputer.Home;

    private static readonly AikoLanguage[] Languages = [AikoLanguage.System, AikoLanguage.Russian, AikoLanguage.English];

    private AppSettings _settings = SettingsStore.Load();

    /// Setting the controls raises their own events, and those events save. This keeps the first
    /// fill from writing the file back the moment the page opens.
    private bool _filling;

    private string _downloadUrl = ReleasesPage;

    /// The version the site named, kept for the line shown while it downloads.
    private string? _newerVersion;

    /// Where the update line stands, and what went wrong with the last download, in words.
    private UpdateStage _stage = UpdateStage.NotAsked;
    private string? _problem;

    /// How much of the new version is here, in place of the pair while it downloads.
    private readonly TextBlock _percent = new() { Style = SettingsStyles.Of("RowHint") };

    /// Cancelled when the page goes away, so a request still in the air does not come back to
    /// controls that are gone.
    private readonly CancellationTokenSource _closing = new();

    private readonly SettingsQuestion _restart;
    private readonly CheckBox _restartBin;
    private readonly TextBlock _restartKeep = PageLines.Under(Strings.RestartKeep);
    private readonly SettingsQuestion _delete;
    private readonly CheckBox _keepMemory;
    private readonly TextBlock _memoryLine = PageLines.Under("");
    private readonly CheckBox _keepOffice;
    private readonly TextBlock _officeLine = PageLines.Under("");
    private IReadOnlyList<string> _offices = [];
    private readonly TextBlock _deletePortable = PageLines.Under(Strings.DeletePortable);
    private readonly TextBlock _deleteWorking = PageLines.Under(Strings.DeleteWorking);

    public GeneralPage()
    {
        InitializeComponent();
        _restartBin = PageLines.Tick("");
        _restart = new SettingsQuestion(Keys, Strings.SettingsKeyStartOver, "");
        _keepMemory = PageLines.Tick(Strings.DeleteKeepMemory, _memoryLine);
        _keepOffice = PageLines.Tick(Strings.DeleteKeepOffice, _officeLine);
        _delete = new SettingsQuestion(Keys, Strings.SettingsKeyRemoveAiko, "") { StaysAfter = true };
        DiagnosticsPair.Content = Keys.Pair(SettingsKeys.CopyDiagnostics, CopyDiagnostics);
        BuildEnd();
        Fill();
        ShowUpdate(UpdateInstall.ReadyVersion is not null ? UpdateStage.Ready : KnownNewer() ? UpdateStage.Available : UpdateStage.NotAsked);
        TryUpdateStage();
        Unloaded += (_, _) => _closing.Cancel();
    }

    public PageKeys Keys { get; } = new();

    Head IHeadedPage.Head => Heading;

    /// Raised after a change was saved.
    public event Action? Saved;

    public event Action? QuitRequested;

    /// Raised when the update is ready and the person asked to restart into it. The window asks
    /// about running sessions first (D-351).
    public event Action? RestartForUpdateRequested;

    /// Raised after the second click on "Start over", with whether the second folder goes to the
    /// Recycle Bin.
    public event Action<bool>? RestartRequested;

    /// Raised after the second click on "Remove Aiko", with whether the memory stays. Nothing here
    /// can be undone afterwards.
    /// Remove Aiko: whether to keep the memory, and whether to keep the Office folders.
    public event Action<bool, bool>? DeleteRequested;

    /// Raised when the window has to come back in another language.
    public event Action? ReopenRequested;

    private void Fill()
    {
        _filling = true;

        PlaceTray.IsChecked = _settings.Place == AikoPlace.Tray;
        PlaceIsland.IsChecked = _settings.Place == AikoPlace.Island;
        HideInFullScreen.IsChecked = _settings.HideIslandInFullScreen;
        IslandOnly.IsOpen = _settings.Place == AikoPlace.Island;

        // The switch shows what Windows actually holds, not what our file remembers: the person may
        // have removed the entry elsewhere.
        RunAtStartup.IsChecked = Startup.IsEnabled();
        StartupOnly.IsOpen = RunAtStartup.IsChecked == true;
        TerminalAtStartup.IsChecked = _settings.OpenTerminalAtStartup;

        ShowLanguage();

        ShowAccess();

        _filling = false;
    }

    /// The change goes to what the file holds now, not to the copy the page read when it opened:
    /// the terminal window may have changed its zoom or its header since.
    private void Save(Func<AppSettings, AppSettings> change)
    {
        if (_filling)
        {
            return;
        }

        _settings = SettingsStore.Change(change);
        Saved?.Invoke();
    }

    private void OnPlaceChanged(object sender, RoutedEventArgs e)
    {
        // A setting that changes nothing should not look as if it does.
        IslandOnly.IsOpen = PlaceIsland.IsChecked == true;
        Save(settings => settings with { Place = PlaceIsland.IsChecked == true ? AikoPlace.Island : AikoPlace.Tray });
    }

    private void OnHideChanged(object sender, RoutedEventArgs e) =>
        Save(settings => settings with { HideIslandInFullScreen = HideInFullScreen.IsChecked == true });

    /// Startup is a key in the registry, not a line in our file, so this one writes to Windows.
    private void OnStartupChanged(object sender, RoutedEventArgs e)
    {
        if (_filling)
        {
            return;
        }

        var wanted = RunAtStartup.IsChecked == true;
        Startup.Set(wanted);
        StartupOnly.IsOpen = wanted;
        Save(settings => settings with { RunAtStartup = wanted });
    }

    private void OnTerminalAtStartupChanged(object sender, RoutedEventArgs e)
    {
        if (_filling)
        {
            return;
        }

        Save(settings => settings with { OpenTerminalAtStartup = TerminalAtStartup.IsChecked == true });
    }

    /// The language as words in brackets, as in the first run.
    private void ShowLanguage()
    {
        var choice = new BracketChoice(
            [Strings.LanguageSystem, Strings.LanguageRussian, Strings.LanguageEnglish], Array.IndexOf(Languages, _settings.Language))
        {
            TakesKeyboard = true,
        };
        choice.Picked += OnLanguagePicked;
        LanguageHost.Content = choice;
    }

    private void OnLanguagePicked(int index)
    {
        var language = Languages[index];
        if (language == _settings.Language)
        {
            return;
        }

        Save(settings => settings with { Language = language });
        LanguageChoice.Apply(language);

        // Every word on screen was picked when its control was made, so the window has to be built
        // again. Aiko makes windows on demand anyway, which is what lets a language change take
        // effect at once instead of "after a restart".
        ReopenRequested?.Invoke();
    }

    /// Everything a bug report needs and nothing it does not: no tokens, no email addresses, no
    /// numbers from the limits, no paths from Claude Code.
    private void CopyDiagnostics()
    {
        var environments = SettingsStore.LoadEnvironments();

        // Written for a person to paste into a bug report, so it says yes and no and Git Bash
        // rather than True and GitBash, which are how the code happens to spell them.
        var text = string.Join(
            Environment.NewLine,
            $"Aiko {AppVersion.WithCommit()}",
            $"Windows {Environment.OSVersion.Version}",
            $"shown in: {(_settings.Place == AikoPlace.Island ? "the island" : "the tray")}",
            $"language: {LanguageName(_settings.Language)}",
            $"starts with Windows: {YesNo(Startup.IsEnabled())}",
            $"checks for updates: {YesNo(_settings.CheckUpdates)}",
            $"sends statistics: {YesNo(_settings.SendStats)}",
            $"environments: {environments.Environments.Count}"
                + $", direct mode on for {environments.Environments.Count(env => env.DirectMode)}"
                + $", bound folders {EnvironmentEdits.Bindings(environments).Count}",
            $"launch commands set up: {YesNo(CommandFolder.IsSetUp)}",
            $"status line shell: {(ShellDetect.Current() == ClaudeShell.GitBash ? "Git Bash" : "PowerShell")}",
            $"log: {Log.FilePath}");

        var copied = Copying.Text(text);
        DiagnosticsLine.Text = copied ? Strings.DiagnosticsCopied : Strings.CopyFailed;
        DiagnosticsLine.Foreground = Tokens.Brush(copied ? "Positive" : "Caution");
    }

    private static string YesNo(bool value) => value ? "yes" : "no";

    private static string LanguageName(AikoLanguage language) => language switch
    {
        AikoLanguage.English => "English",
        AikoLanguage.Russian => "Русский",
        _ => "the one Windows uses",
    };

    private void TryUpdateStage()
    {
        if (SettingsScene.Update is not { } stage)
        {
            return;
        }

        _newerVersion = "9.9.9";
        _problem = stage == UpdateStage.CannotInstall ? Strings.UpdateBadSignature : Strings.UpdateDownloadFailed;
        ShowUpdate(stage);
        if (stage == UpdateStage.Downloading)
        {
            ShowPercent(64);
        }
    }

    /// The one pair of the line does whatever is the next step from where the line stands.
    private async void RunUpdate()
    {
        switch (UpdateBlock.ActionFor(_stage))
        {
            // Asked for by hand, so it runs whatever the switch says: the switch decides whether
            // Aiko checks on its own, not whether the person may ask.
            case UpdateAction.Check:
                await CheckAsync();
                break;
            case UpdateAction.Install:
                await InstallAsync();
                break;
            case UpdateAction.Restart:
                RestartForUpdateRequested?.Invoke();
                break;
            case UpdateAction.OpenDownloadPage:
                OpenDownload();
                break;
        }
    }

    /// A newer version the daily check found in this run: the page says so at once (D-397). Only
    /// with update checks on, as the switch promises that Aiko does not go looking otherwise.
    private bool KnownNewer()
    {
        if (!_settings.CheckUpdates || UpdateRun.LastInfo is not { } info || info.CompareWith(AppVersion.Current()) != UpdateState.Available)
        {
            return false;
        }

        _newerVersion = info.Latest;
        _downloadUrl = info.DownloadUrl ?? ReleasesPage;
        return true;
    }

    private async Task CheckAsync()
    {
        if (UpdateBlock.ActionFor(_stage) == UpdateAction.None)
        {
            // Already asking or downloading. Two answers racing into one line is worse than one.
            return;
        }

        ShowUpdate(UpdateStage.Asking);
        var info = await UpdateRun.AskAsync(_closing.Token).ConfigureAwait(true);

        // The window can be closed while the request is in the air, and touching its controls
        // afterwards throws.
        if (_closing.IsCancellationRequested)
        {
            return;
        }

        var state = info.CompareWith(AppVersion.Current());
        _newerVersion = state == UpdateState.Available ? info.Latest : null;
        _downloadUrl = info.DownloadUrl ?? ReleasesPage;

        // A version that was already downloaded and checked in this session stays offered, whatever
        // the site says now.
        ShowUpdate(UpdateInstall.ReadyVersion is null ? UpdateBlock.After(state) : UpdateStage.Ready);
    }

    /// Downloads the new version and puts it in place only if the release list is signed with our
    /// key and the file matches its line (D-246). Pressing this is the consent to download; the
    /// restart asks once more.
    private async Task InstallAsync()
    {
        ShowUpdate(UpdateStage.Downloading);

        // Velopack reports from its own thread; the number is shown on ours.
        var outcome = await UpdateInstall
            .DownloadAsync(percent => Dispatcher.BeginInvoke(() => ShowPercent(percent)), _closing.Token)
            .ConfigureAwait(true);

        if (_closing.IsCancellationRequested)
        {
            return;
        }

        _problem = Words(outcome);
        ShowUpdate(outcome.Step switch
        {
            InstallStep.Ready => UpdateStage.Ready,
            InstallStep.NothingNewer => UpdateStage.UpToDate,
            InstallStep.Failed => UpdateStage.DownloadFailed,

            // A refusal never offers to try the same file again: the answer is the download page,
            // where a person can look for themselves.
            _ => UpdateStage.CannotInstall,
        });
    }

    /// The words for a download that did not end with a version ready to install.
    private static string? Words(InstallOutcome outcome) => outcome.Step switch
    {
        InstallStep.Ready or InstallStep.NothingNewer => null,
        InstallStep.NotInstalled => Strings.UpdateNotInstalled,
        InstallStep.Failed => Strings.UpdateDownloadFailed,
        _ => outcome.Verdict switch
        {
            UpdateVerdict.NoKeyYet => Strings.UpdateNoKeyYet,
            UpdateVerdict.NotListed or UpdateVerdict.HashMismatch => Strings.UpdateBadFile,
            _ => Strings.UpdateBadSignature,
        },
    };

    private string? _newsFor;

    /// What the newer version brings, under its line: the titles of the notes of its release, in
    /// the language of Aiko (D-397). Nothing while there is no newer version or no notes.
    private async void ShowNews(string? version)
    {
        if (string.IsNullOrEmpty(version))
        {
            _newsFor = null;
            NewsList.Children.Clear();
            NewsList.Visibility = Visibility.Collapsed;
            return;
        }

        if (version == _newsFor)
        {
            return;
        }

        // A snapshot draws no notes: it asks no one, and it has no loop of the window to come back to.
        if (SettingsScene.Update is not null)
        {
            return;
        }

        _newsFor = version;
        var titles = await ReleaseNotesRun.ForAsync(version, _closing.Token);
        if (_closing.IsCancellationRequested || version != _newsFor)
        {
            return;
        }

        NewsList.Children.Clear();
        foreach (var title in titles)
        {
            // A long title goes on under its own words, not under the dot.
            var dot = new TextBlock { Text = "· ", Style = SettingsStyles.Of("RowHint") };
            DockPanel.SetDock(dot, Dock.Left);
            NewsList.Children.Add(new DockPanel
            {
                Children = { dot, new TextBlock { Text = title, Style = SettingsStyles.Of("RowHint") } },
                Margin = new Thickness(0, 4, 0, 0),
            });
        }

        NewsList.Visibility = titles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// Draws the line for a stage: what it says, the small print under it, and the one action.
    private void ShowUpdate(UpdateStage stage)
    {
        _stage = stage;
        var version = AppVersion.Current();
        var newer = UpdateInstall.ReadyVersion ?? _newerVersion ?? string.Empty;
        var current = string.Format(Strings.UpdateThisVersion, version);
        var comparing = string.Format(Strings.UpdateNow, version);

        (UpdateTitle.Text, UpdateDetail.Text) = stage switch
        {
            UpdateStage.Asking => (Strings.UpdateAsking, current),
            UpdateStage.UpToDate => (Strings.UpdateLatest, UpdateRun.LastAnswered is { } at
                ? string.Format(Strings.UpdateCheckedAt, version, at.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture))
                : current),
            UpdateStage.Available => (string.Format(Strings.UpdateAvailable, newer), comparing),
            UpdateStage.CheckFailed => (Strings.UpdateFailed, current),
            UpdateStage.Downloading => (string.Format(Strings.UpdateDownloading, newer), comparing),
            UpdateStage.Ready => (string.Format(Strings.UpdateReady, newer), Strings.UpdateReadyDetail),
            UpdateStage.DownloadFailed or UpdateStage.CannotInstall => (_problem ?? Strings.UpdateDownloadFailed, comparing),
            _ => (current, string.Empty),
        };
        UpdateTitle.Foreground = Tokens.Brush(stage is UpdateStage.CheckFailed or UpdateStage.DownloadFailed or UpdateStage.CannotInstall ? "Caution" : "Muted");
        UpdateDetail.Visibility = UpdateDetail.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowNews(stage is UpdateStage.Available or UpdateStage.Downloading or UpdateStage.Ready ? newer : null);

        // The step forward is the one bright pair on the page; asking again is an ordinary one.
        UpdatePair.Content = SettingsKeys.Update(UpdateBlock.ActionFor(stage), newer) is { } pair
            ? Keys.Pair(pair, RunUpdate)
            : stage == UpdateStage.Downloading ? _percent : null;
        if (stage == UpdateStage.Downloading)
        {
            ShowPercent(0);
        }
    }

    private void ShowPercent(int percent) => _percent.Text = $"{UpdateBlock.Percent(percent)}%";

    private void OpenDownload()
    {
        try
        {
            Process.Start(new ProcessStartInfo(_downloadUrl) { UseShellExecute = true });
        }
        catch (Exception failed) when (failed is Win32Exception or InvalidOperationException)
        {
            Log.Write($"could not open the download page: {failed.GetType().Name}");
        }
    }

    /// Whether the line that lets Claude Code report its limits is still in place, and a way to
    /// put it back.
    ///
    /// Answering "not now" in the wizard, or another tool overwriting the status line afterwards,
    /// would otherwise leave Aiko waiting for numbers that never come, with nothing to press.
    private bool _offeringToAdd;

    private void ShowAccess()
    {
        var missing = FoldersWithoutOurLine();

        if (missing.Count == 0)
        {
            SayAccess(SettingsStore.LoadEnvironments().HasEnvironments ? Strings.AccessOk : string.Empty, wrong: false);
            ShowAccessPair(offeringToAdd: false);
            return;
        }

        SayAccess(missing.Count == 1 ? Strings.AccessMissingOne : string.Format(Strings.AccessMissingMany, missing.Count), wrong: true);
        ShowAccessPair(offeringToAdd: true);
    }

    private void SayAccess(string words, bool wrong)
    {
        AccessLine.Text = words;
        AccessLine.Foreground = Tokens.Brush(wrong ? "Caution" : "QuietText");
    }

    private void ShowAccessPair(bool offeringToAdd)
    {
        _offeringToAdd = offeringToAdd;
        AccessPair.Content = Keys.Pair(SettingsKeys.Access(offeringToAdd), CheckOrAddAccess);
    }

    private static List<string> FoldersWithoutOurLine() =>
        SettingsStore.LoadEnvironments().Environments
            .SelectMany(environment => environment.ConfigDirectories)
            .Where(folder => !ClaudeSettingsFile.HasOurLine(folder))
            .ToList();

    /// The first press only looks. The second one writes, and the button says so before it does:
    /// this is somebody else's settings file, and pressing "check" should never change it.
    private void CheckOrAddAccess()
    {
        if (!_offeringToAdd)
        {
            ShowAccess();
            return;
        }

        if (BridgePath.Current() is not { } bridge)
        {
            SayAccess(Strings.AccessNoBridge, wrong: true);
            return;
        }

        var problem = PatchProblem.None;
        foreach (var folder in FoldersWithoutOurLine())
        {
            var outcome = ClaudeSettingsFile.AddBridge(folder, bridge);
            if (problem == PatchProblem.None)
            {
                problem = outcome.Problem;
            }
        }

        ShowAccess();
        Saved?.Invoke();
        if (problem != PatchProblem.None)
        {
            SayAccess(ClaudeSettingsFile.Words(problem), wrong: true);
        }
    }

    // ---- the end of the page: start over, remove Aiko, quit ----

    /// The red pairs ask under their own line; quitting only closes Aiko and asks nothing.
    private void BuildEnd()
    {
        EndBlock.Children.Add(PageLines.Line(Hint(Strings.RestartWhat), Keys.Pair(SettingsKeys.StartOver, _restart.Ask)));
        _restart.Add(_restartBin);
        _restart.Add(_restartKeep);
        _restart.Opening += FillRestart;
        _restart.Confirmed += () => RestartRequested?.Invoke(_restartBin.IsChecked == true);
        EndBlock.Children.Add(_restart);

        EndBlock.Children.Add(PageLines.Line(Hint(Strings.DeleteWhat + " " + Strings.DeleteKeep), Keys.Pair(SettingsKeys.RemoveAiko, _delete.Ask)));
        _delete.Add(_keepMemory);
        _delete.Add(_keepOffice);
        // The words of the whole question again, after the lines of the ticks.
        _deletePortable.Margin = _deleteWorking.Margin = new Thickness(0, 10, 0, 0);
        _delete.Add(_deletePortable);
        _delete.Add(_deleteWorking);
        _keepMemory.Checked += (_, _) => ShowWhatHappensToMemory();
        _keepMemory.Unchecked += (_, _) => ShowWhatHappensToMemory();
        _keepOffice.Checked += (_, _) => ShowWhatHappensToOffice();
        _keepOffice.Unchecked += (_, _) => ShowWhatHappensToOffice();
        _delete.Opening += FillDelete;
        _delete.Confirmed += RemoveAiko;
        EndBlock.Children.Add(_delete);

        EndBlock.Children.Add(PageLines.Line(new Border(), Keys.Pair(SettingsKeys.Quit, () => QuitRequested?.Invoke())));
    }

    private TextBlock Hint(string text) => new() { Text = text, Style = SettingsStyles.Of("QuietHint") };

    // ---- starting over ----

    private void FillRestart()
    {
        var environments = SettingsStore.LoadEnvironments();
        _restart.SetWords(string.Format(Strings.RestartLine, "{0}"), string.Join(", ", environments.Environments.Select(env => env.Command)));

        // Only the second environment's folder can go: .claude belongs to VS Code and Claude Desktop too.
        var second = environments.Second(Home);
        _restartBin.IsChecked = false;
        _restartBin.Visibility = second is null ? Visibility.Collapsed : Visibility.Visible;
        _restartBin.Content =
            second is null ? "" : string.Format(Strings.RestartBin, System.IO.Path.GetFileName(second.ConfigDirectories[0]));

        // Under the words of the box when there is one; alone when there is not.
        _restartKeep.Margin = new Thickness(second is null ? 0 : 30, 2, 0, 0);
    }

    // ---- removing Aiko ----

    private void FillDelete()
    {
        var environments = SettingsStore.LoadEnvironments();
        _delete.SetWords(string.Format(Strings.DeleteLine, "{0}"), string.Join(", ", environments.Environments.Select(env => env.Command)));

        // A copy unpacked from the zip has no uninstaller to call, and Windows will not let a
        // running program delete itself. The person is told before they agree, not after.
        _deletePortable.Visibility = Uninstall.HasUninstaller ? Visibility.Collapsed : Visibility.Visible;
        _deleteWorking.Visibility = Visibility.Collapsed;

        // The memory is the one thing here the person cannot make again, so it stays unless they
        // say no. With nothing in it there is nothing to ask about.
        _keepMemory.IsChecked = true;
        _keepMemory.IsEnabled = true;
        _keepMemory.Visibility = Uninstall.MemoryIsWorthKeeping() ? Visibility.Visible : Visibility.Collapsed;
        ShowWhatHappensToMemory();

        // The Office is the person's plan: it stays unless they say no (D-601). Without Office
        // folders on this disk there is nothing to ask about.
        _offices = Uninstall.OfficeFolders();
        _keepOffice.IsChecked = true;
        _keepOffice.IsEnabled = true;
        _keepOffice.Visibility = _offices.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowWhatHappensToOffice();
    }

    /// The line under the tick of the Office: the folders that stay, or that they go too.
    private void ShowWhatHappensToOffice()
    {
        var folders = string.Join(Strings.OfficeStepAnd, _offices.Select(PageLines.PathInText));
        _officeLine.Text = string.Format(_keepOffice.IsChecked == true ? Strings.DeleteOfficeStays : Strings.DeleteOfficeGoes, folders);
    }


    /// The line under the tick says what the tick does now: where the file stays, or that it goes.
    private void ShowWhatHappensToMemory() =>
        _memoryLine.Text = _keepMemory.IsChecked == true
            ? string.Format(Strings.DeleteMemoryStays, MemoryStore.Path)
            : Strings.DeleteMemoryGoes;

    /// Claude Code can take seconds to forget the plugins, so the strip stays and says what is
    /// happening, and takes no second answer while it happens.
    private void RemoveAiko()
    {
        _deleteWorking.Visibility = Visibility.Visible;
        _keepMemory.IsEnabled = false;
        _keepOffice.IsEnabled = false;
        DeleteRequested?.Invoke(_keepMemory.IsChecked == true, _keepOffice.IsChecked == true);
    }
}
