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
    public void Every_step_has_one_key_that_leads_on()
    {
        static IReadOnlyList<KeyPair> Pairs(System.Text.Json.JsonElement list) =>
            [.. list.EnumerateArray().Select(pair => new KeyPair(pair[0].GetString()!, "", Enum.Parse<KeyTone>(pair[1].GetString()!)))];

        foreach (var row in SpecCases.Json("checklist-keys").GetProperty("line").EnumerateArray())
        {
            Assert.Equal(
                Pairs(row.GetProperty("line")).Select(pair => (pair.Key, pair.Tone)),
                ChecklistKeys.Line(Pairs(row.GetProperty("answers"))).Select(pair => (pair.Key, pair.Tone)));
        }
    }

    [Fact]
    public void The_line_of_a_field_has_only_the_keys_that_act_there()
    {
        foreach (var row in SpecCases.Json("checklist-keys").GetProperty("field").EnumerateArray())
        {
            string[] Keys(string name) => [.. row.GetProperty(name).EnumerateArray().Select(key => key.GetString()!)];
            var line = Keys("line").Select(key => new KeyPair(key, "")).ToList();
            Assert.Equal(Keys("shown"), ChecklistKeys.InField(line, row.GetProperty("empty").GetBoolean()).Select(pair => pair.Key));
        }
    }

    [Fact]
    public void The_last_page_has_one_action()
    {
        foreach (var row in SpecCases.Json("checklist-keys").GetProperty("start").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("verb").GetString(), ChecklistKeys.Start(row.GetProperty("office").GetBoolean()).Verb);
        }
    }

    [Fact]
    public void A_step_says_its_number_and_whether_it_can_wait()
    {
        foreach (var row in SpecCases.Json("checklist-keys").GetProperty("notes").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("note").GetString(), ChecklistKeys.StepNote(Enum.Parse<ChecklistItem>(row.GetProperty("item").GetString()!)));
        }
    }

    [Fact]
    public void The_step_of_the_accounts_names_who_can_wait_and_who_is_connected()
    {
        foreach (var row in SpecCases.Json("checklist-keys").GetProperty("accounts").EnumerateArray())
        {
            IReadOnlyList<AgentDescription> Agents(string name) => [.. row.GetProperty(name).EnumerateArray().Select(id => AgentCatalog.Find(id.GetString()!)!)];
            var claude = row.GetProperty("claude").GetBoolean();
            Assert.Equal(row.GetProperty("note").GetString(), ChecklistKeys.AccountsNote(claude, Agents("later")));
            Assert.Equal(row.GetProperty("status").GetString(), ChecklistKeys.AccountsStatus(claude, Agents("connected")));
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
