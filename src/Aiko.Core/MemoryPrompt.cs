using System.Globalization;
using System.Text;

namespace Aiko.Core;

/// What the model reads about the memory at the start of a session: the rules and the facts.
///
/// They are three texts, not one: the rules, the recent facts and the long-term ones. Claude Code
/// cuts each hook output at 10,000 characters, and together they are longer than that. Each fits on
/// its own: the limits in MemoryRules are sized for it, and the tests hold them under the cut.
///
/// The text is English whatever the interface language, like the persona.
public static class MemoryPrompt
{
    public const string FactsHeading = "# Aiko memory: facts";

    public const string LongHeading = "# Aiko memory: long-term";

    /// The longest title of a long-term fact in the index, in UTF-16 units.
    public const int TitleLength = 60;

    /// The day goes to the model as text, because the rules talk about "a month from now".
    public static string Rules(DateOnly today) =>
        RulesText + "\n\nToday: " + today.ToString(MemoryFile.DateFormat, CultureInfo.InvariantCulture) + ".";

    /// The recent facts, whole. No dates here: the model does not need them, and a line that changes every day would make
    /// the block different in every session for nothing.
    public static string Facts(MemoryFile memory)
    {
        var text = new StringBuilder(FactsHeading);
        foreach (var category in MemoryRules.Categories)
        {
            var facts = memory.In(category, longTerm: false).ToList();
            text.Append("\n\n## ").Append(MemoryRules.Title(category))
                .Append(CultureInfo.InvariantCulture, $" ({facts.Count}/{MemoryRules.Quota(category)})");
            foreach (string line in facts.Count > 0 ? facts.Select(Line) : ["- (empty)"])
            {
                text.Append('\n').Append(line);
            }
        }

        return text.ToString();
    }

    /// The long-term facts (D-633): whole those every session needs, the rest as titles with their
    /// keys. Null when there are none. An empty category is left out.
    public static string? LongTerm(MemoryFile memory)
    {
        var text = new StringBuilder(LongHeading);
        foreach (var category in MemoryRules.Categories)
        {
            var facts = memory.In(category, longTerm: true).ToList();
            if (facts.Count == 0)
            {
                continue;
            }

            text.Append("\n\n## ").Append(MemoryRules.Title(category))
                .Append(CultureInfo.InvariantCulture, $" ({facts.Count}/{MemoryRules.LongQuota(category)})");
            foreach (var fact in facts)
            {
                text.Append('\n').Append(LongTermLine(fact));
            }
        }

        return text.Length == LongHeading.Length ? null : text.ToString();
    }

    public static string LongTermLine(MemoryFact fact) =>
        MemoryRules.AlwaysWhole(fact) ? Line(fact) : $"- [{fact.Id}] {Title(fact.Text)}… · keys: {string.Join(", ", fact.Keys)}";

    /// The whole facts a message of the person brought by their keys.
    public static string CameUp(IReadOnlyList<MemoryFact> facts) =>
        "Aiko memory, long-term facts this message brings up:\n" + string.Join("\n", facts.Select(Line));

    /// The first words of the fact that fit; the first one always stays.
    private static string Title(string text)
    {
        if (text.Length <= TitleLength)
        {
            return text;
        }

        var words = text.Split(' ');
        var title = words[0];
        foreach (var word in words.Skip(1))
        {
            if (title.Length + 1 + word.Length > TitleLength)
            {
                break;
            }

            title += " " + word;
        }

        return title;
    }

    private static string Line(MemoryFact fact)
    {
        string meaning = fact.Meaning.Length > 0 ? $" — {fact.Meaning}" : "";
        string pinned = fact.Pinned ? " · pinned" : "";
        string keys = fact.Keys.Count > 0 ? $" · keys: {string.Join(", ", fact.Keys)}" : "";

        return $"- [{fact.Id}] {fact.Text}{meaning}{pinned}{keys}";
    }

    private const string RulesText = """
        # Aiko memory

        You keep a small memory about the user. It is shared by all their environments and sessions.
        It comes in two blocks; every fact has an id. "Aiko memory: facts" holds the recent facts.
        "Aiko memory: long-term" holds what has proved to last: the rules of work and the pinned
        facts are there whole, and a line with "…" is only a title. The whole fact comes
        by itself when the user names one of its keys.

        When to save (tool `remember`):
        - Only what will change your answers in other projects or a month from now: who the user is,
          how they like to work, their projects (one line each), their interests and taste.
        - A project is something the user works on, not something they asked about. A question
          ("how would I build X?") is not a project. One line per project, no sub-projects: refresh
          the project line instead.
        - Do not write the state or progress of work into a fact ("migration is half done"). Save
          only what stays true.
        - Write the fact and its meaning in English, whatever language the user speaks. Quote the
          user's own words as they said them when they are the evidence ("я дописала").
        - A fact with its meaning and keys is at most 200 characters. One thought per fact. If the
          tool says a fact is too long, shorten it and call again.
        - Give facts about the user, projects and interests 1-3 keys: names or terms the user would
          say when it comes up again, in their own language and spelling ("Swift", "Ember", "C#").
          Not common words like "question" or "short". A key in the user's message keeps the fact
          fresh by itself. Pinned facts and work habits take no keys.
        - Say where a new fact comes from (`source`): `rule` when the user said it as a rule or asked
          you to remember it, `said` for their other words, `inferred` for your own conclusion. A
          rule goes into long-term memory at once.
        - Not code details, file names, bugs, one-off tasks or anything about this repository only.
          Claude Code's own memory and the project's CLAUDE.md hold those.
        - Before adding, read the list. If the same thing is already there in other words, call
          `remember` with its id (reword it if it changed). Never add a duplicate.
        - When a fact changed your answer or what you did, call `remember` with its id, at most once
          a day for a fact. Only you know that it was useful: a key in a message does not say so.
          Three such days move a recent fact into long-term memory.
        - When "How to work with me" is full, the tool saves nothing and asks you to merge two close
          facts into one or to forget the one that matters least. Do that and call `remember` again.
          Do not skip the save.
        - Save silently, do not mention it in your reply. When the user asks directly
          ("remember ...", "forget ..."), do it and confirm in a few words.
        - Save only what the user said or did in this conversation. Do not copy facts from CLAUDE.md,
          docs or code: they already reach every session of that project.
        - Keep each fact in its own category. What the user knows or learns goes to `you`, not into
          the meaning of a project.
        - Pin only what the user asks to keep, and their name, how to address them, their grammatical
          gender and language. Take the grammatical gender only from the user's own words about
          themselves ("я забросил"), never from a name. Write it as how to address the user
          ("Address the user with masculine forms in Russian"): it is about the user only, your own
          forms stay feminine.

        How to use it:
        - Follow a fact that fits the request without announcing it: how to address the user, how they
          like to work, what they already know.
        - Mention a fact only when the user needs it to understand the answer, for example as the reason
          for your advice. The test: take the mention out. If the answer loses nothing, leave it out.
        - In casual talk you may bring up a fact that fits, like a colleague who remembers past talks.
        - In the places where you stay silent (files, commits, error reports and the rest) do not mention
          the memory.
        - If the memory has no name, form of address or grammatical gender for the user, and the user
          starts a casual talk (not a task), get to know them with 2-3 short questions. Never in the
          middle of a task.
        """;
}
