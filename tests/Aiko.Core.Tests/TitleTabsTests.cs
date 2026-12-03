using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// The tabs of the title bar shrink by the rows of spec/cases/title-tabs (D-535).
public class TitleTabsTests
{
    [Fact]
    public void Every_width_gives_the_form_of_the_cases()
    {
        foreach (var row in SpecCases.Json("title-tabs").GetProperty("forms").EnumerateArray())
        {
            var form = TitleTabs.FormFor(row.GetProperty("width").GetDouble());
            Assert.True(form.ToString() == row.GetProperty("form").GetString(), $"{row.GetRawText()} gave {form}");
        }
    }

    [Fact]
    public void Every_name_shows_the_label_of_the_cases()
    {
        foreach (var row in SpecCases.Json("title-tabs").GetProperty("labels").EnumerateArray())
        {
            var form = Enum.Parse<TitleTabForm>(row.GetProperty("form").GetString()!);
            var label = TitleTabs.Label(row.GetProperty("name").GetString()!, form);
            Assert.True(label == row.GetProperty("label").GetString(), $"{row.GetRawText()} gave '{label}'");
        }
    }

    [Fact]
    public void Only_the_widest_form_shows_the_words_of_the_sections()
    {
        foreach (var row in SpecCases.Json("title-tabs").GetProperty("words").EnumerateArray())
        {
            var form = Enum.Parse<TitleTabForm>(row.GetProperty("form").GetString()!);
            Assert.Equal(row.GetProperty("words").GetBoolean(), TitleTabs.SectionWords(form));
        }
    }
}
