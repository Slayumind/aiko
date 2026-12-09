using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Office;

/// What the judge decided about a card at the end of a turn (D-603). Proven: every item is proven
/// and the card went to Done. Otherwise Unproven names the items that were not, and Rounds counts
/// the verdicts in a row that did not accept every item.
public sealed record JudgeOutcome(int Number, bool Proven, IReadOnlyList<(int Index, string Item, string Why)> Unproven, int Rounds);

/// The judge of done (D-603). An agent's move to Done waits for it; at the end of the agent's turn a
/// cheap model reads the end of the session and says, for each item of the checklist, whether the
/// session proves it. A failure of the judge is «not proven», never «proven». The owner's own move
/// in the window does not call it. The bridge only reads the files and runs the model; every rule
/// is here. Rows: spec/cases/office-judge.
public static class OfficeJudge
{
    /// After this many verdicts in a row with an unproven item the judge lets the turn end, and the
    /// card waits for the owner.
    public const int MaxRounds = 3;

    /// How much of the end of the session the judge reads, in characters.
    public const int ExcerptLength = 60_000;

    /// One tool result in the excerpt is cut to this many characters.
    public const int ResultLength = 2_000;

    /// The model of the judge: the cheap one of Claude Code.
    public const string Model = "haiku";

    /// The argument of the Stop hook of the Office plugin.
    public const string HookArgument = "--office-judge";

    /// The Claude Code folder the hook was written for, after its argument.
    public static string? ConfigDirectoryFrom(IReadOnlyList<string> args) =>
        args.Count >= 2 && args[0] == HookArgument && !string.IsNullOrWhiteSpace(args[1]) ? args[1] : null;

    /// How long Claude Code lets the hook run, and how long the bridge waits for the model in it.
    public const int HookTimeoutSeconds = 180;

    public static readonly TimeSpan ModelTimeout = TimeSpan.FromSeconds(150);

    /// Set for the run of the judge itself, so its own end of turn does not call the judge again.
    public const string RunningVariable = "AIKO_JUDGE_RUN";

    /// The arguments of `claude` for one verdict; the words go on standard input.
    public static IReadOnlyList<string> ClaudeArguments => ["-p", "--model", Model, "--output-format", "json", "--json-schema", Schema];

    /// An agent asks for Done (office_move): the card stays where it is and waits for the judge.
    /// An open checklist is refused as a move to Done is. A card without a checklist has nothing to
    /// judge and goes to Done at once.
    public static OfficeResult Ask(OfficeData office, int number, string who, string? changed, DateTimeOffset now)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (card.Done || Checklist.Items(card.Description).Count == 0)
        {
            return OfficeCards.Move(office, number, Horizon.Done, now, changed: changed);
        }

