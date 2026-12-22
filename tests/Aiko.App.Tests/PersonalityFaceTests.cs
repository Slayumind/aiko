using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core;

namespace Aiko.App.Tests;

/// The face at the title of her page is another one after each change of her temperament.
public sealed class PersonalityFaceTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_new_temperament_brings_another_face() => Window.Run(() =>
    {
        var page = Window.Laid(new PersonalityPage(new EnvironmentsEditor()));
        var face = Window.All<ChibiFace>(page).Single();
        var before = face.Face;

        Pick(page, Strings.TemperamentBright);
        Assert.NotEqual(before, face.Face);

        before = face.Face;
        Pick(page, Strings.TemperamentQuiet);
        Assert.NotEqual(before, face.Face);
    });

    /// A click on the word of the choice, as the mouse gives it.
    private static void Pick(PersonalityPage page, string word)
    {
        var text = Window.All<TextBlock>(page).First(text => text.Text.Contains(word, StringComparison.Ordinal));
        ((Border)text.Parent).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = System.Windows.UIElement.MouseLeftButtonUpEvent });
    }
}
