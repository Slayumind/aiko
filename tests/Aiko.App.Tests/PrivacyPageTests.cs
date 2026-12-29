using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

/// The page "Privacy": what leaves the computer, and the reset of the ID.
public sealed class PrivacyPageTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void The_list_is_there_before_the_yes() => Window.Run(() =>
    {
        SettingsStore.Change(settings => settings with { SendStats = false });
        var page = Window.Laid(new PrivacyPage());

        Assert.Equal(12, page.Ledger.Children.Count);
        Assert.Equal(Tokens.Get<double>("OffOpacity"), page.Ledger.Opacity);

        page.SendStats.IsChecked = true;
        Assert.Equal(1, page.Ledger.Opacity);
        Assert.True(SettingsStore.Load() is { SendStats: true, PrivacyAsked: true });
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void The_line_under_the_list_says_what_goes_now(bool updates, bool stats) => Window.Run(() =>
    {
        void Says(PrivacyPage page)
        {
            var now = CountQuery.SentNow(updates, stats);
            Assert.Equal(now ?? "", page.SentNow.Text);
            Assert.Equal(now is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible, page.SentNow.Visibility);
        }

        SettingsStore.Change(settings => settings with { CheckUpdates = updates, SendStats = stats });
        Says(Window.Laid(new PrivacyPage()));

        SettingsStore.Change(settings => settings with { CheckUpdates = !updates, SendStats = !stats });
        var turned = Window.Laid(new PrivacyPage());
        turned.CheckUpdates.IsChecked = updates;
        turned.SendStats.IsChecked = stats;
        Says(turned);
    });

    [Fact]
    public void The_reset_makes_a_new_value_and_says_so_until_the_choice_changes() => Window.Run(() =>
    {
        SettingsStore.Change(settings => settings with { SendStats = true });
        var before = InstallId.Current();
        var page = Window.Laid(new PrivacyPage());
        Assert.Equal(Strings.ResetInstallIdWhat, page.ResetLine.Text);

        Click(page, SettingsKeys.ResetId(true));
        Assert.Equal(Strings.ResetInstallIdDone, page.ResetLine.Text);
        Assert.NotEqual(before, InstallId.Current());

        page.SendStats.IsChecked = false;
        Assert.Equal(Strings.ResetInstallIdWhat, page.ResetLine.Text);
    });

    [Fact]
    public void With_no_statistics_there_is_no_ID_to_reset() => Window.Run(() =>
    {
        SettingsStore.Change(settings => settings with { SendStats = false });
        var page = Window.Laid(new PrivacyPage());

        Click(page, SettingsKeys.ResetId(false));
        Assert.Equal(Strings.ResetInstallIdWhat, page.ResetLine.Text);
    });

    private static void Click(PrivacyPage page, KeyPair pair)
    {
        var drawn = Window.All<TextBlock>(page).First(text => text.Text == pair.Verb);
        ((Border)((StackPanel)drawn.Parent).Parent).RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
        {
            RoutedEvent = System.Windows.UIElement.MouseLeftButtonUpEvent,
        });
    }
}
