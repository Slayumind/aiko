using System.Windows.Automation;
using System.Windows.Controls;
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
        var before = face.Mood;

        Pick(page, Strings.TemperamentBright);
        Assert.NotEqual(before, face.Mood);

        before = face.Mood;
        Pick(page, Strings.TemperamentQuiet);
        Assert.NotEqual(before, face.Mood);
    });

    /// A click on the word of the choice, as the mouse or the keyboard gives it.
    private static void Pick(PersonalityPage page, string word)
    {
        var stop = Window.All<Button>(page).First(button => AutomationProperties.GetName(button) == word);
        stop.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }
}
