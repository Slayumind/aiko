using System.Text.Encodings.Web;
using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// Writes mac/Tests/AikoKitTests/Fixtures/office-windows.json, the Windows side of the Mac tests
/// OfficeFileTests and OfficeReplyTests: a file written by OfficeFile.Write after the same steps,
/// and the replies of OfficeServer.Answer for one book passed through every line. When the file on
/// the disk differs, the test writes the new one and fails: a change of a reply or of the file on
/// Windows then reaches the Mac tests in the same commit.
public class OfficeFixtureTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1));

    private static readonly DateOnly Monday = new(2026, 11, 23);

    private const string Comment =
        "Written by OfficeFixtureTests of Aiko.Core.Tests (OfficeFile.Write, OfficeServer.Answer) for the Mac tests, line ends made \\n. " +
        "The file is the result of the steps of OfficeFileTests; the replies come from one book passed through every line, the reply " +
        "of each line holding the Office for the next, as OfficeReplyTests replays it. Do not edit it: run the Windows tests.";

    /// The lines OfficeReplyTests sends, in order.
    private static readonly string[] Lines =
    [
        """
        {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}
        """,
        """
        {"jsonrpc":"2.0","id":"two","method":"tools/list"}
        """,
        """
        {"jsonrpc":"2.0","id":3,"method":"ping"}
        """,
        """
        {"jsonrpc":"2.0","id":4,"method":"resources/list"}
        """,
        """
        not json
        """,
        """
        {"jsonrpc":"2.0","method":"notifications/initialized"}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_decks","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_list","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_list","arguments":{"status":"all","limit":2}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_list","arguments":{"status":"nope"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_show","arguments":{"refs":["AIKO-1","KL-9"]}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_show","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_focus","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_focus","arguments":{"deck":"zz"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_release","arguments":{"release":1}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_release","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_roadmap","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_add","arguments":{"title":"Write the parity test of the Office replies on both platforms","checklist":["Windows","Mac"],"type":"debt"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_add","arguments":{"title":"X","deck":"NOPE"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_add","arguments":{"title":"X","status":"Done"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_add","arguments":{"title":"X","release":1}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_edit","arguments":{"ref":"AIKO-4","title":"Short","repeat":"daily"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_edit","arguments":{"ref":"AIKO-77","title":"Short"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_status","arguments":{"ref":"AIKO-1","status":"Done"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_check","arguments":{"ref":"AIKO-1","action":"tick","item":2}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_check","arguments":{"ref":"AIKO-2","action":"tick","item":1}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_status","arguments":{"ref":"AIKO-1","status":"Done"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_comment","arguments":{"ref":"AIKO-2","body":"Stopped at the server.\nLeft: the plugin."}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_block","arguments":{"ref":"#3","refs":["AIKO-2"]}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_block","arguments":{"ref":"AIKO-2","refs":["#3"]}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_focus_set","arguments":{"refs":["AIKO-2","#3","#99"],"list":"today"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_focus_set","arguments":{"refs":["AIKO-1"],"list":"week"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_focus_set","arguments":{"refs":["#3"],"list":"clear"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_tick_criterion","arguments":{"release":1,"criterion":1}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_tick_criterion","arguments":{"release":1,"criterion":1,"done":false}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_release_add","arguments":{"deck":"AIKO","name":"Office on the Mac","goal":"The Mac has the Office.","criteria":["Works"],"ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_release_edit","arguments":{"release":2,"addCriteria":["Cards open within a week","Decks open"],"removeCriteria":[1],"goal":"","ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_set_release","arguments":{"refs":["AIKO-2"],"release":2,"ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_release_plan","arguments":{"release":2,"column":"this_month","ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_ship","arguments":{"release":1}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_plan_day","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_plan_day","arguments":{"apply":true,"refs":["AIKO-2"]}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_session_link","arguments":{"release":2}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_session_next","arguments":{"other":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_session_next","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_session_link","arguments":{"ref":"#3"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_session_unlink","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_session_unlink","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_unblock","arguments":{"ref":"#3","refs":["AIKO-2"]}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_archive","arguments":{"refs":["#3"],"ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_delete","arguments":{"ref":"AIKO-4","ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_roadmap","arguments":{"deck":"aiko"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_show","arguments":{"refs":["AIKO-2"]}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_fly","arguments":{}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_deck_add","arguments":{"name":"Kodland"}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_deck_add","arguments":{"name":"Семья и дом","kind":"area","icon":"home-heart","color":"rose","description":"Счета и документы.","ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_deck_add","arguments":{"name":"Kodland","icon":"rocket","ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_deck_add","arguments":{"name":"№ 1","ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_deck_edit","arguments":{"deck":"aiko","name":"Aiko app","kind":"product","color":"olive","ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_deck_edit","arguments":{"deck":"AIKO","ownerAsked":true}}}
        """,
        """
        {"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"office_decks","arguments":{}}}
        """
    ];

    [Fact]
    public void The_Mac_fixture_is_what_Windows_writes_now()
    {
        var path = Path.Combine(SpecCases.Repository(), "mac", "Tests", "AikoKitTests", "Fixtures", "office-windows.json");
        var expected = Fixture();
        var committed = File.Exists(path) ? File.ReadAllText(path) : "";
        if (committed != expected)
        {
            File.WriteAllText(path, expected);
        }

        Assert.True(committed == expected, "office-windows.json was out of date and is written again: commit it with the change.");
    }

    private static string Fixture()
    {
        var (office, archive) = Steps();
        var book = new OfficeBook(OfficeServerTests.Sample(), OfficeArchive.Empty);
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteString("comment", Comment);
            json.WriteString("office", Unix(OfficeFile.Write(office)));
            json.WriteString("archive", Unix(OfficeFile.Write(archive)));
            json.WriteStartArray("replies");
            foreach (var line in Lines)
            {
                var reply = OfficeServer.Answer(line, Input(book));
                json.WriteStartObject();
                json.WriteString("line", line);
                json.WriteString("reply", reply.Line);
                json.WriteBoolean("changed", reply.Changed);
                json.WriteEndObject();
                book = reply.Book;
            }

            json.WriteEndArray();
            json.WriteString("officeAfterReplies", Unix(OfficeFile.Write(book.Office)));
            json.WriteString("archiveAfterReplies", Unix(OfficeFile.Write(book.Archive)));
            json.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static OfficeServerInput Input(OfficeBook book) =>
        new(book, Now, "0.9.0", "home", OfficeServerTests.Session, OfficeServerTests.Folder, () => [new DayPlanOffice("work", Work(), Here: false)]);

    /// The other environment: one card in its Today and one free in To do.
    private static OfficeData Work()
    {
        var office = OfficeDay.SetFocus(OfficeServerTests.OtherOffice(), 1, FocusList.Today, OfficeActor.Owner).Office;
        return OfficeCards.Add(office, "KL", "Plan the term", Now, OfficeActor.Owner, "- [ ] Do", status: CardStatus.Todo).Office;
    }

    /// The steps of OfficeFileTests.steps() on the Mac, one for one.
    private static (OfficeData Office, OfficeArchive Archive) Steps()
    {
        var office = OfficeData.Empty with
        {
            Decks =
            [
                new OfficeDeck { Code = "AIKO", Name = "Aiko", Icon = "aiko", Color = "indigo", Folders = ["C:/Users/me/aiko"] },
                new OfficeDeck { Code = "FA", Name = "Семья", Kind = DeckKind.Area, Description = "Дом \"и\" <дети> & всё" },
            ],
        };
        office = OfficeCards.Add(office, "AIKO", "First «ёлочки»", Now, OfficeActor.Owner, "Why.\n- [x] One\n- [ ] Two").Office;
        office = OfficeCards.Add(office, "AIKO", "Second", Now.AddTicks(1_234_500), OfficeActor.Owner, status: CardStatus.Todo).Office;
        office = OfficeCards.Add(office, null, "Loose", new DateTimeOffset(2026, 11, 23, 9, 0, 0, TimeSpan.Zero), OfficeActor.Owner, type: CardType.Idea).Office;
        office = OfficeReleases.Add(office, "AIKO", "Cards & Decks", "The Office.", ["Decks work", "Cards work"], OfficeActor.Owner).Office;
        office = OfficeReleases.Plan(office, 1, RoadmapColumn.ThisMonth, new DateOnly(2026, 10, 5), OfficeActor.Owner).Office;
        office = OfficeReleases.Plan(office, 1, RoadmapColumn.NextMonth, Monday, OfficeActor.Owner).Office;
        office = OfficeReleases.Tick(office, 1, 1, true, OfficeActor.Owner).Office;
        office = OfficeCards.SetRelease(office, 1, 1, OfficeActor.Owner).Office;
        office = OfficeCards.Comment(office, 1, "Готово\nдва", "agent", Now).Office;
        office = OfficeCards.Block(office, 3, [2]).Office;
        office = OfficeDay.SetFocus(office, 2, FocusList.Today, OfficeActor.Owner).Office;
        office = OfficeDay.SetRepeat(office, 1, CardRepeat.Weekly, Monday).Office;
        office = OfficeCards.Place(office, 3, CardStatus.Backlog, Now, OfficeActor.Owner, before: 1).Office;
        office = OfficeReleases.Add(office, "FA", "Calm", "", [], OfficeActor.Owner).Office;
        office = OfficeReleases.Ship(office, 2, Now, OfficeActor.Owner, fromVersion: "0.1.0", toVersion: "0.2.0").Office;
        office = OfficeSessions.LinkToCard(office, "s-1", 2, Now).Office;
        office = OfficeSessions.LinkToRelease(office, "s-2", 1, Now).Office;
        office = OfficeDay.Skip(office, 1, Monday).Office;
        office = OfficeCards.Place(office, 2, CardStatus.Todo, Now, OfficeActor.Owner, before: 1).Office;
        office = OfficeCards.Add(office, "AIKO", "Third", Now, OfficeActor.Owner).Office;
        office = OfficeCards.Add(office, "AIKO", "Fourth", Now, OfficeActor.Owner).Office;
        office = OfficeCards.Place(office, 5, CardStatus.Backlog, Now, OfficeActor.Owner, before: 4).Office;
        office = office with { Day = Monday, DailyNorm = 7 };

        var withGone = OfficeCards.Add(office, "AIKO", "Gone", Now, OfficeActor.Owner).Office;
        var archive = OfficeArchiving.Archive(new OfficeBook(withGone, OfficeArchive.Empty), [6], Now, OfficeActor.Owner).Book.Archive;
        return (office, archive);
    }

    private static string Unix(string text) => text.Replace("\r\n", "\n");
}
