using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Shared;

namespace Aiko.App;

/// The Office of the environment on its settings page (D-491, D-496, D-499): the Office folder
/// first among the bound folders, the daily norm, and the daily copies with a way back to one.
public partial class EnvironmentPage
{
    /// How many copies the list shows before "N more".
    private const int CopiesShown = 4;

    /// The number of cards in a copy, by its file: a copy never changes, so it is read once.
    private static readonly Dictionary<string, int> CopyCards = new(StringComparer.OrdinalIgnoreCase);

    private OfficeStore? _office;
    private OfficeBackup? _picked;
    private bool _allCopies;
    private bool _committing;

    private void FillOffice(AikoEnvironment environment, EnvironmentSettings settings)
    {
        // What turning it off does (D-601): the Office of this environment leaves the window and the
        // sessions, its folder stays and comes back with the tick.
        var folder = environment.OfficeFolder ?? environment.OfficeParked ?? OfficeFolders.Default(ThisComputer.Platform, Home, environment);
        OfficeToggle.IsChecked = environment.OfficeFolder is not null;
        Ticks.SetWhat(OfficeToggle, string.Format(Strings.OfficeSettingsSwitchHint, PageLines.PathInText(folder)));
        OfficeBlock.Visibility = environment.OfficeFolder is null ? Visibility.Collapsed : Visibility.Visible;
        if (environment.OfficeFolder is null)
        {
            _office = null;
            return;
        }

        _office = new OfficeStore(environment, Dispatcher);
        Say(OfficeTrouble, _office.Trouble);
        if (!NormBox.IsKeyboardFocusWithin)
        {
            NormBox.Text = _office.Office.DailyNorm.ToString(CultureInfo.InvariantCulture);
        }

        NormHint.Text = NormWords(environment, settings, _office.Office);
        FillCopies(_office.Backups());
        ArchiveLine.Text = string.Format(Strings.OfficeSettingsArchive, OfficeLook.Cards(_office.Archive.Cards.Count));
    }

    /// The copies, and on the line under them «N more» and the pair that brings the picked one back.
    private void FillCopies(IReadOnlyList<OfficeBackup> backups)
    {
        if (_picked is not null && !backups.Contains(_picked))
        {
            _picked = null;
        }

        CopyList.Put((_allCopies ? backups : backups.Take(CopiesShown)).Select(CopyRow));
        NoCopies.Visibility = backups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CopyLine.Visibility = backups.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        MoreCopies.Content = _allCopies || backups.Count <= CopiesShown ? null : More(backups.Count - CopiesShown);

        var restore = Keys.Pair(SettingsKeys.Restore(_picked is not null), RestorePicked);
        restore.ToolTip = Strings.OfficeSettingsRestoreTip;
        RestorePair.Content = restore;
    }

    private Button More(int count)
    {
        var words = string.Format(Strings.OfficeSettingsMore, count);
        return Widgets.TextStop(Widgets.Text(words, "TextSmall", "QuietText", FontWeights.Normal), words, () =>
        {
            _allCopies = true;
            Fill();
        });
    }

    private void OnOfficeChanged(object sender, RoutedEventArgs e)
    {
        if (_filling || Current is not { } environment)
        {
            return;
        }

        var on = OfficeToggle.IsChecked == true;
        _editor.Commit(OfficeConsent.Turn(_editor.Current, environment.Name, on, ThisComputer.Platform, Home), $"office {(on ? "on" : "off")}");
    }

    /// "How many cards you take a day here", and with other environments the sum of the norms, by
    /// the same rule the agent tools count it with (OfficeFolders.Others, OfficeDisk.ReadOthers).
    private static string NormWords(AikoEnvironment environment, EnvironmentSettings settings, OfficeData office)
    {
        var others = OfficeDisk.ReadOthers(OfficeFolders.Others(settings, environment), OfficeStore.Today).Select(o => o.Office);
        var load = OfficeDay.Load(office, others);
        return load.HasOthers
            ? Strings.OfficeSettingsNormHint + " " + string.Format(Strings.OfficeSettingsNormBoth, load.BothNorm)
            : Strings.OfficeSettingsNormHint;
    }

