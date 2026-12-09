using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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

    private readonly TextBox _norm = new()
    {
        Width = 44,
        TextAlignment = TextAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private OfficeStore? _office;
    private OfficeBackup? _picked;
    private bool _allCopies;
    private bool _normWired;
    private bool _committing;

    /// The Office folder in the list of bound folders: the chip «Office», no cross (D-496).
    private Border OfficeFolderRow(string folder)
    {
        var path = new TextBlock
        {
            Text = PageLines.ShortPath(folder),
            Style = (Style)FindResource("RowNote"),
            Foreground = Tokens.Brush("Ink"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var chip = OfficeLook.Chip(Strings.Office);
        chip.Margin = new Thickness(8, 0, 0, 0);

        // The chip stands right after the path; a long path is cut before the chip goes.
        var line = new DockPanel { Height = 28, HorizontalAlignment = HorizontalAlignment.Left };
        DockPanel.SetDock(chip, Dock.Right);
        line.Children.Add(chip);
        line.Children.Add(path);
        return new Border
        {
            Background = Tokens.Brush("SoftFill"),
            Padding = new Thickness(10, 4, 4, 4),
            Margin = new Thickness(0, 0, 0, 4),
            ToolTip = Strings.OfficeSettingsPinnedTip,
            Child = line,
        };
    }

    private void FillOffice(AikoEnvironment environment, EnvironmentSettings settings)
    {
        OfficeBlock.Children.Clear();

        // One quiet section label, as «bound folders» beside it (D-519); the switch, the norm and
        // the copies are rows under it, in the rhythm of that column.
        OfficeBlock.Children.Add(Label(Strings.OfficeSettingsSection, top: 0));
        OfficeBlock.Children.Add(OfficeSwitch(environment));
        if (environment.OfficeFolder is null)
        {
            _office = null;
            return;
        }

        OfficeBlock.Children.Add(JudgeSwitch(environment));

        _office = new OfficeStore(environment, Dispatcher);
        WireNorm();
        if (_office.Trouble is { } trouble)
        {
            // A spoiled or busy Office is said here too: the way back is the copies below.
            var said = Hint(trouble);
            said.Foreground = Tokens.Brush("Caution");
            said.Margin = new Thickness(0, 0, 0, 8);
            OfficeBlock.Children.Add(said);
        }

        if (!_norm.IsKeyboardFocusWithin)
        {
            _norm.Text = _office.Office.DailyNorm.ToString(CultureInfo.InvariantCulture);
        }

        (_norm.Parent as Panel)?.Children.Remove(_norm);
        var normRow = new DockPanel { Height = 28 };
        DockPanel.SetDock(_norm, Dock.Right);
        normRow.Children.Add(_norm);
        normRow.Children.Add(RowName(Strings.OfficeSettingsNorm));
        OfficeBlock.Children.Add(normRow);
        var hint = Hint(NormHint(environment, settings, _office.Office));
        hint.Margin = new Thickness(0, 5, 0, 0);
        OfficeBlock.Children.Add(hint);

        var copies = RowName(Strings.OfficeSettingsCopies);
        copies.Margin = new Thickness(0, 14, 0, 0);
        OfficeBlock.Children.Add(copies);
        var copiesHint = Hint(Strings.OfficeSettingsCopiesHint);
        copiesHint.Margin = new Thickness(0, 5, 0, 0);
        OfficeBlock.Children.Add(copiesHint);
        var backups = _office.Backups();
        if (_picked is not null && !backups.Contains(_picked))
        {
            _picked = null;
        }

        if (backups.Count == 0)
        {
            var none = Hint(Strings.OfficeSettingsNoCopies);
            none.Margin = new Thickness(0, 8, 0, 0);
            OfficeBlock.Children.Add(none);
        }
        else
        {
            OfficeBlock.Children.Add(CopyList(backups));
        }

        var restore = Keys.Pair(SettingsKeys.Restore(_picked is not null), RestorePicked);
        restore.ToolTip = Strings.OfficeSettingsRestoreTip;
        restore.HorizontalAlignment = HorizontalAlignment.Right;
        restore.Margin = new Thickness(0, 8, 0, 0);
        OfficeBlock.Children.Add(restore);

        var archive = Hint(string.Format(Strings.OfficeSettingsArchive, OfficeLook.Cards(_office.Archive.Cards.Count)));
        archive.Margin = new Thickness(0, 8, 0, 0);
        OfficeBlock.Children.Add(archive);
    }

    /// «Офис в этой среде» and what turning it off does (D-601): the Office of this environment
    /// leaves the window and the sessions, its folder stays and comes back with the switch.
    private StackPanel OfficeSwitch(AikoEnvironment environment)
    {
        var toggle = new ToggleButton { Style = (Style)FindResource("Switch"), VerticalAlignment = VerticalAlignment.Center, IsChecked = environment.OfficeFolder is not null };
        toggle.Checked += (_, _) => TurnOffice(environment.Name, on: true);
        toggle.Unchecked += (_, _) => TurnOffice(environment.Name, on: false);
        var row = new DockPanel { Height = 28 };
        DockPanel.SetDock(toggle, Dock.Right);
        row.Children.Add(toggle);
        row.Children.Add(RowName(Strings.OfficeSettingsSwitch));
        var folder = environment.OfficeFolder ?? environment.OfficeParked ?? OfficeFolders.Default(ThisComputer.Platform, Home, environment);
        var hint = Hint(string.Format(Strings.OfficeSettingsSwitchHint, PageLines.PathInText(folder)));
        hint.Margin = new Thickness(0, 5, 0, 14);
        var block = new StackPanel();
        block.Children.Add(row);
        block.Children.Add(hint);
        return block;
    }

    /// The judge of done in this environment (D-603): on by default, with what a check has cost so far.
    private StackPanel JudgeSwitch(AikoEnvironment environment)
    {
        var toggle = new ToggleButton { Style = (Style)FindResource("Switch"), VerticalAlignment = VerticalAlignment.Center, IsChecked = !environment.JudgeOff };
        toggle.Checked += (_, _) => TurnJudge(environment.Name, on: true);
        toggle.Unchecked += (_, _) => TurnJudge(environment.Name, on: false);
        var row = new DockPanel { Height = 28 };
        DockPanel.SetDock(toggle, Dock.Right);
        row.Children.Add(toggle);
        row.Children.Add(RowName(Strings.JudgeSwitch));
        var words = Strings.JudgeSwitchHint;
        if (OfficeJudge.AverageCost(File.Exists(ThisComputer.Folders.JudgeLog) ? File.ReadAllText(ThisComputer.Folders.JudgeLog) : null) is { } cost)
        {
            words += " " + string.Format(Strings.JudgeCostHint, "$" + cost.Average.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), cost.Runs);
        }

        var hint = Hint(words);
        hint.Margin = new Thickness(0, 5, 0, 14);
        return new StackPanel { Children = { row, hint } };
    }

    private void TurnJudge(string environment, bool on)
    {
        if (_filling)
        {
            return;
        }

        var settings = _editor.Current;
        _editor.Commit(settings with { Environments = [.. settings.Environments.Select(e => e.Name == environment ? e with { JudgeOff = !on } : e)] }, $"judge {(on ? "on" : "off")}");
    }

    private void TurnOffice(string environment, bool on)
    {
        if (_filling)
        {
            return;
        }

        _editor.Commit(OfficeConsent.Turn(_editor.Current, environment, on, ThisComputer.Platform, Home), $"office {(on ? "on" : "off")}");
    }

    /// "How many cards you take a day here", and with other environments the sum of the norms, by
    /// the same rule the agent tools count it with (OfficeFolders.Others, OfficeDisk.ReadOthers).
    private static string NormHint(AikoEnvironment environment, EnvironmentSettings settings, OfficeData office)
    {
        var others = OfficeDisk.ReadOthers(OfficeFolders.Others(settings, environment), OfficeStore.Today).Select(o => o.Office);
        var load = OfficeDay.Load(office, others);
        return load.HasOthers
            ? Strings.OfficeSettingsNormHint + " " + string.Format(Strings.OfficeSettingsNormBoth, load.BothNorm)
            : Strings.OfficeSettingsNormHint;
    }

    private void WireNorm()
    {
        if (_normWired)
        {
            return;
        }

        _normWired = true;
        _norm.Style = (Style)FindResource("NameBox");
        _norm.Padding = new Thickness(0);
        _norm.KeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Open))
            {
                CommitNorm();
                e.Handled = true;
            }
        };
        _norm.LostKeyboardFocus += (_, _) => CommitNorm();
    }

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
        if (int.TryParse(_norm.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var norm) && norm != office.Office.DailyNorm
            && office.Change(o => OfficeDay.SetDailyNorm(o, norm)) is { Done: false } result)
        {
            // The settings stand outside the scene of the Office, so the trouble with the files is
            // said here, before FillOffice makes a new store that no longer knows it.
            refused = OfficeLook.Refusal(result) ?? office.Trouble ?? Strings.OfficeBusy;
        }

        _norm.Text = office.Office.DailyNorm.ToString(CultureInfo.InvariantCulture);
        if (Current is { } environment)
        {
            FillOffice(environment, _editor.Current);
        }

        if (refused is not null)
        {
            ShowNote(refused);
        }

        _committing = false;
    }

    private PixelBorder CopyList(IReadOnlyList<OfficeBackup> backups)
    {
        var list = new StackPanel();
        var shown = _allCopies ? backups : backups.Take(CopiesShown).ToList();
        foreach (var backup in shown)
        {
            list.Children.Add(CopyRow(backup));
        }

        if (!_allCopies && backups.Count > CopiesShown)
        {
            var more = Row(new TextBlock { Text = string.Format(Strings.OfficeSettingsMore, backups.Count - CopiesShown), Style = (Style)FindResource("RowHint"), Foreground = Tokens.Brush("QuietText") }, null, chosen: false);
            more.MouseLeftButtonUp += (_, _) =>
            {
                _allCopies = true;
                Fill();
            };
            list.Children.Add(more);
        }

        return new PixelBorder
        {
            BorderBrush = Tokens.Brush("Hairline"),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 8, 0, 0),
            Child = list,
        };
    }

    private Grid CopyRow(OfficeBackup backup)
    {
        var chosen = backup == _picked;
        var when = new TextBlock { Text = CopyLabel(backup), Style = (Style)FindResource("RowHint"), Foreground = Tokens.Brush(chosen ? "Ink" : "Muted"), TextWrapping = TextWrapping.NoWrap };
        var cards = CardsIn(backup) is { } count
            ? new TextBlock { Text = OfficeLook.Cards(count), Style = (Style)FindResource("RowNote"), Foreground = Tokens.Brush("QuietText"), VerticalAlignment = VerticalAlignment.Center }
            : null;
        var row = Row(when, cards, chosen);
        row.MouseLeftButtonUp += (_, _) =>
        {
            _picked = backup;
            Fill();
        };
        return row;
    }

    /// One line of the list of copies: brighter words under the mouse (D-540), raised when chosen.
    private static Grid Row(TextBlock text, TextBlock? aside, bool chosen)
    {
        var line = new DockPanel { Margin = new Thickness(10, 4, 10, 4) };
        if (aside is not null)
        {
            DockPanel.SetDock(aside, Dock.Right);
            line.Children.Add(aside);
        }

        line.Children.Add(text);
        var row = new Grid { Background = chosen ? Tokens.Brush("Raised") : Brushes.Transparent, Cursor = Cursors.Hand };
        row.Children.Add(line);
        Hover.On(row);
        return row;
    }

    /// "today, 09:00", "yesterday, 09:00", "21 ноября, 09:00": the day of the copy and the time it
    /// was made.
    private string CopyLabel(OfficeBackup backup)
    {
        var culture = OfficeLook.Culture;
        var russian = Strings.Language == StringLanguage.Russian;
        var made = MadeAt(backup);
        var time = made is { } at
            ? (russian ? at.ToString("HH:mm", culture) : at.ToString("h:mm tt", culture).ToLowerInvariant())
            : null;
        var today = OfficeStore.Today;
        var day = backup.Day == today ? Strings.OfficeTodayAt
            : backup.Day == today.AddDays(-1) ? Strings.OfficeYesterday
            : null;
        if (day is not null)
        {
            return time is null ? string.Format(day, "").TrimEnd(',', ' ') : string.Format(day, time);
        }

        var date = backup.Day.ToString(russian ? "d MMMM" : "MMMM d", culture);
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
        }

        Fill();
        ShowNote(restored ? string.Format(Strings.OfficeSettingsRestored, label) : Strings.OfficeBusy);
    }

    /// A label of the block in the style of the labels beside it: no tone of its own.
    private TextBlock Label(string text, double top) => new()
    {
        Text = text,
        Style = (Style)FindResource("SectionLabel"),
        Margin = new Thickness(0, top, 0, 6),
    };

    /// The name of a row, as «Every other folder opens here» in the column beside it.
    private TextBlock RowName(string text) => new() { Text = text, Style = (Style)FindResource("RowName"), TextWrapping = TextWrapping.Wrap };

    private TextBlock Hint(string text) => new() { Text = text, Style = (Style)FindResource("RowHint"), Foreground = Tokens.Brush("QuietText") };
}
