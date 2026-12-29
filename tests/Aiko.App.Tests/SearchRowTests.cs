using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App.Tests;

/// A row of the search in the look of the Plan (Cyberlution): the title wraps and takes all the room,
/// the deck stands in a column of at most 132 with its name cut and its icon kept, on the first line of
/// the title, and the date stands at the right.
public sealed class SearchRowTests
{
    private const string Long = "Перевести дашборд и расход на новый вид и проверить все состояния экрана в двух языках";

    [Fact]
    public void A_long_title_wraps_and_the_deck_keeps_to_its_column() => Window.Run(() =>
    {
        var look = new SearchLook(new PlanLook([]));
        var item = new SearchItem(new SearchKey(SearchGroup.Cards, "Aiko", "760"), [new Aiko.Core.Terminal.TextPart(Long, false)], null, null, "AIKO", null, Horizon.Later, null, DateTimeOffset.Now);
        var row = look.Row(item, "Garden Planning And Watering", "на неделе", lit: true, selected: false);
        var frame = new Border { Width = 600, Child = row };
        frame.Measure(new Size(600, double.PositiveInfinity));
        frame.Arrange(new Rect(0, 0, 600, frame.DesiredSize.Height));

        var title = Window.All<TextBlock>(row).First(text => text.Text == Long || string.Concat(text.Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text)) == Long);
        Assert.Equal(TextWrapping.Wrap, title.TextWrapping);
        Assert.True(title.ActualHeight > title.LineHeight * 1.5, "the long title goes on in a second line");
        var deck = Window.All<TextBlock>(row).First(text => text.Text.StartsWith("Garden", StringComparison.Ordinal));
        Assert.True(((FrameworkElement)deck.Parent).ActualWidth <= 132, "the deck keeps to a column of 132");
        Assert.Equal(TextTrimming.CharacterEllipsis, deck.TextTrimming);
        Assert.Equal(title.TranslatePoint(new Point(0, 0), row).Y, deck.TranslatePoint(new Point(0, 0), row).Y, 1);
        var when = Window.All<TextBlock>(row).Single(text => text.Text == "на неделе");
        Assert.True(when.ActualWidth >= when.DesiredSize.Width - 1, "when is never cut");
    });

    [Fact]
    public void In_a_narrow_row_the_deck_gives_way_before_the_title() => Window.Run(() =>
    {
        var look = new SearchLook(new PlanLook([]));
        var item = new SearchItem(new SearchKey(SearchGroup.Releases, "Aiko", "12"), [new Aiko.Core.Terminal.TextPart("Better Maps for Quiet Harbours", false)], null, "6/6", "AIKO", null, null, null, null);
        var row = look.Row(item, "Paper Boat Racing", "декабрь", lit: true, selected: false);
        var frame = new Border { Width = 330, Child = row };
        frame.Measure(new Size(330, double.PositiveInfinity));
        frame.Arrange(new Rect(0, 0, 330, frame.DesiredSize.Height));

        var title = Window.All<TextBlock>(row).First(text => string.Concat(text.Inlines.OfType<System.Windows.Documents.Run>().Select(r => r.Text)).StartsWith("Better", StringComparison.Ordinal));
        var deck = Window.All<TextBlock>(row).First(text => text.Text.StartsWith("Paper", StringComparison.Ordinal));
        Assert.True(((FrameworkElement)title.Parent).ActualWidth >= 2 * ((FrameworkElement)deck.Parent).ActualWidth - 1, "the column of the title keeps twice the room of the deck");
    });

    /// Under 160 for the title and the place the words of the title would break in the middle: the deck
    /// keeps its icon, and a conversation, which has none, gives its place to the title.
    [Theory]
    [InlineData(SearchGroup.Cards, 14)]
    [InlineData(SearchGroup.Conversations, 0)]
    public void In_the_narrowest_row_only_the_icon_of_the_deck_is_left(SearchGroup group, double left) => Window.Run(() =>
    {
        var look = new SearchLook(new PlanLook([]));
        var item = new SearchItem(new SearchKey(group, "Aiko", "12"), [new Aiko.Core.Terminal.TextPart("Better maps", false)], null, null, "AIKO", null, null, null, null);
        var row = Window.Laid(look.Row(item, "Paper Boat Racing", "позже", lit: true, selected: false), 200);

        var part = Window.All<TitleAndPlace>(row).Single();
        var place = LayoutInformation.GetLayoutSlot((FrameworkElement)part.Children[1]);
        Assert.Equal(left, place.Width);
        Assert.Equal(part.ActualWidth - (left > 0 ? left + 10 : 0), LayoutInformation.GetLayoutSlot((FrameworkElement)part.Children[0]).Width, 1);
        Assert.Empty(Window.Broken(row));
    });

    [Fact]
    public void A_shipped_release_says_so_where_the_others_say_their_month()
    {
        SearchItem Release(DateTimeOffset? shipped) =>
            new(new SearchKey(SearchGroup.Releases, "Aiko", "12"), [new Aiko.Core.Terminal.TextPart("Harness for two", false)], null, "6/6", "AIKO", null, null, null, shipped);

        Assert.Equal(Strings.SearchShipped, OfficeSearchView.When(Release(DateTimeOffset.Now)));
        Assert.Equal(Strings.SearchLater, OfficeSearchView.When(Release(null)));
    }
}
