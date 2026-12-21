using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;

namespace Aiko.App.Tests;

/// A decision in the panel in the look of a card and a release (Cyberlution): a quiet line «deck ·
/// решение D-…» and the title as a small head in its own case, through DocumentParts.Headed.
public sealed class DecisionPageTests
{
    [Fact]
    public void The_place_names_the_deck_of_the_decision() =>
        Assert.Equal("Aiko · " + string.Format(CultureInfo.CurrentCulture, Strings.OfficeWindowDecision, "D-628"), OfficeDecisionPage.Place("Aiko", "Personal", "D-628"));

    [Fact]
    public void Without_a_deck_the_place_names_the_environment() =>
        Assert.StartsWith("Personal · ", OfficeDecisionPage.Place(null, "Personal", "D-628"));

    [Fact]
    public void The_title_is_a_small_head_in_its_own_case() => Window.Run(() =>
    {
        var title = OfficeDecisionPage.Title("Windows draw the bars of the new look");

        var head = Assert.Single(Window.All<Head>(title));
        Assert.True(head.Plain);
        Assert.True(head.Small);
        Assert.Equal("Windows draw the bars of the new look", head.Text);
        Assert.Equal(Visibility.Visible, head.Visibility);
    });
}