        if (Checklist.Open(card.Description) is > 0 and var open)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OpenChecklist, open);
        }

        var asked = card with { Judging = new JudgeRequest { Who = who, Changed = OfficeText.Line(changed), Asked = now } };
        return new OfficeResult(office with { Cards = [.. office.Cards.Select(c => c.Number == number ? asked : c)] }, Number: number);
    }

    /// The cards that wait for the judge of this session or folder.
    public static IReadOnlyList<OfficeCard> Waiting(OfficeData office, string who) =>
        [.. office.Cards.Where(card => card.Judging?.Who == who && !card.Done)];

    /// The words for the judge: what a proof is, the items, and the end of the session.
    public static string Prompt(OfficeCard card, string excerpt, StringLanguage language)
    {
        var text = new StringBuilder();
        text.AppendLine("You are the judge of done for a task card. For each item of its checklist, decide whether the session below proves it.");
        text.AppendLine("Proven: the session shows output, a result or a change of a file that makes the item true. Words of the agent that it did something, without such output, are not proof. When in doubt, the item is not proven.");
        text.AppendLine(CultureInfo.InvariantCulture, $"Answer only by the schema. Write `why` in {(language == StringLanguage.Russian ? "Russian" : "English")}, one short line: for a proven item what proves it, for an unproven one what is missing.");
        text.AppendLine();
        text.AppendLine(CultureInfo.InvariantCulture, $"Card: {card.Title}");
        foreach (var item in Checklist.Items(card.Description))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"{item.Index + 1}. {item.Text}");
        }

        text.AppendLine();
        text.AppendLine("<session>");
        text.AppendLine(excerpt);
        text.AppendLine("</session>");
        return text.ToString();
    }

    /// The schema of the answer, for --json-schema.
    public const string Schema =
        """{"type":"object","properties":{"items":{"type":"array","items":{"type":"object","properties":{"n":{"type":"integer"},"proven":{"type":"boolean"},"why":{"type":"string"}},"required":["n","proven","why"]}}},"required":["items"]}""";

    /// The verdicts in the output of `claude -p --output-format json`, one per item, or null when
    /// the output is not a verdict on every item. An item the answer leaves out is not proven.
    public static IReadOnlyList<ItemVerdict>? Parse(string output, OfficeCard card)
    {
        var items = Checklist.Items(card.Description);
        if (Answer(output) is not { } answer || answer["items"] is not JsonArray given)
        {
            return null;
        }

        var verdicts = new List<ItemVerdict>();
        foreach (var item in items)
        {
            var found = given.OfType<JsonObject>().FirstOrDefault(v => Number(v["n"]) == item.Index + 1);
            verdicts.Add(found is null
                ? new ItemVerdict { Item = item.Text, Proven = false, Why = Strings.JudgeLeftOut }
                : new ItemVerdict { Item = item.Text, Proven = Flag(found["proven"]), Why = OfficeText.Line(Text(found["why"])) ?? "" });
        }

        return verdicts;
    }

    /// What one run of the judge cost, in dollars, as Claude Code estimates it; null without it.
    public static double? Cost(string output) =>
        Root(output)?["total_cost_usd"] is JsonValue value && value.TryGetValue<double>(out var cost) ? cost : null;

    /// A line of the judge log: when, the card, how many items it proved, and the cost.
    public static string LogLine(DateTimeOffset at, string reference, IReadOnlyList<ItemVerdict>? verdicts, double? cost) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{at:yyyy-MM-dd HH:mm:ss} {reference} {(verdicts is null ? "no answer" : $"{verdicts.Count(v => v.Proven)} of {verdicts.Count} proven")} cost {(cost is { } usd ? usd.ToString("0.0000", CultureInfo.InvariantCulture) + " USD" : "unknown")}");

    /// The average cost of a run in the judge log and how many runs had one; null without any.
    public static (double Average, int Runs)? AverageCost(string? log)
    {
        var costs = (log ?? "").Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.EndsWith(" USD", StringComparison.Ordinal))
            .Select(line => line[..^4].Split(' ')[^1])
            .Select(number => double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var usd) ? usd : (double?)null)
            .OfType<double>()
            .ToList();
        return costs.Count == 0 ? null : (costs.Average(), costs.Count);
    }

    /// Every item not proven, for a judge that did not answer: no claude, a time out, a broken answer.
    public static IReadOnlyList<ItemVerdict> Failed(OfficeCard card, string why) =>
        [.. Checklist.Items(card.Description).Select(item => new ItemVerdict { Item = item.Text, Proven = false, Why = why })];

    /// Writes the verdicts into the card. Every item proven: the card goes to Done with the line the
    /// agent gave. Otherwise it stays, its unproven items carry «!», and the round is counted.
    public static (OfficeData Office, JudgeOutcome Outcome) Apply(OfficeData office, int number, IReadOnlyList<ItemVerdict> verdicts, DateTimeOffset now)
    {
        var card = office.FindCard(number) ?? throw new ArgumentException("No such card.", nameof(number));
        var unproven = verdicts.Select((verdict, index) => (index, verdict.Item, verdict.Why, verdict.Proven))
            .Where(v => !v.Proven).Select(v => (v.index, v.Item, v.Why)).ToList();
        if (unproven.Count == 0)
        {
            var judged = office with { Cards = [.. office.Cards.Select(c => c.Number == number ? c with { Verdicts = verdicts, Judging = null, JudgeRounds = 0 } : c)] };
            var done = OfficeCards.Move(judged, number, Horizon.Done, now, changed: card.Judging?.Changed);
            return (done.Office, new JudgeOutcome(number, true, [], 0));
        }

        var rounds = card.JudgeRounds + 1;
        var kept = card with { Verdicts = verdicts, Judging = null, JudgeRounds = rounds };
        return (office with { Cards = [.. office.Cards.Select(c => c.Number == number ? kept : c)] }, new JudgeOutcome(number, false, unproven, rounds));
    }

    /// The answer of the Stop hook. No unproven card is never silent: within the rounds a block with
    /// the reason, so the agent works on; once the rounds run out the turn ends, and a message tells
    /// the owner what was not proven and that the card waits for them. Every proven: nothing.
    public static string? HookOutput(IEnumerable<JudgeOutcome> outcomes, Func<int, string> reference)
    {
        var unproven = outcomes.Where(o => !o.Proven).ToList();
        if (unproven.Count == 0)
        {
            return null;
        }

        var answer = new JsonObject();
        var keep = unproven.Where(o => o.Rounds < MaxRounds).ToList();
        if (keep.Count > 0)
        {
            var reason = new StringBuilder();
            foreach (var outcome in keep)
            {
                reason.Append(CultureInfo.InvariantCulture, $"The judge did not accept {reference(outcome.Number)}: {Missing(outcome)} ");
            }

            reason.Append("Show the proof in the session: run the check and let its output be seen. Then move the card to done again.");
            answer["decision"] = "block";
            answer["reason"] = reason.ToString();
        }

        var spent = unproven.Where(o => o.Rounds >= MaxRounds).ToList();
        if (spent.Count > 0)
        {
            answer["systemMessage"] = string.Join(" ", spent.Select(o =>
                string.Format(CultureInfo.CurrentCulture, Strings.JudgeGaveUp, reference(o.Number), Missing(o))));
        }

        return answer.ToJsonString();
    }

    /// The unproven items of an outcome: «5 «item»: why.» one after another.
    private static string Missing(JudgeOutcome outcome) =>
        string.Join(" ", outcome.Unproven.Select(u => string.Create(CultureInfo.InvariantCulture, $"{u.Index + 1} «{u.Item}»: {u.Why}.")));

    // ---- what the window shows ----

    /// An item of the checklist as the card shows it: «[x]» accepted, «!» ticked and not accepted
    /// by the judge, «[ ]» open; under it, quiet, by what it was proven or what was missing.
    public sealed record Line(ChecklistItem Item, Series.StateSign Sign, string? Under);

    public static IReadOnlyList<Line> Lines(OfficeCard card) =>
        [.. Checklist.Items(card.Description).Select(item => Of(card, item.Text) is { } verdict && item.Done
            ? new Line(item, Series.StateSigns.OfWork(verdict.Proven, blocked: false, notAccepted: !verdict.Proven),
                string.Format(CultureInfo.CurrentCulture, verdict.Proven ? Strings.JudgeProven : Strings.JudgeUnproven, verdict.Why))
            : new Line(item, Series.StateSigns.OfWork(item.Done, blocked: false), null))];

    /// The count over the checklist: «принято 3 из 4» once the judge has spoken, «3 из 4» before,
    /// and «ждёт судью» while a move to Done waits for it.
    public static string Count(OfficeCard card)
    {
        var lines = Lines(card);
        var accepted = lines.Count(line => line.Sign == Series.StateSign.Done);
        var count = card.Verdicts is null
            ? string.Format(CultureInfo.InvariantCulture, Strings.OfficeOf, accepted, lines.Count)
            : string.Format(CultureInfo.CurrentCulture, Strings.JudgeAccepted, accepted, lines.Count);
        return card.Judging is null ? count : count + " · " + Strings.JudgeWaits;
    }

    /// Whether the judge did not accept a ticked item of an open card: its row carries «!».
    public static bool NotAccepted(OfficeCard card) =>
        !card.Done && card.Verdicts is not null && Lines(card).Any(line => line.Sign == Series.StateSign.NotAccepted);

    /// The owner ticks or unticks an item in the window: the owner's word is the last on it, and the
    /// judge's verdict on that item goes (D-603).
    public static OfficeResult OwnerTick(OfficeData office, int number, int index, bool done)
    {
        var result = OfficeCards.SetChecklistItem(office, number, index, done);
        if (!result.Done || result.Office.FindCard(number) is not { Verdicts: not null } card
            || Checklist.Items(card.Description).FirstOrDefault(i => i.Index == index) is not { } item)
        {
            return result;
        }

        var forgotten = card with { Verdicts = [.. card.Verdicts.Where(v => v.Item != item.Text)] };
        return result with { Office = result.Office with { Cards = [.. result.Office.Cards.Select(c => c.Number == number ? forgotten : c)] } };
    }

    /// The verdict on an item of the card, or null when the judge has not said.
    public static ItemVerdict? Of(OfficeCard card, string item) => card.Verdicts?.FirstOrDefault(v => v.Item == item);

    /// The transcript and the folder of the session in the input of the Stop hook; null for an
    /// input that is not one.
    public static (string Transcript, string? Folder)? HookInput(string input) =>
        Root(input) is { } root && Text(root["transcript_path"]) is { Length: > 0 } transcript
            ? (transcript, Text(root["cwd"]))
            : null;

    // ---- the output of claude -p ----

    private static JsonObject? Root(string output)
    {
        try
        {
            return JsonNode.Parse(output) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// The structured output, or the JSON inside the text of the result.
    private static JsonObject? Answer(string output)
    {
        var root = Root(output);
        if (root?["structured_output"] is JsonObject structured)
        {
            return structured;
        }

        var text = root is null ? output : Text(root["result"]);
        if (text is null || text.IndexOf('{', StringComparison.Ordinal) is var start && start < 0 || text.LastIndexOf('}') is var end && end < start)
        {
            return null;
        }

        return Root(text[start..(end + 1)]);
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static bool Flag(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    private static int? Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;
}
