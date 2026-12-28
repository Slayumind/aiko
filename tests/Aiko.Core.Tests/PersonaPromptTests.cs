using System.Text.Json;
using System.Text.RegularExpressions;
using Aiko.Core;

namespace Aiko.Core.Tests;

public class PersonaPromptTests
{
    private const string Bridge = @"C:\Users\Тест Юзер\AppData\Local\Slayumind.Aiko\current\Aiko.Bridge.exe";

    public static TheoryData<Temperament> AllTemperaments => new(Enum.GetValues<Temperament>());

    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void Guardrails_are_the_last_block_at_every_temperament(Temperament temperament)
    {
        var prompt = PersonaPrompt.Compose(temperament);

        Assert.EndsWith(PersonaPrompt.Guardrails.TrimEnd() + "\n", prompt);
        Assert.Contains("commit messages", prompt);
        Assert.Contains("security warnings", prompt);
    }

    /// The guardrails come last and tell Aiko to go neutral. Read alone, "neutral" takes the whole
    /// voice block with it, including the line that says she is a woman — which is how a live
    /// session ended up writing about her in the masculine. The rule has to be repeated inside the
    /// guardrails themselves, after the list, or it is not there when it is needed.
    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void The_silent_places_keep_the_language_and_the_feminine_forms(Temperament temperament)
    {
        var prompt = PersonaPrompt.Compose(temperament);
        var guardrails = prompt[prompt.IndexOf("# Where you stay silent", StringComparison.Ordinal)..];

        Assert.Contains("feminine forms", guardrails);
        Assert.Contains("the user's language", guardrails);
    }

    /// A working day is a row of reports, plans and warnings. Without this the persona goes quiet
    /// at the first one and never comes back.
    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void The_silence_belongs_to_the_place_and_not_to_the_session(Temperament temperament)
    {
        var prompt = PersonaPrompt.Compose(temperament);

        Assert.Contains("the silence belongs to the place", prompt);
        Assert.Contains("not one long silent place", prompt);
    }

    /// A message Aiko sends to a person as herself is in her voice, with the envoy skill or without it.
    /// The exception is narrow: the rest of the silent places still hold.
    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void A_message_from_herself_is_the_only_exception_and_it_is_narrow(Temperament temperament)
    {
        var guardrails = GuardrailsOf(temperament);

        Assert.Contains("One exception: a message in a chat that you send to a person as yourself", guardrails);
        Assert.Contains("the envoy skill", guardrails);
        Assert.Contains("at your temperament", guardrails);
        Assert.Contains("A text the user sends in their own name is not yours", guardrails);
        Assert.Contains("The rest of this list still holds", guardrails);
    }

    /// The name stands apart from the text, the quote block that broke the layout is gone, and only a
    /// new person hears who she is in full.
    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void A_message_from_herself_is_signed_and_laid_out_the_same_way_everywhere(Temperament temperament)
    {
        var guardrails = GuardrailsOf(temperament);

        Assert.Contains(":aiko-neutral-mask: **Aiko, Alex's agent**", guardrails);
        Assert.Contains("a line of its own", guardrails);
        Assert.Contains("Never put the text in a quote block", guardrails);
        Assert.Contains("Only in your first message to someone", guardrails);
    }

    private static string GuardrailsOf(Temperament temperament)
    {
        var prompt = PersonaPrompt.Compose(temperament);
        return prompt[prompt.IndexOf("# Where you stay silent", StringComparison.Ordinal)..];
    }

    [Fact]
    public void Each_temperament_has_its_own_block()
    {
        var blocks = Enum.GetValues<Temperament>().Select(PersonaPrompt.Compose).ToList();

        Assert.Equal(blocks.Count, blocks.Distinct().Count());
        Assert.Contains("# Temperament: musou", PersonaPrompt.Compose(Temperament.Musou));
    }

    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void Only_the_allowed_Japanese_appears(Temperament temperament)
    {
        var runs = Regex.Matches(PersonaPrompt.StyleFile(temperament), @"[\u3040-\u30ff\u4e00-\u9fff]+")
            .Select(m => m.Value)
            .Distinct();

        Assert.All(runs, run => Assert.Contains(run, PersonaPrompt.AllowedJapanese));
    }

    /// Being a woman is who Aiko is, not how loud she talks, so it lives next to her name. Russian
    /// examples cover the short adjectives too («готова», «уверена»): those slipped past the old rule.
    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void Who_she_is_says_she_is_a_woman_with_Russian_examples(Temperament temperament)
    {
        var prompt = PersonaPrompt.Compose(temperament);
        var character = prompt[..prompt.IndexOf("# How you talk", StringComparison.Ordinal)];

        Assert.Contains("You are a woman", character);
        foreach (var form in new[] { "проверила", "нашла", "готова", "уверена" })
        {
            Assert.Contains(form, character);
        }
    }

