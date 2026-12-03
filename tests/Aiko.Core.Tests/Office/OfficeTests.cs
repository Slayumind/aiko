using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

public class OfficeTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1));

    private static readonly DateOnly Monday = new(2026, 11, 23);

    [Fact]
    public void The_file_keeps_every_field_and_the_words_as_typed()
    {
        var office = Sample();
        office = OfficeCards.Comment(office, 1, "Готово, «ёлочки» и \"кавычки\"", "agent", Now).Office;
        office = OfficeDay.SetFocus(office, 1, FocusList.Today, OfficeActor.Owner).Office;

        var json = OfficeFile.Write(office);
        var read = OfficeFile.ReadOffice(json);

        Assert.False(read.Spoiled);
        Assert.Contains("«ёлочки»", json);
        Assert.Contains("\"status\": \"Todo\"", json);
        Assert.Equal(json, OfficeFile.Write(read.Value));
    }

    /// The whole release in focus for today: its open cards, To do before Backlog, each in its
    /// place in the deck. A done card stays out, and a card already in Today keeps its place.
    [Fact]
    public void A_release_goes_into_focus_with_its_open_cards()
    {
        var office = OfficeData.Empty with
        {
            Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko" }],
            Releases = [new OfficeRelease { Number = 1, Deck = "AIKO", Name = "Cards & Decks" }],
        };
        foreach (var (title, status) in new[] { ("Backlog one", CardStatus.Backlog), ("To do one", CardStatus.Todo), ("Done one", CardStatus.Done), ("In today", CardStatus.Todo) })
        {
            office = OfficeCards.Add(office, "AIKO", title, Now, OfficeActor.Owner, status: status, release: 1).Office;
        }

        office = OfficeCards.Add(office, "AIKO", "Other release", Now, OfficeActor.Owner, status: CardStatus.Todo).Office;
        office = OfficeDay.SetFocus(office, 4, FocusList.Today, OfficeActor.Owner).Office;

        var result = OfficeDay.FocusRelease(office, 1, FocusList.Today, OfficeActor.Owner);

        Assert.Equal(2, result.Count);
        Assert.Equal(["In today", "To do one", "Backlog one"], OfficeDay.List(result.Office, FocusList.Today).Select(c => c.Title));
        Assert.Equal(OfficeRefusal.NotFound, OfficeDay.FocusRelease(office, 9, FocusList.Today, OfficeActor.Owner).Refusal);
    }
    /// A key the file does not have reads as the default of the model, not as the empty value of its
    /// type: a file written before the daily norm had its norm read as 0, a card without a
    /// description lost the key on the next write. The Mac port found it (2026-11-24).
    [Fact]
    public void A_missing_key_reads_as_the_default_of_the_model()
    {
        var office = OfficeFile.ReadOffice("""
            { "schema": 1, "decks": [{ "code": "AIKO", "name": "Aiko" }],
              "cards": [{ "number": 1, "title": "T", "created": "2026-11-23T10:00:00+00:00" }] }
            """).Value;
        var defaults = new OfficeDeck { Code = "X", Name = "X" };

        Assert.Equal(OfficeData.DefaultDailyNorm, office.DailyNorm);
        Assert.Equal("", office.FindCard(1)!.Description);
        Assert.Equal((defaults.Icon, defaults.Color, defaults.Kind), (office.Decks[0].Icon, office.Decks[0].Color, office.Decks[0].Kind));
        Assert.Equal(OfficeFile.Write(OfficeFile.ReadOffice(OfficeFile.Write(office)).Value), OfficeFile.Write(office));
        Assert.Contains("\"description\": \"\"", OfficeFile.Write(office));
    }

    [Fact]
    public void A_file_that_is_not_an_Office_or_from_a_newer_Aiko_is_spoiled()
    {
        Assert.True(OfficeFile.ReadOffice("[1]").Spoiled);
        Assert.True(OfficeFile.ReadOffice("{\"schema\": 99}").Spoiled);
        Assert.False(OfficeFile.ReadOffice("").Spoiled);
        Assert.False(OfficeFile.ReadArchive(null).Spoiled);
    }

    [Fact]
    public void Card_numbers_are_never_used_twice()
    {
        var office = Sample();
        var deleted = OfficeCards.Delete(office, 2, OfficeActor.Owner).Office;
        var added = OfficeCards.Add(deleted, "AIKO", "Next", Now, OfficeActor.Agent);

        Assert.Equal(3, added.Number);
    }

    [Fact]
    public void A_deck_code_is_two_to_six_letters_or_digits_with_a_letter_first()
    {
        var office = Sample();

        Assert.Equal(OfficeRefusal.BadCode, OfficeCards.AddDeck(office, new OfficeDeck { Code = "1A", Name = "X" }, OfficeActor.Owner).Refusal);
        Assert.Equal(OfficeRefusal.CodeTaken, OfficeCards.AddDeck(office, new OfficeDeck { Code = "aiko", Name = "X" }, OfficeActor.Owner).Refusal);
        Assert.Equal("KL", OfficeCards.AddDeck(office, new OfficeDeck { Code = "kl", Name = "Kodiaks" }, OfficeActor.Owner).Office.Decks[^1].Code);
    }

    [Fact]
    public void Done_is_refused_while_the_checklist_has_open_items()
    {
        var office = Sample();

        var refused = OfficeCards.Done(office, 1, Now);
        Assert.Equal(OfficeRefusal.OpenChecklist, refused.Refusal);
        Assert.Equal(1, refused.Count);

        var ticked = OfficeCards.SetChecklistItem(office, 1, 1, true).Office;
        var done = OfficeCards.Done(ticked, 1, Now);
        Assert.True(done.Done);
        Assert.Equal(Now, done.Office.FindCard(1)!.DoneAt);
    }

    [Fact]
    public void The_agent_changes_no_release_without_the_owners_word()
    {
        var office = Sample();

        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeCards.SetRelease(office, 2, 1, OfficeActor.Agent).Refusal);
        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeReleases.Edit(office, 1, OfficeActor.Agent, name: "New").Refusal);
        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeCards.Add(office, "AIKO", "X", Now, OfficeActor.Agent, release: 1).Refusal);
        Assert.True(OfficeCards.SetRelease(office, 2, 1, OfficeActor.AgentOnRequest).Done);
        Assert.True(OfficeReleases.Tick(office, 1, 1, true, OfficeActor.Agent).Done);
        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeReleases.Tick(office, 1, 1, false, OfficeActor.Agent).Refusal);
        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeReleases.Ship(office, 1, Now, OfficeActor.AgentOnRequest).Refusal);
    }

    [Fact]
    public void Blockers_make_no_loops()
    {
        var office = OfficeCards.Block(Sample(), 2, [1]).Office;

        Assert.Equal(CardType.Blocker, office.FindCard(2)!.Type);
        Assert.Equal(OfficeRefusal.BlockLoop, OfficeCards.Block(office, 1, [2]).Refusal);
        Assert.Equal(OfficeRefusal.BlockLoop, OfficeCards.Block(office, 1, [1]).Refusal);
        Assert.Equal([2], OfficeCards.BlockersOf(office, 1).Select(c => c.Number));
    }

    [Fact]
    public void A_card_lands_above_the_card_it_is_dropped_on()
    {
        var office = OfficeCards.Add(Sample(), "AIKO", "Third", Now, OfficeActor.Owner).Office;

        var moved = OfficeCards.Place(office, 3, CardStatus.Backlog, Now, OfficeActor.Owner, before: 2).Office;

        Assert.Equal([1, 3, 2], OfficeCards.Column(moved, "AIKO", CardStatus.Backlog).Select(c => c.Number));
    }

    [Fact]
    public void A_card_taken_into_focus_moves_to_To_do()
    {
        var office = OfficeDay.SetFocus(Sample(), 2, FocusList.Week, OfficeActor.Owner).Office;

        Assert.Equal(CardStatus.Todo, office.FindCard(2)!.Status);
        Assert.Equal(FocusList.Week, office.FindCard(2)!.Focus!.List);
        Assert.Equal(OfficeRefusal.DoneCard, OfficeDay.SetFocus(Done(office, 2), 2, FocusList.Today, OfficeActor.Owner).Refusal);
    }

    [Fact]
    public void A_new_day_keeps_the_promise_and_brings_tomorrow_in()
    {
        var office = Sample() with { Day = Monday };
        office = OfficeCards.Add(office, "AIKO", "Third", Now, OfficeActor.Owner).Office;
        office = OfficeDay.SetFocus(office, 1, FocusList.Today, OfficeActor.Owner).Office;
        office = OfficeDay.SetFocus(office, 2, FocusList.Today, OfficeActor.Owner).Office;
        office = OfficeDay.SetFocus(office, 3, FocusList.Tomorrow, OfficeActor.Owner).Office;
        office = Done(office, 2);

        var tuesday = OfficeDay.Roll(office, Monday.AddDays(1));

        Assert.Equal([1, 3], OfficeDay.List(tuesday, FocusList.Today).Select(c => c.Number));
        Assert.Null(tuesday.FindCard(2)!.Focus);
        Assert.Equal(Monday.AddDays(1), tuesday.Day);
    }

    [Fact]
    public void Closing_the_day_sends_what_is_not_done_to_tomorrow()
    {
        var office = OfficeDay.SetFocus(Sample() with { Day = Monday }, 1, FocusList.Today, OfficeActor.Owner).Office;

        var closed = OfficeDay.CloseDay(office);

        Assert.Equal(FocusList.Tomorrow, closed.FindCard(1)!.Focus!.List);
        Assert.Equal(FocusList.Today, OfficeDay.Roll(closed, Monday.AddDays(1)).FindCard(1)!.Focus!.List);
    }

    [Fact]
    public void Later_this_week_is_cleared_on_a_new_week()
    {
        var office = OfficeDay.SetFocus(Sample() with { Day = Monday }, 1, FocusList.Week, OfficeActor.Owner).Office;

        Assert.NotNull(OfficeDay.Roll(office, Monday.AddDays(6)).FindCard(1)!.Focus);
        Assert.Null(OfficeDay.Roll(office, Monday.AddDays(7)).FindCard(1)!.Focus);
        Assert.Equal(CardStatus.Todo, OfficeDay.Roll(office, Monday.AddDays(7)).FindCard(1)!.Status);
    }

    [Fact]
    public void A_daily_card_comes_back_into_today_after_it_is_done()
    {
        var office = OfficeDay.SetRepeat(Sample() with { Day = Monday }, 2, CardRepeat.Daily, Monday).Office;
        Assert.Equal(FocusList.Today, office.FindCard(2)!.Focus!.List);

        office = Done(office, 2);
        Assert.Equal(FocusList.Today, office.FindCard(2)!.Focus!.List);

        var tuesday = OfficeDay.Roll(office, Monday.AddDays(1));
        var card = tuesday.FindCard(2)!;
        Assert.Equal(CardStatus.Todo, card.Status);
        Assert.Equal(FocusList.Today, card.Focus!.List);
        Assert.Null(card.DoneAt);
    }

    [Fact]
    public void A_daily_card_not_done_is_not_copied_and_stays_in_today()
    {
        var office = OfficeDay.SetRepeat(Sample() with { Day = Monday }, 2, CardRepeat.Daily, Monday).Office;

        var tuesday = OfficeDay.Roll(office, Monday.AddDays(1));

        Assert.Single(tuesday.Cards, c => c.Title == "Second");
        Assert.Equal(FocusList.Today, tuesday.FindCard(2)!.Focus!.List);
    }

    [Fact]
    public void A_weekly_card_comes_first_in_later_this_week_on_Monday()
    {
        var office = OfficeDay.SetFocus(Sample() with { Day = Monday }, 1, FocusList.Week, OfficeActor.Owner).Office;
        office = OfficeDay.SetRepeat(office, 2, CardRepeat.Weekly, Monday).Office;
        office = OfficeDay.Skip(office, 2, Monday).Office;
        Assert.Equal(CardStatus.Backlog, office.FindCard(2)!.Status);
        Assert.Equal(Monday.AddDays(7), office.FindCard(2)!.RepeatsOn);

        var next = OfficeDay.Roll(office, Monday.AddDays(7));

        Assert.Equal(2, OfficeDay.List(next, FocusList.Week)[0].Number);
    }

    [Fact]
    public void Only_the_owner_marks_a_card_as_must()
    {
        var office = OfficeDay.SetFocus(Sample(), 1, FocusList.Week, OfficeActor.Owner).Office;

        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeDay.SetMust(office, 1, true, OfficeActor.AgentOnRequest).Refusal);
        var must = OfficeDay.SetMust(office, 1, true, OfficeActor.Owner).Office.FindCard(1)!.Focus!;
        Assert.True(must.Must);
        Assert.Equal(FocusList.Today, must.List);
    }

    [Fact]
    public void Moving_a_promise_that_was_not_kept_is_written_down()
    {
        var office = Sample();
        office = OfficeReleases.Plan(office, 1, RoadmapColumn.ThisMonth, new DateOnly(2026, 10, 5), OfficeActor.Owner).Office;
        Assert.Equal("2026-10", office.FindRelease(1)!.Month);

        var moved = OfficeReleases.Plan(office, 1, RoadmapColumn.NextMonth, Monday, OfficeActor.Owner).Office.FindRelease(1)!;

        Assert.Equal("2026-12", moved.Month);
        Assert.Equal(new ReleaseMove { From = "2026-10", To = "2026-12", On = Monday }, Assert.Single(moved.Moves));
        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeReleases.Plan(office, 1, RoadmapColumn.Later, Monday, OfficeActor.Agent).Refusal);
    }

    [Fact]
    public void Archive_takes_cards_out_and_restore_brings_them_back()
    {
        var book = new OfficeBook(OfficeCards.Block(Sample(), 2, [1]).Office, OfficeArchive.Empty);

        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeArchiving.Archive(book, [1], Now, OfficeActor.Agent).Refusal);
        var archived = OfficeArchiving.Archive(book, [1], Now, OfficeActor.Owner).Book;
        Assert.Null(archived.Office.FindCard(1));
        Assert.Empty(archived.Office.FindCard(2)!.Blocks);
        Assert.Equal(Now, Assert.Single(archived.Archive.Cards).ArchivedAt);

        var back = OfficeArchiving.Restore(archived, 1).Book;
        Assert.Equal(CardStatus.Todo, back.Office.FindCard(1)!.Status);
        Assert.Null(back.Office.FindCard(1)!.ArchivedAt);
        Assert.Empty(back.Archive.Cards);

        Assert.Empty(OfficeArchiving.Delete(archived, 1, OfficeActor.Owner).Book.Archive.Cards);
    }

    [Fact]
    public void Archive_search_finds_by_card_or_release_newest_first()
    {
        var archive = new OfficeArchive
        {
            Cards =
            [
                Card(1, "Old one") with { ArchivedAt = Now.AddDays(-40), Release = 1 },
                Card(2, "New one") with { ArchivedAt = Now },
                Card(3, "Other") with { ArchivedAt = Now.AddDays(-1) },
            ],
        };

        Assert.Equal([2, 3, 1], OfficeArchiving.Search(archive, null, _ => null).Select(c => c.Number));
        Assert.Equal([2, 1], OfficeArchiving.Search(archive, "ONE", _ => null).Select(c => c.Number));
        Assert.Equal([1], OfficeArchiving.Search(archive, "cards &", r => r == 1 ? "Cards & Decks" : null).Select(c => c.Number));
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(1, 2, false)]
    [InlineData(2, 2, true)]
    public void Criteria_are_closed_only_when_there_are_some_and_all_are_ticked(int done, int all, bool closed) =>
        Assert.Equal(closed, OfficeReleases.CriteriaClosed(done, all));

    [Fact]
    public void A_second_session_does_not_take_the_card_another_one_works_on()
    {
        var office = OfficeCards.SetRelease(Sample(), 2, 1, OfficeActor.Owner).Office;
        office = OfficeSessions.LinkToCard(office, "s1", 1, Now).Office;

        Assert.Equal(OfficeRefusal.TakenBySession, OfficeSessions.LinkToCard(office, "s2", 1, Now).Refusal);
        office = OfficeSessions.LinkToRelease(office, "s2", 1, Now).Office;
        Assert.Equal(2, OfficeSessions.NextCard(office, 1, "s2")!.Number);
        Assert.Equal(1, OfficeSessions.NextCard(office, 1, "s1")!.Number);
        Assert.Equal((0, 2), OfficeReleases.Progress(office, 1));

        Assert.Null(OfficeSessions.Of(OfficeSessions.KeepOnly(office, new HashSet<string> { "s2" }), "s1"));
    }

    /// The terminal says the release with its criteria ticked, or the title of a card without a
    /// release, and nothing for a session without a link (D-497, D-498, D-530).
    [Fact]
    public void The_terminal_line_names_the_release_or_the_lone_card()
    {
        var office = OfficeSessions.LinkToRelease(Sample(), "s1", 1, Now).Office;
        office = OfficeSessions.LinkToCard(office, "s2", 2, Now).Office;

        Assert.Equal(new SessionLine("AIKO", 1, null, "Aiko: Cards & Decks", 0, 1), OfficeSessions.Line(office, "s1"));
        office = OfficeReleases.AddCriterion(office, 1, "Releases work", OfficeActor.Owner).Office;
        office = OfficeReleases.Tick(office, 1, 1, true, OfficeActor.Owner).Office;
        Assert.Equal(new SessionLine("AIKO", 1, null, "Aiko: Cards & Decks", 1, 2), OfficeSessions.Line(office, "s1"));
        office = OfficeReleases.RemoveCriterion(office, 1, 1, OfficeActor.Owner).Office;
        office = OfficeReleases.RemoveCriterion(office, 1, 2, OfficeActor.Owner).Office;
        Assert.Equal(new SessionLine("AIKO", 1, null, "Aiko: Cards & Decks", 0, 0), OfficeSessions.Line(office, "s1"));
        Assert.Equal(new SessionLine("AIKO", null, 2, "Second", 0, 0), OfficeSessions.Line(office, "s2"));
        Assert.Null(OfficeSessions.Line(office, "s3"));
        Assert.Null(OfficeSessions.Line(OfficeReleases.Delete(office, 1, OfficeActor.Owner).Office, "s1"));
    }

    [Fact]
    public void Every_environment_gets_its_Office_folder_first_and_keeps_it_bound()
    {
        var settings = new EnvironmentSettings(
        [
            new AikoEnvironment("Aiko", [@"C:\Users\me\.claude"]) { ProjectFolders = [@"D:\code"] },
            new AikoEnvironment("Work", [@"C:\Users\me\.claude-work"]) { OfficeFolder = @"E:\office" },
        ]);

        var (ensured, changed) = OfficeFolders.Ensure(settings, PlatformConventions.Windows, @"C:\Users\me");

        Assert.True(changed);
        Assert.Equal([@"C:\Users\me\Aiko\office-aiko", @"D:\code"], ensured.Environments[0].ProjectFolders);
        Assert.Equal([@"E:\office"], ensured.Environments[1].ProjectFolders);
        Assert.False(OfficeFolders.Ensure(ensured, PlatformConventions.Windows, @"C:\Users\me").Changed);

        Assert.Equal(ensured, EnvironmentEdits.Unbind(ensured, @"E:\office\"));
        Assert.Equal(ensured, EnvironmentEdits.Bind(ensured, @"E:\office", "Aiko"));
        Assert.Equal(@"E:\office", EnvironmentSettings.FromJson(ensured.ToJson()).Environments[1].OfficeFolder);
        Assert.Equal("Work", ProjectBinding.EnvironmentFor(@"E:\office", ensured, @"C:\Users\me")!.Name);
    }

    [Fact]
    public void The_Office_folder_is_the_first_group_of_sessions_even_when_empty()
    {
        var sessions = Aiko.Core.Terminal.TerminalSessions.Empty.Add("s1", "Aiko", @"D:\code", "code", 1);

        var groups = sessions.Groups("Aiko", pinned: @"C:\Users\me\Aiko\office-aiko");

        Assert.Equal([@"C:\Users\me\Aiko\office-aiko", @"D:\code"], groups.Select(g => g.Folder));
        Assert.Empty(groups[0].Sessions);
        Assert.Equal([@"D:\code"], sessions.Groups("Aiko").Select(g => g.Folder));
    }

    [Fact]
    public void A_file_without_empty_lists_reads_with_empty_lists()
    {
        var json = """{"schema": 1, "decks": [{"code": "AIKO", "name": "Aiko"}], "releases": [{"number": 1, "deck": "AIKO", "name": "R", "month": "2026-10"}], "cards": [{"number": 1, "title": "T", "created": "2026-11-23T10:00:00+01:00"}]}""";

        var office = OfficeFile.ReadOffice(json).Value;

        Assert.Empty(office.Releases[0].Moves);
        Assert.Empty(office.Cards[0].Blocks);
        Assert.Empty(office.Decks[0].Folders);
        Assert.True(OfficeReleases.Plan(office, 1, RoadmapColumn.Later, Monday, OfficeActor.Owner).Done);
    }

    [Fact]
    public void The_day_load_counts_this_environment_and_both_against_their_norms()
    {
        var here = Sample() with { DailyNorm = 1 };
        here = OfficeDay.SetFocus(here, 1, FocusList.Today, OfficeActor.Owner).Office;
        here = OfficeDay.SetFocus(here, 2, FocusList.Today, OfficeActor.Owner).Office;
        here = Done(here, 2);
        var other = Sample() with { DailyNorm = 5 };
        other = OfficeDay.SetFocus(other, 1, FocusList.Today, OfficeActor.Owner).Office;
        other = OfficeDay.SetFocus(other, 2, FocusList.Tomorrow, OfficeActor.Owner).Office;

        var alone = OfficeDay.Load(here, []);
        var both = OfficeDay.Load(here, [other]);

        Assert.Equal(new DayLoad(2, 1, 1, 2, 1, false), alone);
        Assert.True(alone.Over);
        Assert.Equal((3, 6, true), (both.BothTaken, both.BothNorm, both.HasOthers));
        Assert.False(both.BothOver);
    }

    private static OfficeData Sample()
    {
        var office = OfficeData.Empty with
        {
            Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko", Icon = "aiko", Color = "indigo" }],
        };
        office = OfficeCards.Add(office, "AIKO", "First", Now, OfficeActor.Owner, "Why.\n- [x] One\n- [ ] Two").Office;
        office = OfficeCards.Add(office, "AIKO", "Second", Now, OfficeActor.Owner).Office;
        office = OfficeReleases.Add(office, "AIKO", "Aiko: Cards & Decks", "The Office in Aiko.", ["Decks work"], OfficeActor.Owner).Office;
        return OfficeCards.SetRelease(office, 1, 1, OfficeActor.Owner).Office;
    }

    private static OfficeData Done(OfficeData office, int number)
    {
        var result = OfficeCards.Done(office, number, Now);
        Assert.True(result.Done);
        return result.Office;
    }

    private static OfficeCard Card(int number, string title) =>
        new() { Number = number, Deck = "AIKO", Title = title, Created = Now };
}
