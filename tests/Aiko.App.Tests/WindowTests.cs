using System.Windows;
using System.Windows.Controls;

namespace Aiko.App.Tests;

/// What the tests of the window stand on.
public sealed class WindowTests
{
    [Fact]
    public void A_window_of_a_test_is_as_large_as_it_asks_on_any_screen() => Window.Run(() => Window.Behind(() =>
    {
        var page = new Border();
        var window = new System.Windows.Window
        {
            Left = -20000,
            Top = -20000,
            Width = 12000,
            Height = 9000,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Content = page,
        };
        try
        {
            Window.ShowWhole(window);
            window.UpdateLayout();

            Assert.Equal(new Size(12000, 9000), page.RenderSize);
        }
        finally
        {
            window.Close();
        }
    }));
}
