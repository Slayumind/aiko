using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace Aiko.App.Tests;

/// The title of a card or a release is a head of the set while it rests; the field under it takes
/// the keys, and shows itself while it has them or while nothing is written yet.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class HeadedTitleTests
{
    [Fact]
    public void A_title_at_rest_is_a_head_of_its_own_case() => Window.Run(() =>
    {
        var (field, place) = Titled("Check the new look");

        var head = Assert.Single(Window.All<Head>(place));
        Assert.Equal(Visibility.Visible, head.Visibility);
        Assert.Equal("Check the new look", head.Text);
        Assert.True(head.Plain);
        Assert.Equal(0, field.Opacity);
    });

    [Fact]
    public void An_empty_title_shows_its_field() => Window.Run(() =>
    {
        var (field, place) = Titled("");

        Assert.Equal(Visibility.Collapsed, Assert.Single(Window.All<Head>(place)).Visibility);
        Assert.Equal(1, field.Opacity);
    });

    [Fact]
    public void A_title_being_edited_shows_its_field() => Window.Run(() =>
    {
        var (field, place) = Titled("Check the new look");
        using var window = new HwndSource(new HwndSourceParameters("title", 400, 200) { WindowStyle = 0 }) { RootVisual = place };

        Keyboard.Focus(field);

        Assert.Equal(Visibility.Collapsed, Assert.Single(Window.All<Head>(place)).Visibility);
        Assert.Equal(1, field.Opacity);
    });

    private static (TextBox Field, FrameworkElement Place) Titled(string text)
    {
        var field = new TextBox { Text = text };
        return (field, Window.Laid(DocumentParts.Headed(field, field), 400));
    }
}
