using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The text of the Office hook at session start (D-547): the table of spec/cases/office-start, which
/// OfficeStartTests on the Mac reads the same way, and the cut and trim of the work block.
public class OfficeStartTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 5, 18, 0, 0, TimeSpan.FromHours(1));

    [Fact]
    public void Each_start_of_a_session_gets_its_text()
    {
        var cases = SpecCases.Json("office-start");
        var office = OfficeFile.ReadOffice(cases.GetProperty("office").GetRawText()).Value;
        var environment = cases.GetProperty("environment").GetString()!;
        var rows = cases.GetProperty("cases").EnumerateArray().ToList();

        Assert.NotEmpty(rows);
        foreach (var row in rows)
        {
            var name = row.GetProperty("name").GetString()!;
            var session = row.GetProperty("session").ValueKind == JsonValueKind.String ? row.GetProperty("session").GetString() : null;
            var start = OfficeBridge.StartFrom(environment, row.GetProperty("input").GetRawText(), session, cases.GetProperty("officeFolder").GetString());

            var text = OfficeBridge.StartText(office, start);

            foreach (var part in row.GetProperty("has").EnumerateArray().Select(p => p.GetString()!))
            {
                Assert.True(text.Contains(part, StringComparison.Ordinal), $"{name}: has \"{part}\"\n{text}");
            }

            foreach (var part in row.GetProperty("lacks").EnumerateArray().Select(p => p.GetString()!))
            {
                Assert.False(text.Contains(part, StringComparison.Ordinal), $"{name}: lacks \"{part}\"\n{text}");
            }
        }
    }

    [Theory]
    [InlineData("""{"source":"compact"}""", "compact")]
    [InlineData("""{"cwd":"C:\\work","source":"resume"}""", "resume")]
    [InlineData("""{"cwd":"C:\\work"}""", null)]
    [InlineData("""{"source":7}""", null)]
    [InlineData("not json", null)]
    [InlineData("", null)]
    public void The_source_comes_from_the_hook_input(string input, string? source) =>
        Assert.Equal(source, OfficeBridge.SourceIn(input));

    [Fact]
    public void A_long_last_comment_is_cut_to_its_limit()
    {
        var office = Linked(comment: new string('c', 3_000));

        var text = OfficeBridge.StartText(office, new OfficeStart("home", Session: "s-1", Source: "compact"));

        Assert.Contains(new string('c', OfficeWorkNow.CommentMax - 1) + "…", text);
        Assert.DoesNotContain(new string('c', OfficeWorkNow.CommentMax), text);
    }

    /// A cut between the two halves of an emoji leaves half a character, which JSON cannot carry.
    [Fact]
    public void A_cut_never_splits_an_emoji()
    {
        var body = new string('c', OfficeWorkNow.CommentMax - 2) + "\U0001F600" + "tail";

        var cut = OfficeWorkNow.Cut(body);

        Assert.Equal(new string('c', OfficeWorkNow.CommentMax - 2) + "…", cut);
    }

    [Fact]
    public void The_work_block_leaves_out_the_last_comment_first()
    {
        var office = Linked(comment: "Stopped at the tests");
        var work = OfficeWorkNow.Of(office, "s-1")!;
        var whole = OfficeWorkNow.Fit(office, work, int.MaxValue)!;

        var fitted = OfficeWorkNow.Fit(office, work, whole.Length - 1)!;

        Assert.Contains("Last comment", whole);
        Assert.DoesNotContain("Last comment", fitted);
        Assert.Contains("1. [x] Closed step 1", fitted);
        Assert.Contains("office_show AIKO-1 gives the whole card.", fitted);
        Assert.True(fitted.Length < whole.Length);
    }

    [Fact]
    public void The_work_block_then_leaves_out_the_closed_checklist_items()
    {
        var office = Linked(comment: "Stopped at the tests");
        var work = OfficeWorkNow.Of(office, "s-1")!;
        var noComment = OfficeWorkNow.Fit(office, work, OfficeWorkNow.Fit(office, work, int.MaxValue)!.Length - 1)!;

        var fitted = OfficeWorkNow.Fit(office, work, noComment.Length - 1)!;

        Assert.DoesNotContain("Closed step", fitted);
        Assert.Contains("4. [ ] Open step", fitted);
        Assert.Contains("Checklist (3 of 4 done, the done items are left out):", fitted);
        Assert.Contains("  2. Open criterion", fitted);
    }

    [Fact]
    public void The_whole_start_text_stays_in_the_hook_limit()
    {
        var closed = Enumerable.Range(1, 200).Select(i => $"- [x] Closed step {i} {new string('x', 80)}");
        var office = Linked(comment: new string('c', 3_000), description: string.Join("\n", closed) + "\n- [ ] The open step");

        var text = OfficeBridge.StartText(office, new OfficeStart("home", Session: "s-1", Source: "compact"));

        Assert.True(text.Length <= MemoryBridge.HookLimit, text.Length.ToString());
        Assert.Contains("[ ] The open step", text);
        Assert.DoesNotContain("Closed step", text);
        Assert.Contains("Rules: without asking", text);
    }

    [Fact]
    public void A_block_that_cannot_shrink_enough_is_cut_at_the_limit()
    {
        var criteria = Enumerable.Range(1, 100).Select(i => new ReleaseCriterion { Id = i, Text = $"Open criterion {i} " + new string('o', 200) }).ToList();
        var office = Linked(comment: "c");
        office = office with { Releases = [office.Releases[0] with { Criteria = criteria }] };

        var text = OfficeBridge.StartText(office, new OfficeStart("home", Session: "s-1", Source: "compact"));

        Assert.True(text.Length <= MemoryBridge.HookLimit, text.Length.ToString());
        Assert.Contains("Rules: without asking", text);
        Assert.Contains("…", text);
    }

    [Fact]
    public void Fixed_sections_take_their_room_first_and_keep_their_order()
    {
        var room = -1;
        var text = OfficeStartText.Compose(
            [StartSection.Fixed("one"), StartSection.Fitting(r => { room = r; return "two"; }), StartSection.Fixed("three")],
            20);

        Assert.Equal("one\ntwo\nthree", text);
        Assert.Equal(20 - 3 - 5 - 2, room);
    }

    [Fact]
    public void A_fitting_section_with_nothing_to_say_leaves_no_line()
    {
        var text = OfficeStartText.Compose([StartSection.Fixed("one"), StartSection.Fitting(_ => null), StartSection.Fixed("three")], 100);

        Assert.Equal("one\nthree", text);
    }

    /// An Office with release #1 of three criteria, one ticked, and card 1 of it with three closed
    /// items and one open, linked to the session s-1.
    private static OfficeData Linked(string comment, string? description = null) => new()
    {
        Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko" }],
        Releases =
        [
            new OfficeRelease
            {
                Number = 1,
                Deck = "AIKO",
                Name = "Release",
                Goal = "The goal.",
                Criteria =
                [
                    new ReleaseCriterion { Id = 1, Text = "Ticked criterion", Done = true },
                    new ReleaseCriterion { Id = 2, Text = "Open criterion" },
                    new ReleaseCriterion { Id = 3, Text = "Another open criterion" },
                ],
            },
        ],
        Cards =
        [
            new OfficeCard
            {
                Number = 1,
                Deck = "AIKO",
                Title = "Card",
                Release = 1,
                Created = At,
                Description = description ?? "- [x] Closed step 1\n- [x] Closed step 2\n- [x] Closed step 3\n- [ ] Open step",
                Comments = [new OfficeComment { At = At, Author = "agent", Body = comment }],
            },
        ],
        Sessions = [new SessionLink { Session = "s-1", Deck = "AIKO", Release = 1, Card = 1, Since = At }],
    };
}
