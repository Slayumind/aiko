using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;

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
            Text = ShortPath(folder),
            Style = (Style)FindResource("RowNote"),
            Foreground = Tokens.Brush("Ink"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var chip = new PixelBorder
        {
            Background = Tokens.Brush("Raised"),
            Height = 18,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = Strings.Office, Style = (Style)FindResource("ChipText"), VerticalAlignment = VerticalAlignment.Center },
        };

        // The chip stands right after the path; a long path is cut before the chip goes.
        var line = new DockPanel { Height = 28, HorizontalAlignment = HorizontalAlignment.Left };
        DockPanel.SetDock(chip, Dock.Right);
        line.Children.Add(chip);
        line.Children.Add(path);
        return new Border
        {
            Background = Tokens.Brush("HoverLayer"),
            Padding = new Thickness(10, 4, 4, 4),
            Margin = new Thickness(0, 0, 0, 4),
            ToolTip = Strings.OfficeSettingsPinnedTip,
            Child = line,
        };
    }

    private void FillOffice(AikoEnvironment environment, EnvironmentSettings settings)
    {
        OfficeBlock.Children.Clear();
        if (environment.OfficeFolder is null)
        {
            _office = null;
            return;
        }

        _office = new OfficeStore(environment, Dispatcher);
        WireNorm();

        OfficeBlock.Children.Add(Label(Strings.OfficeSettingsSection, "Ink", top: 0));
        OfficeBlock.Children.Add(Label(Strings.OfficeSettingsNorm, "Muted", top: 0));
        if (!_norm.IsKeyboardFocusWithin)
        {
            _norm.Text = _office.Office.DailyNorm.ToString(CultureInfo.InvariantCulture);
        }

        (_norm.Parent as Panel)?.Children.Remove(_norm);
        var hint = Hint(NormHint(environment, settings, _office.Office.DailyNorm));
        hint.Margin = new Thickness(10, 0, 0, 0);
        hint.VerticalAlignment = VerticalAlignment.Center;
        var normRow = new DockPanel();
        DockPanel.SetDock(_norm, Dock.Left);
        normRow.Children.Add(_norm);
        normRow.Children.Add(hint);
        OfficeBlock.Children.Add(normRow);

        OfficeBlock.Children.Add(Label(Strings.OfficeSettingsCopies, "Muted", top: 16));
        OfficeBlock.Children.Add(Hint(Strings.OfficeSettingsCopiesHint));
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

        var restore = new Button
        {
            Style = (Style)FindResource("SmallButton"),
            Margin = new Thickness(0, 8, 0, 0),
            IsEnabled = _picked is not null,
            ToolTip = Strings.OfficeSettingsRestoreTip,
            Content = RestoreFace(_picked is not null),
        };
        ToolTipService.SetShowOnDisabled(restore, true);
        restore.Click += (_, _) => RestorePicked();
        OfficeBlock.Children.Add(restore);

        var archive = Hint(string.Format(Strings.OfficeSettingsArchive, OfficeLook.Cards(_office.Archive.Cards.Count)));
        archive.Margin = new Thickness(0, 8, 0, 0);
        OfficeBlock.Children.Add(archive);
    }

    /// "How many cards you take a day here", and with two environments the sum of both norms.
    private static string NormHint(AikoEnvironment environment, EnvironmentSettings settings, int norm)
    {
        if (settings.Environments.Count < 2)
        {
            return Strings.OfficeSettingsNormHint;
        }

        var both = norm + settings.Environments
            .Where(e => e.Name != environment.Name && e.OfficeFolder is not null)
            .Sum(e => NormOf(e.OfficeFolder!));
        return Strings.OfficeSettingsNormHint + " " + string.Format(Strings.OfficeSettingsNormBoth, both);
    }

    private static int NormOf(string folder)
    {
        try
        {
            var path = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
            return File.Exists(path) ? OfficeFile.ReadOffice(File.ReadAllText(path)).Value.DailyNorm : OfficeData.DefaultDailyNorm;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return OfficeData.DefaultDailyNorm;
        }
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
            if (e.Key == Key.Enter)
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
        if (int.TryParse(_norm.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var norm) && norm != office.Office.DailyNorm)
        {
            office.Change(o => OfficeDay.SetDailyNorm(o, norm));
        }

        _norm.Text = office.Office.DailyNorm.ToString(CultureInfo.InvariantCulture);
        if (Current is { } environment)
        {
            FillOffice(environment, _editor.Current);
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

    /// One line of the list of copies: a light layer under the mouse, a raised one when chosen.
    private static Grid Row(TextBlock text, TextBlock? aside, bool chosen)
    {
        var hover = new Border { Background = Tokens.Brush("HoverLayer"), Opacity = 0 };
        var line = new DockPanel { Margin = new Thickness(10, 4, 10, 4) };
        if (aside is not null)
        {
            DockPanel.SetDock(aside, Dock.Right);
            line.Children.Add(aside);
        }

        line.Children.Add(text);
        var row = new Grid { Background = chosen ? Tokens.Brush("Raised") : Brushes.Transparent, Cursor = Cursors.Hand };
        row.Children.Add(hover);
        row.Children.Add(line);
        row.MouseEnter += (_, _) => hover.BeginAnimation(OpacityProperty, Motion.To(1, Motion.Or0(Motion.Hover), Motion.Standard));
        row.MouseLeave += (_, _) => hover.BeginAnimation(OpacityProperty, Motion.To(0, Motion.Or0(Motion.Hover), Motion.Standard));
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
        var day = backup.Day == today ? Strings.OfficeSettingsToday
            : backup.Day == today.AddDays(-1) ? Strings.OfficeSettingsYesterday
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
        office.Restore(backup);
        CopyCards.Clear();
        _picked = null;
        Fill();
        ShowNote(string.Format(Strings.OfficeSettingsRestored, label));
    }

    private StackPanel RestoreFace(bool enabled)
    {
        var face = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = Glyph.Draw("rotate-left", GlyphSize.Small, enabled ? "Ink" : "QuietText");
        icon.Margin = new Thickness(0, 0, 8, 0);
        face.Children.Add(icon);
        face.Children.Add(new TextBlock { Text = Strings.OfficeSettingsRestore, VerticalAlignment = VerticalAlignment.Center, Foreground = Tokens.Brush(enabled ? "Ink" : "QuietText") });
        return face;
    }

    private TextBlock Label(string text, string tone, double top) => new()
    {
        Text = text,
        Style = (Style)FindResource("SectionLabel"),
        Foreground = Tokens.Brush(tone),
        Margin = new Thickness(0, top, 0, 6),
    };

    private TextBlock Hint(string text) => new() { Text = text, Style = (Style)FindResource("RowHint"), Foreground = Tokens.Brush("QuietText") };
}