    private void OnNormKeyDown(object sender, KeyEventArgs e)
    {
        if (InputKeys.IsKey(e.Key, InputAction.Open))
        {
            CommitNorm();
            e.Handled = true;
        }
    }

    private void OnNormLeft(object sender, KeyboardFocusChangedEventArgs e) => CommitNorm();

    /// A number goes to the Office file, kept between 1 and the most; anything else puts the
    /// norm back as it was.
    private void CommitNorm()
    {
        if (_office is not { } office || _committing)
        {
            return;
        }

        _committing = true;
        string? refused = null;
        if (int.TryParse(NormBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var norm) && norm != office.Office.DailyNorm
            && office.Change(o => OfficeDay.SetDailyNorm(o, norm)) is { Done: false } result)
        {
            // The settings stand outside the scene of the Office, so the trouble with the files is
            // said here. The block is not filled again: a new store could not read the files either,
            // and the field would show a norm nobody set.
            refused = OfficeLook.Refusal(result) ?? office.Trouble ?? Strings.OfficeBusy;
        }

        NormBox.Text = office.Office.DailyNorm.ToString(CultureInfo.InvariantCulture);
        if (refused is null && Current is { } environment)
        {
            FillOffice(environment, _editor.Current);
        }

        Say(NormProblem, refused);
        _committing = false;
    }

    private EdgeRow CopyRow(OfficeBackup backup) =>
        new(CopyLabel(backup), aside: CardsIn(backup) is { } count ? OfficeLook.Cards(count) : null, chosen: backup == _picked, pick: () =>
        {
            _picked = backup == _picked ? null : backup;
            Say(CopySaid, null);
            Fill();
        });

    /// "today, 09:00", "yesterday, 09:00", "21 ноября, 09:00": the day of the copy and the time it
    /// was made.
    private string CopyLabel(OfficeBackup backup)
    {
        var made = MadeAt(backup);
        var time = made is { } at ? DateWords.Time(at) : null;
        var today = OfficeStore.Today;
        var day = backup.Day == today ? Strings.OfficeTodayAt
            : backup.Day == today.AddDays(-1) ? Strings.OfficeYesterday
            : null;
        if (day is not null)
        {
            return time is null ? string.Format(day, "").TrimEnd(',', ' ') : string.Format(day, time);
        }

        var date = DateWords.DayMonth(backup.Day.ToDateTime(TimeOnly.MinValue));
        return time is null ? date : date + ", " + time;
    }

    /// When the copy was made: the file is new when it is made, so its creation time says it.
    private DateTime? MadeAt(OfficeBackup backup)
    {
        try
        {
            var path = Path.Combine(OfficeFolders.BackupsPath(ThisComputer.Platform, _office!.Folder), backup.OfficeName);
            return File.Exists(path) ? File.GetCreationTime(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private int? CardsIn(OfficeBackup backup)
    {
        try
        {
            var path = Path.Combine(OfficeFolders.BackupsPath(ThisComputer.Platform, _office!.Folder), backup.OfficeName);
            lock (CopyCards)
            {
                if (!CopyCards.TryGetValue(path, out var count))
                {
                    count = OfficeFile.ReadOffice(File.ReadAllText(path)).Value.Cards.Count;
                    CopyCards[path] = count;
                }

                return count;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// Brings the picked copy back. The Office as it is now is copied first, so this can be undone
    /// by the next copy in the list.
    private void RestorePicked()
    {
        if (_office is not { } office || _picked is not { } backup)
        {
            return;
        }

        var label = CopyLabel(backup);
        var restored = office.Restore(backup);
        CopyCards.Clear();
        if (restored)
        {
            _picked = null;
            Say(NormProblem, null);
        }

        Fill();
        CopySaid.Foreground = Tokens.Brush(restored ? "Positive" : "Caution");
        Say(CopySaid, restored ? string.Format(Strings.OfficeSettingsRestored, label) : Strings.OfficeBusy);
    }

    /// A line that is there only while it has something to say.
    private static void Say(TextBlock line, string? words)
    {
        line.Text = words ?? "";
        line.Visibility = words is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
