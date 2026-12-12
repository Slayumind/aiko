using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The Office server, one line in and one line out, like the memory server: the protocol shapes
/// Claude Code reads, and the rules of D-469 as the agent meets them.
public class OfficeServerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1));

    internal const string Folder = @"C:\Users\someone\projects\aiko";

    internal const string Session = "s-1";

    private static OfficeServerReply Ask(string line, OfficeData? office = null, string? session = Session, DayPlanOffice? other = null, OfficeArchive? archive = null) =>
        OfficeServer.Answer(line, new OfficeServerInput(
            new OfficeBook(office ?? Sample(), archive ?? OfficeArchive.Empty),
            Now,
            "0.9.0",
            "home",
            session,
            Folder,
            () => other is null ? [] : [other]));

    private static OfficeServerReply Call(string tool, string arguments = "{}", OfficeData? office = null, string? session = Session, DayPlanOffice? other = null) =>
        Ask($$$"""{"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"{{{tool}}}","arguments":{{{arguments}}}}}""", office, session, other);

    private static JsonElement Json(OfficeServerReply reply) => JsonDocument.Parse(reply.Line!).RootElement;

    private static string Text(OfficeServerReply reply) =>
        Json(reply).GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;

    private static bool IsError(OfficeServerReply reply) =>
        Json(reply).GetProperty("result").GetProperty("isError").GetBoolean();

    /// AIKO-1 "First" in release 1 with one open item, AIKO-2 "Second" in Later, #3 in the inbox.
    /// The deck AIKO has the folder of the session.
    internal static OfficeData Sample()
    {
        var office = OfficeData.Empty with
        {
            Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko", Folders = [Folder] }, new OfficeDeck { Code = "KL", Name = "Kodiaks" }],
        };
        office = OfficeCards.Add(office, "AIKO", "First", Now, OfficeActor.Owner, "Why.\n- [x] One\n- [ ] Two").Office;
        office = OfficeCards.Add(office, "AIKO", "Second", Now, OfficeActor.Owner).Office;
        office = OfficeCards.Add(office, null, "Loose", Now, OfficeActor.Owner).Office;
        office = OfficeReleases.Add(office, "AIKO", "Aiko: Cards & Decks", "The Office in Aiko.", ["Decks work", "Cards work"], OfficeActor.Owner).Office;
        return OfficeCards.SetRelease(office, 1, 1, OfficeActor.Owner).Office;
    }

    // ---- the protocol ----

    [Fact]
    public void Initialize_names_the_office_server()
    {
        var reply = Ask("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}""");

        var result = Json(reply).GetProperty("result");
        Assert.Equal("aiko-office", result.GetProperty("serverInfo").GetProperty("name").GetString());
        Assert.Equal("2025-03-26", result.GetProperty("protocolVersion").GetString());
        Assert.False(reply.Changed);
    }

    [Fact]
    public void Tools_list_has_every_tool_with_a_description_and_a_schema()
    {
        var tools = Json(Ask("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""")).GetProperty("result").GetProperty("tools");

        var names = tools.EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToList();
        Assert.Equal(OfficeToolList.All.Select(t => t.Name), names);
        Assert.Contains("office_plan_day", names);
        Assert.All(tools.EnumerateArray(), tool =>
        {
            Assert.False(string.IsNullOrWhiteSpace(tool.GetProperty("description").GetString()));
            Assert.Equal("object", tool.GetProperty("inputSchema").GetProperty("type").GetString());
            var properties = tool.GetProperty("inputSchema").GetProperty("properties");
            Assert.All(tool.GetProperty("inputSchema").GetProperty("required").EnumerateArray(),
                required => Assert.True(properties.TryGetProperty(required.GetString()!, out _)));
        });
    }

    [Fact]
    public void Only_the_tools_of_the_start_of_a_session_always_load()
    {
        var tools = Json(Ask("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""")).GetProperty("result").GetProperty("tools");

        var always = tools.EnumerateArray().Where(t => t.TryGetProperty("_meta", out _)).Select(t => t.GetProperty("name").GetString());
        Assert.Equal(["office_list", "office_show", "office_focus"], always);
    }

    /// Claude Code runs a tool in plan mode only when it says it only reads (D-544): the six tools
    /// that read the Office say so, and every tool that changes it does not.
    [Fact]
    public void Only_the_tools_that_read_say_they_only_read()
    {
        var tools = Json(Ask("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""")).GetProperty("result").GetProperty("tools");

        var reading = tools.EnumerateArray()
            .Where(t => t.TryGetProperty("annotations", out var notes) && notes.GetProperty("readOnlyHint").GetBoolean())
            .Select(t => t.GetProperty("name").GetString());
        Assert.Equal(["office_decks", "office_list", "office_show", "office_focus", "office_release", "office_roadmap"], reading);
    }

    [Fact]
    public void A_notification_gets_no_answer_and_a_bad_line_a_parse_error()
    {
        Assert.Null(Ask("""{"jsonrpc":"2.0","method":"notifications/initialized"}""").Line);
        Assert.Equal(-32700, Json(Ask("not json")).GetProperty("error").GetProperty("code").GetInt32());
    }

    [Fact]
    public void Only_a_tool_call_reads_the_Office()
    {
        Assert.True(OfficeServer.ReadsOffice("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{}}"""));
        Assert.False(OfficeServer.ReadsOffice("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}"""));
        Assert.False(OfficeServer.ReadsOffice("""{"jsonrpc":"2.0","method":"tools/call"}"""));
    }

    [Fact]
    public void An_unknown_tool_is_an_error_and_changes_nothing()
    {
        var reply = Call("office_fly");

        Assert.True(IsError(reply));
        Assert.False(reply.Changed);
    }

    // ---- reading ----

    [Fact]
    public void List_gives_short_lines_of_open_cards()
    {
        var reply = Call("office_list");

        Assert.Equal(
            "3 cards:\nAIKO-1 · First · Later · release #1 Aiko: Cards & Decks\nAIKO-2 · Second · Later\n#3 · Loose · Later",
            Text(reply));
        Assert.False(reply.Changed);
    }

    [Fact]
    public void List_filters_by_deck_status_release_and_words()
    {
        Assert.Equal("1 card:\n#3 · Loose · Later", Text(Call("office_list", """{"deck":"inbox"}""")));
        Assert.StartsWith("1 card:\nAIKO-1", Text(Call("office_list", """{"release":"#1"}""")));
        Assert.StartsWith("2 cards:\nAIKO-1", Text(Call("office_list", """{"when":"later","deck":"aiko"}""")));
        Assert.Equal("No cards match.", Text(Call("office_list", """{"when":"done","deck":"aiko"}""")));
        Assert.StartsWith("1 card:\nAIKO-1", Text(Call("office_list", """{"query":"why"}""")));
        Assert.True(IsError(Call("office_list", """{"deck":"NOPE"}""")));
    }

    [Theory]
    [InlineData("AIKO-1")]
    [InlineData("aiko-1")]
    [InlineData("#1")]
    [InlineData("1")]
    public void Show_finds_a_card_by_any_form_of_its_reference(string reference)
    {
        var text = Text(Call("office_show", $$"""{"refs":["{{reference}}"]}"""));

        Assert.StartsWith("AIKO-1 · First", text);
        Assert.Contains("Checklist (1 of 2 done):\n  1. [x] One\n  2. [ ] Two", text);
        Assert.Contains("Why.", text);
    }

    [Fact]
    public void Show_with_the_wrong_deck_finds_nothing()
    {
        Assert.True(IsError(Call("office_show", """{"refs":["KL-1"]}""")));
    }

    [Fact]
    public void Show_marks_the_card_a_session_works_on()
    {
        var office = OfficeSessions.LinkToCard(Sample(), "other", 1, Now).Office;

        Assert.Contains("Now in session other: another session works on it", Text(Call("office_show", """{"refs":["AIKO-1"]}""", office)));
        Assert.Contains("Now in this session.", Text(Call("office_show", """{"refs":["AIKO-1"]}""", office, session: "other")));
    }

    [Fact]
    public void Focus_shows_the_three_lists_and_the_norm_of_both_environments()
    {
        var office = OfficeCards.Move(Sample(), 1, Horizon.Today, Now).Office;
        var work = OfficeCards.Move(OtherOffice(), 1, Horizon.Today, Now).Office;

        var text = Text(Call("office_focus", office: office, other: new DayPlanOffice("work", work, false)));

        Assert.StartsWith("Environment home: Today holds 1 of its daily norm 5. Both environments: 2 of 8.", text);
        Assert.Contains("Today (1):\n  AIKO-1 · First · Today · release #1 Aiko: Cards & Decks", text);
        Assert.Contains("Tomorrow (0):\n  (empty)", text);
        Assert.Contains("This week (0):", text);
    }

    [Fact]
    public void Release_shows_the_goal_criteria_with_ids_and_the_cards()
    {
        var text = Text(Call("office_release", """{"release":1}"""));

        Assert.Contains("Cards: 0 of 1 done.", text);
        Assert.Contains("Goal: The Office in Aiko.", text);
        Assert.Contains("  1. [ ] Decks work\n  2. [ ] Cards work", text);
    }

    [Fact]
    public void Roadmap_takes_the_deck_of_the_folder()
    {
        var text = Text(Call("office_roadmap"));

        Assert.StartsWith("Roadmap of AIKO · Aiko", text);
        Assert.Contains("Later (1):\n  #1 Aiko: Cards & Decks · 0 of 1 cards done · criteria 0 of 2", text);
    }

    // ---- cards ----

    [Fact]
    public void Add_goes_to_the_deck_of_the_folder_and_warns_about_the_form()
    {
        var reply = Call("office_add", """{"title":"Write a title that is far too long for one line of a list"}""");

        var text = Text(reply);
        Assert.False(IsError(reply));
        Assert.True(reply.Changed);
        Assert.StartsWith("Added AIKO-4 · Write a title", text);
        Assert.Contains("It went to AIKO, the deck of this folder.", text);
        Assert.Contains("Note: the title has 57 characters.", text);
        Assert.Contains("Note: the card has no checklist.", text);
        Assert.Equal("AIKO", reply.Book.Office.FindCard(4)!.Deck);
    }

    [Fact]
    public void Add_puts_the_checklist_into_the_description()
    {
        var reply = Call("office_add", """{"title":"Ship the tools","deck":"KL","description":"Why it matters.","checklist":["Server","Plugin"]}""");

        Assert.Equal("Why it matters.\n\n- [ ] Server\n- [ ] Plugin", reply.Book.Office.FindCard(4)!.Description);
        Assert.DoesNotContain("Note:", Text(reply));
    }

    /// "inbox" names the cards without a deck in office_add as in office_list. The smoke test of
    /// 2026-11-24 found it refused as an unknown deck.
    [Fact]
    public void Add_takes_inbox_as_the_cards_without_a_deck()
    {
        var reply = Call("office_add", """{"title":"Buy a cable","deck":"inbox"}""");

        Assert.False(IsError(reply));
        Assert.Null(reply.Book.Office.FindCard(4)!.Deck);
        Assert.Contains("It went to the inbox.", Text(reply));
    }

    /// The agent makes a duty that comes back, and changes or stops its repeat (D-471, D-507).
    [Fact]
    public void Add_and_edit_set_the_repeat_of_a_card()
    {
        var added = Call("office_add", """{"title":"Pay the bills","checklist":["Paid"],"repeat":"weekly"}""");
        Assert.False(IsError(added));
        Assert.Equal(CardRepeat.Weekly, added.Book.Office.FindCard(4)!.Repeat);

        var daily = Call("office_edit", """{"ref":"AIKO-1","repeat":"daily"}""");
        Assert.False(IsError(daily));
        Assert.Equal(CardRepeat.Daily, daily.Book.Office.FindCard(1)!.Repeat);

        var wrong = Call("office_add", """{"title":"X","repeat":"monthly"}""");
        Assert.True(IsError(wrong));
        Assert.False(wrong.Changed);
    }

    [Fact]
    public void Add_into_a_release_needs_the_owners_word()
    {
        var refused = Call("office_add", """{"title":"X","release":1}""");
        var asked = Call("office_add", """{"title":"X","release":1,"ownerAsked":true}""");

        Assert.True(IsError(refused));
        Assert.Contains("ownerAsked: true", Text(refused));
        Assert.False(refused.Changed);
        Assert.Equal(1, asked.Book.Office.FindCard(4)!.Release);
    }

    [Fact]
    public void Done_is_refused_with_the_number_of_open_items()
    {
        var reply = Call("office_move", """{"refs":["AIKO-1"],"when":"done"}""");

        Assert.True(IsError(reply));
        Assert.False(reply.Changed);
        Assert.StartsWith("Refused: AIKO-1 has 1 open checklist item.", Text(reply));
    }

    [Fact]
    public void After_the_last_tick_done_works_and_the_release_asks_for_its_criteria()
    {
        var ticked = Call("office_check", """{"ref":"AIKO-1","action":"tick","item":2}""");
        Assert.Equal("AIKO-1 checklist (2 of 2 done):\n  1. [x] One\n  2. [x] Two", Text(ticked));

        var done = Call("office_move", """{"refs":["1"],"when":"done","changed":"Карточки   закрываются\nс одной строкой"}""", ticked.Book.Office);

        Assert.False(IsError(done));
        Assert.Equal(Horizon.Done, done.Book.Office.FindCard(1)!.When);
        Assert.Equal("Карточки закрываются с одной строкой", done.Book.Office.FindCard(1)!.Changed);
        Assert.Contains("All its cards are done: offer the owner to go through the criteria", Text(done));
        Assert.Contains("Changed: Карточки закрываются с одной строкой", Text(Call("office_show", """{"refs":["AIKO-1"]}""", done.Book.Office)));

        var back = Call("office_move", """{"refs":["1"],"when":"today"}""", done.Book.Office);
        Assert.Null(back.Book.Office.FindCard(1)!.Changed);
    }

    [Fact]
    public void Done_asks_the_agent_what_changed_for_the_person_one_card_at_a_time()
    {
        var ticked = Call("office_check", """{"ref":"AIKO-1","action":"tick","item":2}""");

        var bare = Call("office_move", """{"refs":["1"],"when":"done"}""", ticked.Book.Office);
        Assert.True(IsError(bare));
        Assert.False(bare.Changed);
        Assert.StartsWith("Say in changed, in one line for the person, what changed now that AIKO-1 is done", Text(bare));
        Assert.True(IsError(Call("office_move", """{"refs":["1"],"when":"done","changed":"   "}""", ticked.Book.Office)));

        var duty = Call("office_add", """{"deck":"AIKO","title":"Read the inbox","when":"today","repeat":"daily"}""", ticked.Book.Office);
        var both = Call("office_move", """{"refs":["AIKO-1","AIKO-4"],"when":"done","changed":"One line"}""", duty.Book.Office);
        Assert.False(IsError(both));
        Assert.Equal("One line", both.Book.Office.FindCard(1)!.Changed);
        Assert.True(both.Book.Office.FindCard(4)!.Done);
        Assert.Null(both.Book.Office.FindCard(4)!.Changed);
    }

    [Fact]
    public void Check_adds_and_removes_items_and_refuses_a_number_out_of_range()
    {
        var added = Call("office_check", """{"ref":"AIKO-1","action":"add","text":"Three"}""");
        Assert.Contains("3. [ ] Three", Text(added));

        var removed = Call("office_check", """{"ref":"AIKO-1","action":"remove","item":2}""");
        Assert.Equal("Why.\n- [x] One", removed.Book.Office.FindCard(1)!.Description);

        Assert.True(IsError(Call("office_check", """{"ref":"AIKO-1","action":"tick","item":9}""")));
    }

    [Fact]
    public void A_comment_is_the_agents_and_a_long_one_gets_a_note()
    {
        var reply = Call("office_comment", """{"ref":"AIKO-2","body":"1\n2\n3\n4\n5\n6\n7"}""");

        Assert.Equal("agent", reply.Book.Office.FindCard(2)!.Comments[0].Author);
        Assert.Contains("Note: the comment is long.", Text(reply));
    }

    [Fact]
    public void Edit_changes_the_text_and_warns_about_a_long_description()
    {
        var reply = Call("office_edit", """{"ref":"AIKO-2","description":"One. Two. Three.\n- [ ] Item"}""");

        Assert.Equal("One. Two. Three.\n- [ ] Item", reply.Book.Office.FindCard(2)!.Description);
        Assert.Contains("Note: the description is longer than one or two sentences.", Text(reply));
        Assert.True(IsError(Call("office_edit", """{"ref":"AIKO-2"}""")));
    }

    [Fact]
    public void Move_takes_cards_along_the_row()
    {
        var reply = Call("office_move", """{"refs":["AIKO-2","#3"],"when":"today"}""");

        Assert.StartsWith("Today: AIKO-2, #3.", Text(reply));
        Assert.Equal([2, 3], OfficeDay.List(reply.Book.Office, Horizon.Today).Select(c => c.Number));

        var later = Call("office_move", """{"refs":["AIKO-2"],"when":"later"}""", reply.Book.Office);
        Assert.Equal(Horizon.Later, later.Book.Office.FindCard(2)!.When);
        Assert.True(IsError(Call("office_move", """{"refs":["AIKO-2"],"when":"someday"}""")));
    }

    [Fact]
    public void An_idea_that_becomes_a_blocker_is_called_an_idea()
    {
        var office = Sample();
        var idea = office.FindCard(3)! with { Type = CardType.Idea };

        var text = OfficeWords.BlockChangeText(office, idea, idea with { Type = CardType.Blocker });

        Assert.StartsWith("#3 was an idea and is a blocker now.", text);
    }

    [Fact]
    public void Block_and_unblock_set_and_take_off_the_links_of_a_blocker()
    {
        var blocked = Call("office_block", """{"ref":"#3","refs":["AIKO-1","AIKO-2"]}""");

        Assert.Equal("#3 was a task and is a blocker now. #3 blocks AIKO-1, AIKO-2 now.", Text(blocked));
        Assert.Equal(CardType.Blocker, blocked.Book.Office.FindCard(3)!.Type);
        Assert.Contains("blocked", Text(Call("office_list", "{}", blocked.Book.Office)));

        var loop = Call("office_block", """{"ref":"AIKO-1","refs":["#3"]}""", blocked.Book.Office);
        Assert.True(IsError(loop));
        Assert.StartsWith("Refused: AIKO-1 cannot block these cards", Text(loop));
        Assert.False(loop.Changed);

        var unblocked = Call("office_unblock", """{"ref":"#3","refs":["AIKO-1"]}""", blocked.Book.Office);
        Assert.Equal("#3 blocks AIKO-2 now.", Text(unblocked));
        Assert.Equal("#3 blocks AIKO-2, AIKO-1 now.", Text(Call("office_block", """{"ref":"#3","refs":["AIKO-1"]}""", unblocked.Book.Office)));
        var free = Call("office_unblock", """{"ref":"#3","refs":["AIKO-1","AIKO-2"]}""", blocked.Book.Office);
        Assert.Equal("#3 blocks no card now. It stays a blocker: office_edit changes its type.", Text(free));
        Assert.Equal(CardType.Blocker, free.Book.Office.FindCard(3)!.Type);
        Assert.True(IsError(Call("office_block", """{"ref":"#3","refs":["AIKO-9"]}""")));
    }

    // ---- the owner's word ----

    [Theory]
    [InlineData("office_set_release", """{"refs":["AIKO-2"],"release":1}""")]
    [InlineData("office_release_edit", """{"release":1,"name":"New name"}""")]
    [InlineData("office_release_edit", """{"release":1,"criterion":1,"criterionText":"Decks open"}""")]
    [InlineData("office_release_plan", """{"release":1,"column":"this_month"}""")]
    [InlineData("office_release_add", """{"deck":"AIKO","name":"Next"}""")]
    [InlineData("office_delete", """{"ref":"AIKO-2"}""")]
    [InlineData("office_archive", """{"refs":["AIKO-2"]}""")]
    [InlineData("office_deck_add", """{"name":"Kodiaks"}""")]
    [InlineData("office_deck_edit", """{"deck":"AIKO","name":"Aiko app"}""")]
    public void Release_changes_archive_and_delete_need_ownerAsked(string tool, string arguments)
    {
        var refused = Call(tool, arguments);
        Assert.True(IsError(refused));
        Assert.StartsWith("Refused: only the owner decides this", Text(refused));
        Assert.False(refused.Changed);

        var asked = Call(tool, arguments.Replace("}", ",\"ownerAsked\":true}"));
        Assert.False(IsError(asked), Text(asked));
        Assert.True(asked.Changed);
    }

    /// A deck made by the agent gets a code from its name when none is given, and the look the
    /// window would give it (2026-11-27: the agent could not make a deck at all).
    [Fact]
    public void Deck_add_makes_a_deck_with_a_code_from_its_name()
    {
        var reply = Call("office_deck_add", """{"name":"Code Crawler","kind":"product","icon":"gamepad","color":"teal","description":"My game.","ownerAsked":true}""");

        Assert.False(IsError(reply), Text(reply));
        var deck = reply.Book.Office.Decks[^1];
        Assert.Equal(("CC", "Code Crawler", DeckKind.Product, "gamepad", "teal", "My game."), (deck.Code, deck.Name, deck.Kind, deck.Icon, deck.Color, deck.Description));
        Assert.Equal("Made the deck CC · Code Crawler · product · icon gamepad · colour teal. Its code CC stays for good: the cards are numbered CC-1, CC-2 and so on.", Text(reply));
    }

    [Theory]
    [InlineData("""{"name":"Kodiaks","code":"AIKO","ownerAsked":true}""", "Refused: this deck code is taken.")]
    [InlineData("""{"name":" ","ownerAsked":true}""", "Refused: the text is empty.")]
    [InlineData("""{"name":"№ 1","ownerAsked":true}""", "No free code can be made from this name. Give a code: 2 to 6 Latin letters or digits, a letter first.")]
    [InlineData("""{"name":"Kodiaks","icon":"rocket","ownerAsked":true}""", "No icon rocket. Icons: ")]
    [InlineData("""{"name":"Kodiaks","color":"red","ownerAsked":true}""", "No colour red. Colours: coral, ")]
    [InlineData("""{"name":"Kodiaks","kind":"game","ownerAsked":true}""", "No kind game. A deck is a product or an area.")]
    public void Deck_add_says_what_is_wrong(string arguments, string start)
    {
        var reply = Call("office_deck_add", arguments);

        Assert.True(IsError(reply));
        Assert.StartsWith(start, Text(reply));
        Assert.False(reply.Changed);
    }

    /// One code is one deck in the whole Office (D-529): a code of the other environment is taken.
    [Fact]
    public void Deck_add_skips_and_refuses_a_code_of_the_other_environment()
    {
        var work = OfficeData.Empty with { Decks = [new OfficeDeck { Code = "SP", Name = "Small Projects" }] };
        var other = new DayPlanOffice("work", work, false);

        var made = Call("office_deck_add", """{"name":"Small Projects","ownerAsked":true}""", other: other);
        var given = Call("office_deck_add", """{"name":"Clocks","code":"SP","ownerAsked":true}""", other: other);

        Assert.Equal("SP2", made.Book.Office.Decks[^1].Code);
        Assert.True(IsError(given));
        Assert.StartsWith("Refused: this deck code is taken.", Text(given));
    }

    [Fact]
    public void Deck_edit_changes_only_what_it_is_given_and_keeps_the_code()
    {
        var reply = Call("office_deck_edit", """{"deck":"aiko","kind":"area","color":"olive","ownerAsked":true}""");

        Assert.False(IsError(reply), Text(reply));
        var deck = reply.Book.Office.FindDeck("AIKO")!;
        Assert.Equal(("AIKO", "Aiko", DeckKind.Area, "olive"), (deck.Code, deck.Name, deck.Kind, deck.Color));
        Assert.StartsWith("The deck is AIKO · Aiko · area · icon ", Text(reply));
    }

    /// The folder of a deck is where its sessions start (D-481): it stands first, an empty text
    /// takes it away, and a path that is not full is refused.
    [Fact]
    public void Deck_edit_sets_and_takes_away_the_folder()
    {
        var reply = Call("office_deck_edit", """{"deck":"AIKO","folder":"C:\\Work\\aiko\\","ownerAsked":true}""");
        Assert.False(IsError(reply), Text(reply));
        Assert.Equal("C:\\Work\\aiko\\", reply.Book.Office.FindDeck("AIKO")!.Folders[0]);
        Assert.EndsWith(" · folder C:\\Work\\aiko\\ now.", Text(reply));
        Assert.Equal("AIKO", OfficeRefs.DeckOfFolder(reply.Book.Office, "c:/work/aiko/src")?.Code);

        Assert.Equal(["/Users/me/b", "C:\\a"], OfficeDecks.WithFolder(["C:\\a", "/users/me/b/"], "/Users/me/b"));
        Assert.Empty(OfficeDecks.WithFolder(["C:\\a"], " "));
        Assert.True(IsError(Call("office_deck_edit", """{"deck":"AIKO","folder":"aiko","ownerAsked":true}""")));
    }

    [Theory]
    [InlineData("""{"deck":"AIKO","ownerAsked":true}""", "Nothing to change: give a name, a kind, an icon, a colour, a description or a folder.")]
    [InlineData("""{"deck":"NOPE","name":"X","ownerAsked":true}""", "Not found: deck NOPE.")]
    public void Deck_edit_says_what_is_wrong(string arguments, string start)
    {
        var reply = Call("office_deck_edit", arguments);

        Assert.True(IsError(reply));
        Assert.StartsWith(start, Text(reply));
    }

    [Fact]
    public void Archive_moves_the_card_into_the_archive_file()
    {
        var reply = Call("office_archive", """{"refs":["AIKO-2"],"ownerAsked":true}""");

        Assert.Null(reply.Book.Office.FindCard(2));
        Assert.Equal(2, Assert.Single(reply.Book.Archive.Cards).Number);
    }

    [Fact]
    public void Shipping_is_refused_even_with_the_owners_word()
    {
        var reply = Call("office_ship", """{"release":1,"ownerAsked":true}""");

        Assert.True(IsError(reply));
        Assert.StartsWith("Refused: only the owner ships a release", Text(reply));
        Assert.False(reply.Changed);
    }

    [Fact]
    public void The_agent_ticks_a_criterion_but_takes_a_tick_off_only_on_the_owners_word()
    {
        Assert.True(IsError(Call("office_tick_criterion", """{"release":1,"criterion":2}""")));
        var ticked = Call("office_tick_criterion", """{"release":1,"criterion":2,"now":"звать продактов в канал"}""");
        Assert.True(ticked.Book.Office.FindRelease(1)!.Criteria[1].Done);
        Assert.Equal("звать продактов в канал", ticked.Book.Office.FindRelease(1)!.Criteria[1].Now);
        Assert.Contains("     now: звать продактов в канал", Text(Call("office_release", """{"release":1}""", ticked.Book.Office)));

        Assert.True(IsError(Call("office_tick_criterion", """{"release":1,"criterion":2,"done":false}""", ticked.Book.Office)));
        var untick = Call("office_tick_criterion", """{"release":1,"criterion":2,"done":false,"ownerAsked":true}""", ticked.Book.Office);
        Assert.False(IsError(untick));
        Assert.Null(untick.Book.Office.FindRelease(1)!.Criteria[1].Now);
    }

    [Fact]
    public void Waves_are_made_on_the_owners_word_and_the_agent_lays_cards_into_them()
    {
        Assert.True(IsError(Call("office_wave_add", """{"release":1,"name":"Editors on Drafts"}""")));

        var added = Call("office_wave_add", """{"release":1,"name":"Editors on Drafts","ownerAsked":true}""");
        Assert.Equal("Added wave 1 · Editors on Drafts to release #1.", Text(added));

        var laid = Call("office_set_wave", """{"refs":["AIKO-1"],"wave":1}""", added.Book.Office);
        var live = Call("office_wave_live", """{"release":1,"wave":1}""", laid.Book.Office);
        var release = Text(Call("office_release", """{"release":1}""", live.Book.Office));

        Assert.Contains("Wave 1 · Editors on Drafts · live since", release);
        Assert.Contains("AIKO-1", release[release.IndexOf("Wave 1", StringComparison.Ordinal)..]);
        Assert.Contains("In wave 1 · Editors on Drafts · live", Text(Call("office_show", """{"refs":["AIKO-1"]}""", live.Book.Office)));

        var deleted = Call("office_wave_delete", """{"release":1,"wave":1,"ownerAsked":true}""", live.Book.Office);
        Assert.Null(deleted.Book.Office.FindCard(1)!.Wave);
        Assert.Equal(1, deleted.Book.Office.FindCard(1)!.Release);
    }

    [Fact]
    public void A_release_edit_with_one_refused_step_changes_nothing()
    {
        var reply = Call("office_release_edit", """{"release":1,"name":"New","criterion":9,"criterionText":"X","ownerAsked":true}""");

        Assert.True(IsError(reply));
        Assert.False(reply.Changed);
    }

    // ---- the day ----

    [Fact]
    public void Plan_day_proposes_within_the_sum_of_both_norms_and_changes_nothing()
    {
        // Only AIKO-1 stays free here: the second card and the inbox one are planned for tomorrow.
        var home = OfficeCards.Move(OfficeCards.Move(Sample(), 2, Horizon.Tomorrow, Now).Office, 3, Horizon.Tomorrow, Now).Office with { DailyNorm = 1 };
        var work = OtherOffice() with { DailyNorm = 1 };

        var reply = Call("office_plan_day", office: home, other: new DayPlanOffice("work", work, false));

        var text = Text(reply);
        Assert.StartsWith("Daily norm of both environments: 2. Today holds 0. Free: 2.", text);
        Assert.Contains("AIKO-1 · First", text);
        Assert.Contains("KL-1 · Lesson · Later · first in the queue of Later · in the environment work, take it in a session there", text);
        Assert.False(reply.Changed);
    }

    [Fact]
    public void Plan_day_applies_only_the_refs_of_this_environment()
    {
        var refused = Call("office_plan_day", """{"apply":true,"refs":["AIKO-1","KL-77"]}""");
        Assert.True(IsError(refused));
        Assert.False(refused.Changed);

        var applied = Call("office_plan_day", """{"apply":true,"refs":["AIKO-1"]}""");
        Assert.Equal([1], OfficeDay.List(applied.Book.Office, Horizon.Today).Select(c => c.Number));
    }

    // ---- the session ----

    [Fact]
    public void A_session_links_to_a_release_and_takes_its_next_card()
    {
        var reply = Call("office_session_link", """{"release":1}""");

        Assert.Equal("This session works on release #1 Aiko: Cards & Decks now: 0 of 1 cards done. Now: AIKO-1 · First · Today · release #1 Aiko: Cards & Decks · now in this session.", Text(reply));
        Assert.Equal(1, OfficeSessions.Of(reply.Book.Office, Session)!.Card);
    }

    /// A spoiled Office never reads as an empty one: the answer names the file and the environment,
    /// and the start of a session says the same.
    [Fact]
    public void A_spoiled_Office_is_named_and_never_read_as_empty()
    {
        Assert.StartsWith("Aiko could not read office.json of the environment work: the file is spoiled.", OfficeServer.SpoiledText("office.json", "work"));
        Assert.StartsWith("Aiko could not read office.json of this environment", OfficeServer.SpoiledText("office.json"));
        Assert.Contains("could not read archive.json", OfficeBridge.SpoiledStartOutput("archive.json"));
    }

    /// The daily norm warns and never refuses (D-606): the card comes into a full Today, and the
    /// answer asks the agent to tell the owner.
    [Fact]
    public void A_session_takes_a_card_into_a_full_Today_with_a_warning()
    {
        var office = OfficeCards.Move(Sample(), 1, Horizon.Today, Now).Office with { DailyNorm = 1 };

        var reply = Call("office_session_link", """{"ref":"AIKO-2"}""", office);

        Assert.False(IsError(reply));
        Assert.Equal(Horizon.Today, reply.Book.Office.FindCard(2)!.When);
        Assert.True(Text(reply).Contains("AIKO-2 came into a full Today.", StringComparison.Ordinal), Text(reply));
        Assert.Contains("Tell the owner in one line.", Text(reply));
    }

    [Fact]
    public void Next_skips_the_card_of_another_session_and_says_when_all_are_done()
    {
        var office = OfficeCards.SetRelease(Sample(), 2, 1, OfficeActor.Owner).Office;
        office = OfficeSessions.LinkToCard(office, "other", 1, Now).Office;
        office = OfficeSessions.LinkToRelease(office, Session, 1, Now).Office;

        var next = Call("office_session_next", office: office);
        Assert.StartsWith("Now: AIKO-2", Text(next));

        var taken = Call("office_session_next", """{"ref":"AIKO-1"}""", office);
        Assert.True(IsError(taken));
        Assert.Contains("another session works on AIKO-1", Text(taken));
    }

    [Fact]
    public void Another_card_asks_for_a_comment_on_the_one_left()
    {
        var office = OfficeCards.SetRelease(Sample(), 2, 1, OfficeActor.Owner).Office;
        office = OfficeSessions.LinkToCard(office, Session, 1, Now).Office;

        var text = Text(Call("office_session_next", """{"other":true}""", office));

        Assert.StartsWith("Now: AIKO-2", text);
        Assert.Contains("Before you leave AIKO-1, write a comment on it where you stopped.", text);
    }

    /// The start text after a compaction names the card the agent works on, not the one it was linked to.
    [Fact]
    public void A_change_in_a_checklist_moves_the_link_and_a_comment_does_not()
    {
        var office = OfficeCards.SetRelease(Sample(), 2, 1, OfficeActor.Owner).Office;
        office = OfficeSessions.LinkToCard(office, Session, 1, Now).Office;

        var checkedOff = Call("office_check", """{"ref":"AIKO-2","action":"add","text":"Step"}""", office).Book.Office;
        Assert.Equal(2, OfficeSessions.Of(checkedOff, Session)!.Card);

        var commented = Call("office_comment", """{"ref":"AIKO-1","body":"Stopped here."}""", checkedOff).Book.Office;
        Assert.Equal(2, OfficeSessions.Of(commented, Session)!.Card);
    }

    [Fact]
    public void Without_a_session_id_the_link_tools_say_so()
    {
        var reply = Call("office_session_link", """{"release":1}""", session: null);

        Assert.True(IsError(reply));
        Assert.StartsWith("This session has no Aiko session id", Text(reply));
    }

    [Fact]
    public void Unlink_leaves_the_cards_as_they_are()
    {
        var office = OfficeSessions.LinkToCard(Sample(), Session, 1, Now).Office;

        var reply = Call("office_session_unlink", office: office);

        Assert.Empty(reply.Book.Office.Sessions);
        Assert.Equal(office.Cards, reply.Book.Office.Cards);
    }

    internal static OfficeData OtherOffice()
    {
        var office = OfficeData.Empty with { Decks = [new OfficeDeck { Code = "KL", Name = "Kodiaks" }], DailyNorm = 3 };
        return OfficeCards.Add(office, "KL", "Lesson", Now, OfficeActor.Owner, "- [ ] Do").Office;
    }
}
