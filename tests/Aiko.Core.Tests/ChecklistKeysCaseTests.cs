using Aiko.Core.Series;

namespace Aiko.Core.Tests;

/// The checklist of the first run by the rows of spec/cases/checklist-keys (AIKO-664).
public class ChecklistKeysCaseTests
{
    [Fact]
    public void Every_state_has_its_sign()
    {
        foreach (var row in SpecCases.Json("checklist-keys").GetProperty("signs").EnumerateArray())
        {
            var state = Enum.Parse<ItemState>(row.GetProperty("state").GetString()!);
            var sign = row.GetProperty("sign").GetString() is { } name ? Enum.Parse<StateSign>(name) : (StateSign?)null;
            Assert.Equal(sign, ChecklistKeys.SignOf(state));
        }
    }

    [Fact]
    public void The_line_finishes_only_with_every_answer()
    {
        foreach (var row in SpecCases.Json("checklist-keys").GetProperty("line").EnumerateArray())
        {
            var keys = ChecklistKeys.Line(row.GetProperty("canFinish").GetBoolean()).Select(pair => pair.Key);
            Assert.Equal(row.GetProperty("keys").EnumerateArray().Select(key => key.GetString()!), keys);
        }
    }

    [Fact]
    public void A_verb_starts_with_a_small_letter()
    {
        foreach (var row in SpecCases.Json("checklist-keys").GetProperty("verbs").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("verb").GetString(), ChecklistKeys.Verb(row.GetProperty("words").GetString()!));
        }
    }
}