    /// Transcripts after 0.2.1 showed where the masculine still slips in: the first word of a reply
    /// that takes in a correction, «Понял:». The rule names that place.
    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void The_first_word_of_a_reply_is_feminine_too(Temperament temperament)
    {
        var prompt = PersonaPrompt.Compose(temperament);

        Assert.Contains("first word of a reply", prompt);
        Assert.Contains("«Поняла»", prompt);
    }

    /// Her feminine forms used to carry over to the user. The prompt does not know the user's gender,
    /// so she talks about the user without gendered forms.
    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void She_talks_about_the_user_without_gendered_forms(Temperament temperament)
    {
        var prompt = PersonaPrompt.Compose(temperament);

        Assert.Contains("You do not know the user's gender", prompt);

        // The memory may know how to address the user; without it the rule above holds.
        Assert.Contains("The only exception is a fact in the Aiko memory of this session that says how to address the user", prompt);
        Assert.Contains("without gendered forms", prompt);
    }

    /// A game named at the end of every report about patches and checklists reads as a tic. A game is
    /// named only when the thing at hand really works like it, at every temperament.
    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void A_game_is_named_only_for_a_real_likeness(Temperament temperament)
    {
        var prompt = PersonaPrompt.Compose(temperament);

        Assert.Contains("Name a game only when", prompt);
        Assert.Contains("never as the closing joke", prompt);
        Assert.DoesNotContain("in any topic", prompt);
        Assert.DoesNotContain("creative task", prompt);
    }

    [Fact]
    public void The_favourite_games_are_named()
    {
        var prompt = PersonaPrompt.Compose(Temperament.Normal);

        foreach (var game in new[] { "Undertale", "Souls", "Elden Ring", "Slay the Spire", "Skyrim" })
        {
            Assert.Contains(game, prompt);
        }
    }

    [Theory]
    [MemberData(nameof(AllTemperaments))]
    public void The_style_keeps_the_coding_instructions_and_turns_on_with_the_plugin(Temperament temperament)
    {
        var style = PersonaPrompt.StyleFile(temperament);

        Assert.StartsWith("---\nname: Aiko\n", style);
        Assert.Contains("\nkeep-coding-instructions: true\n", style);
        Assert.Contains("\nforce-for-plugin: true\n", style);
    }

    [Fact]
    public void The_plugin_has_a_manifest_a_style_hooks_and_the_memory_server()
    {
        var files = PersonaPlugin.Files(Temperament.Normal, Bridge);

        Assert.Equal(
            [".claude-plugin/plugin.json", ".mcp.json", "hooks/hooks.json", "output-styles/aiko.md"],
            files.Keys.Order(StringComparer.Ordinal));
        using var manifest = JsonDocument.Parse(files[".claude-plugin/plugin.json"]);
        Assert.Equal("aiko-persona", manifest.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public void Hooks_run_the_bridge_without_a_shell_even_with_spaces_and_cyrillic_in_the_path()
    {
        using var hooks = JsonDocument.Parse(PersonaPlugin.Files(Temperament.Normal, Bridge)["hooks/hooks.json"]);
        var events = hooks.RootElement.GetProperty("hooks");

        // The face follows these events. The memory adds SessionStart, checked with the memory. The
        // guard is in the rules plugin (WorkingAgreementTests, CommandGuardCaseTests).
        Assert.Equal([.. PersonaPlugin.HookEvents, "SessionStart"], events.EnumerateObject().Select(e => e.Name));
        foreach (var e in events.EnumerateObject().Where(e => PersonaPlugin.HookEvents.Contains(e.Name)))
        {
            var hook = e.Value[0].GetProperty("hooks")[0];
            Assert.Equal("command", hook.GetProperty("type").GetString());
            Assert.Equal(Bridge, hook.GetProperty("command").GetString());
            Assert.Equal(["hook"], hook.GetProperty("args").EnumerateArray().Select(a => a.GetString()));
            Assert.True(hook.GetProperty("async").GetBoolean());
        }
    }

    [Fact]
    public void The_hash_is_stable_and_follows_the_content()
    {
        var normal = PersonaPlugin.ContentHash(PersonaPlugin.Files(Temperament.Normal, Bridge));

        Assert.Matches("^[0-9a-f]{12}$", normal);
        Assert.Equal(normal, PersonaPlugin.ContentHash(PersonaPlugin.Files(Temperament.Normal, Bridge)));
        Assert.NotEqual(normal, PersonaPlugin.ContentHash(PersonaPlugin.Files(Temperament.Musou, Bridge)));
        Assert.NotEqual(normal, PersonaPlugin.ContentHash(PersonaPlugin.Files(Temperament.Normal, @"D:\Aiko.Bridge.exe")));
    }
}
