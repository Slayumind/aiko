using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

public partial class PrivacyPage : UserControl, IKeyedPage, IHeadedPage
{
    private const string PrivacyDoc = "https://github.com/Slayumind/aiko/blob/main/PRIVACY.md";

    private AppSettings _settings = SettingsStore.Load();

    /// Filling the controls raises their events, and those events save. See GeneralPage.
    private bool _filling;

    public PrivacyPage()
    {
        InitializeComponent();
        DocPair.Content = Keys.Pair(SettingsKeys.OpenPrivacy, OpenPrivacyDoc);
        ShowReset(done: false);
        Fill();
    }

    public PageKeys Keys { get; } = new();

    Head IHeadedPage.Head => Heading;

    /// Raised after a change was saved, so the navigation can redraw its line under the item.
    public event Action? Saved;

    private void Fill()
    {
        _filling = true;

        CheckUpdates.IsChecked = _settings.CheckUpdates;
        SendStats.IsChecked = _settings.SendStats;
        ShowLedger();

        _filling = false;
    }

    /// The list of fields is always there. Off, it is dimmed, and the line under it says what goes
    /// with the two switches as they are (CountQuery.SentNow): a person deciding needs to see the list before they decide, and a list
    /// that only appears after the answer is a list nobody read.
    private void ShowLedger()
    {
        var on = SendStats.IsChecked == true;

        Ledger.Opacity = on ? 1.0 : Tokens.Get<double>("OffOpacity");
        var now = CountQuery.SentNow(CheckUpdates.IsChecked == true, on);
        SentNow.Text = now ?? string.Empty;
        SentNow.Visibility = now is null ? Visibility.Collapsed : Visibility.Visible;
        ResetPair.Content = Keys.Pair(SettingsKeys.ResetId(on), ResetId);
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

    private void OnUpdatesChanged(object sender, RoutedEventArgs e)
    {
        ShowLedger();
        Save(settings => settings with { CheckUpdates = CheckUpdates.IsChecked == true });
    }

    /// Answering here counts as answering the wizard's question: somebody who found the switch
    /// themselves should not be asked about it again.
    private void OnStatsChanged(object sender, RoutedEventArgs e)
    {
        ShowLedger();
        ShowReset(done: false);
        Save(settings => settings with { SendStats = SendStats.IsChecked == true, PrivacyAsked = true });
    }

    private void ResetId()
    {
        UpdateRun.ForgetIdentity();
        ShowReset(done: true);
    }

    /// What the reset does, or that it is done.
    private void ShowReset(bool done)
    {
        ResetLine.Text = done ? Strings.ResetInstallIdDone : Strings.ResetInstallIdWhat;
        ResetLine.Foreground = Tokens.Brush(done ? "Positive" : "QuietText");
    }

    private void OpenPrivacyDoc() =>
        Process.Start(new ProcessStartInfo(PrivacyDoc) { UseShellExecute = true });
}
