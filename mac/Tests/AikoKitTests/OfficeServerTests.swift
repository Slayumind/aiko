import Foundation
import Testing

@testable import AikoKit

/// The Office server, one line in and one line out, like the memory server: the protocol shapes
/// Claude Code reads, and the rules of D-469 as the agent meets them. The twin of
/// OfficeServerTests in Aiko.Core.Tests.
struct OfficeServerTests {
    static let now = OfficeMoment(2026, 11, 23, 10, 0, offsetMinutes: 60)

    static let folder = #"C:\Users\someone\projects\aiko"#

    static let session = "s-1"

    static func ask(
        _ line: String, _ office: OfficeData? = nil, session: String? = session, other: DayPlanOffice? = nil
    ) -> OfficeServerReply {
        OfficeServer.answer(line, OfficeServerInput(
            OfficeBook(office ?? sample(), .empty), now, "0.9.0", "home",
            session: session, folder: folder, others: { other.map { [$0] } ?? [] }))
    }

    static func call(
        _ tool: String, _ arguments: String = "{}", _ office: OfficeData? = nil,
        session: String? = session, other: DayPlanOffice? = nil
    ) -> OfficeServerReply {
        ask(
            #"{"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"\#(tool)","arguments":\#(arguments)}}"#,
            office, session: session, other: other)
    }

    static func json(_ reply: OfficeServerReply) -> JsonNode? {
        JsonNode.parse(reply.line)
    }

    static func text(_ reply: OfficeServerReply) -> String {
        json(reply)?["result"]?["content"]?.arrayValue?.first?["text"]?.stringValue ?? ""
    }

    static func isError(_ reply: OfficeServerReply) -> Bool {
        json(reply)?["result"]?["isError"]?.boolValue ?? false
    }

    /// AIKO-1 "First" in release 1 with one open item, AIKO-2 "Second" in Later, #3 in the inbox.
    /// The deck AIKO has the folder of the session.
    static func sample() -> OfficeData {
        var office = OfficeData()
        office.decks = [
            OfficeDeck(code: "AIKO", name: "Aiko").with { $0.folders = [folder] }, OfficeDeck(code: "KL", name: "Kodiaks"),
        ]
        office = OfficeCards.add(office, "AIKO", "First", now, .owner, description: "Why.\n- [x] One\n- [ ] Two").office
        office = OfficeCards.add(office, "AIKO", "Second", now, .owner).office
        office = OfficeCards.add(office, nil, "Loose", now, .owner).office
        office = OfficeReleases.add(office, "AIKO", "Aiko: Cards & Decks", "The Office in Aiko.", ["Decks work", "Cards work"], .owner).office
        return OfficeCards.setRelease(office, 1, 1, .owner).office
    }

    static func otherOffice() -> OfficeData {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "KL", name: "Kodiaks")]
        office.dailyNorm = 3
        return OfficeCards.add(office, "KL", "Lesson", now, .owner, description: "- [ ] Do").office
    }

    // ---- the protocol ----

    @Test
    func initializeNamesTheOfficeServer() {
        let reply = Self.ask(#"{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26"}}"#)

        let result = Self.json(reply)?["result"]
        #expect(result?["serverInfo"]?["name"]?.stringValue == "aiko-office")
        #expect(result?["protocolVersion"]?.stringValue == "2025-03-26")
        #expect(!reply.changed)
    }

    @Test
    func toolsListHasEveryToolWithADescriptionAndASchema() {
        let tools = Self.json(Self.ask(#"{"jsonrpc":"2.0","id":2,"method":"tools/list"}"#))?["result"]?["tools"]?.arrayValue ?? []

        let names = tools.compactMap { $0["name"]?.stringValue }
        #expect(names == OfficeToolList.all.map(\.name))
        #expect(names.contains("office_plan_day"))
        for tool in tools {
            #expect(tool["description"]?.stringValue?.isEmpty == false)
            #expect(tool["inputSchema"]?["type"]?.stringValue == "object")
            let properties = tool["inputSchema"]?["properties"]?.objectValue
            for required in tool["inputSchema"]?["required"]?.arrayValue ?? [] {
                #expect(properties?.contains(required.stringValue ?? "") == true)
            }
        }
    }

    @Test
    func onlyTheToolsOfTheStartOfASessionAlwaysLoad() {
        let tools = Self.json(Self.ask(#"{"jsonrpc":"2.0","id":2,"method":"tools/list"}"#))?["result"]?["tools"]?.arrayValue ?? []

        let always = tools.filter { $0.objectValue?.contains("_meta") == true }.compactMap { $0["name"]?.stringValue }
        #expect(always == ["office_list", "office_show", "office_focus"])
    }

    /// Claude Code runs a tool in plan mode only when it says it only reads (D-544): the six tools
    /// that read the Office say so, and every tool that changes it does not.
    @Test
    func onlyTheToolsThatReadSayTheyOnlyRead() {
        let tools = Self.json(Self.ask(#"{"jsonrpc":"2.0","id":2,"method":"tools/list"}"#))?["result"]?["tools"]?.arrayValue ?? []

        let reading = tools.filter { $0["annotations"]?["readOnlyHint"]?.boolValue == true }.compactMap { $0["name"]?.stringValue }
        #expect(reading == ["office_decks", "office_list", "office_show", "office_focus", "office_release", "office_roadmap"])
    }

    @Test
    func aNotificationGetsNoAnswerAndABadLineAParseError() {
        #expect(Self.ask(#"{"jsonrpc":"2.0","method":"notifications/initialized"}"#).line == nil)
        #expect(Self.json(Self.ask("not json"))?["error"]?["code"]?.int64Value == -32700)
    }

    @Test
    func onlyAToolCallReadsTheOffice() {
        #expect(OfficeServer.readsOffice(#"{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{}}"#))
        #expect(!OfficeServer.readsOffice(#"{"jsonrpc":"2.0","id":1,"method":"tools/list"}"#))
        #expect(!OfficeServer.readsOffice(#"{"jsonrpc":"2.0","method":"tools/call"}"#))
    }

    @Test
    func anUnknownToolIsAnErrorAndChangesNothing() {
        let reply = Self.call("office_fly")

        #expect(Self.isError(reply))
        #expect(!reply.changed)
    }

    // ---- reading ----

    @Test
    func listGivesShortLinesOfOpenCards() {
        let reply = Self.call("office_list")

        #expect(Self.text(reply) == "3 cards:\nAIKO-1 · First · Later · release #1 Aiko: Cards & Decks\nAIKO-2 · Second · Later\n#3 · Loose · Later")
        #expect(!reply.changed)
    }

    @Test
    func listFiltersByDeckStatusReleaseAndWords() {
        #expect(Self.text(Self.call("office_list", #"{"deck":"inbox"}"#)) == "1 card:\n#3 · Loose · Later")
        #expect(Self.text(Self.call("office_list", ##"{"release":"#1"}"##)).hasPrefix("1 card:\nAIKO-1"))
        #expect(Self.text(Self.call("office_list", #"{"when":"later","deck":"aiko"}"#)).hasPrefix("2 cards:\nAIKO-1"))
        #expect(Self.text(Self.call("office_list", #"{"when":"done","deck":"aiko"}"#)) == "No cards match.")
        #expect(Self.text(Self.call("office_list", #"{"query":"why"}"#)).hasPrefix("1 card:\nAIKO-1"))
        #expect(Self.isError(Self.call("office_list", #"{"deck":"NOPE"}"#)))
    }

    @Test(arguments: ["AIKO-1", "aiko-1", "#1", "1"])
    func showFindsACardByAnyFormOfItsReference(_ reference: String) {
        let text = Self.text(Self.call("office_show", #"{"refs":["\#(reference)"]}"#))

        #expect(text.hasPrefix("AIKO-1 · First"))
        #expect(text.contains("Checklist (1 of 2 done):\n  1. [x] One\n  2. [ ] Two"))
        #expect(text.contains("Why."))
    }

    @Test
    func showWithTheWrongDeckFindsNothing() {
        #expect(Self.isError(Self.call("office_show", #"{"refs":["KL-1"]}"#)))
    }

    @Test
    func showMarksTheCardASessionWorksOn() {
        let office = OfficeSessions.linkToCard(Self.sample(), "other", 1, Self.now).office

        #expect(Self.text(Self.call("office_show", #"{"refs":["AIKO-1"]}"#, office)).contains("Now in session other: another session works on it"))
        #expect(Self.text(Self.call("office_show", #"{"refs":["AIKO-1"]}"#, office, session: "other")).contains("Now in this session."))
    }

    @Test
    func focusShowsTheThreeListsAndTheNormOfBothEnvironments() {
        let office = OfficeCards.move(Self.sample(), 1, .today, Self.now).office
        let work = OfficeCards.move(Self.otherOffice(), 1, .today, Self.now).office

        let text = Self.text(Self.call("office_focus", "{}", office, other: DayPlanOffice("work", work, here: false)))

        #expect(text.hasPrefix("Environment home: Today holds 1 of its daily norm 5. Both environments: 2 of 8."))
        #expect(text.contains("Today (1):\n  AIKO-1 · First · Today · release #1 Aiko: Cards & Decks"))
        #expect(text.contains("Tomorrow (0):\n  (empty)"))
        #expect(text.contains("This week (0):"))
    }

    @Test
    func releaseShowsTheGoalCriteriaWithIdsAndTheCards() {
        let text = Self.text(Self.call("office_release", #"{"release":1}"#))

        #expect(text.contains("Cards: 0 of 1 done."))
        #expect(text.contains("Goal: The Office in Aiko."))
        #expect(text.contains("  1. [ ] Decks work\n  2. [ ] Cards work"))
    }

    @Test
    func roadmapTakesTheDeckOfTheFolder() {
        let text = Self.text(Self.call("office_roadmap"))

        #expect(text.hasPrefix("Roadmap of AIKO · Aiko"))
        #expect(text.contains("Later (1):\n  #1 Aiko: Cards & Decks · 0 of 1 cards done · criteria 0 of 2"))
    }

    // ---- cards ----

    @Test
    func addGoesToTheDeckOfTheFolderAndWarnsAboutTheForm() {
        let reply = Self.call("office_add", #"{"title":"Write a title that is far too long for one line of a list"}"#)

        let text = Self.text(reply)
        #expect(!Self.isError(reply))
        #expect(reply.changed)
        #expect(text.hasPrefix("Added AIKO-4 · Write a title"))
        #expect(text.contains("It went to AIKO, the deck of this folder."))
        #expect(text.contains("Note: the title has 57 characters."))
        #expect(text.contains("Note: the card has no checklist."))
        #expect(reply.book.office.findCard(4)?.deck == "AIKO")
    }

    @Test
    func addPutsTheChecklistIntoTheDescription() {
        let reply = Self.call(
            "office_add", #"{"title":"Ship the tools","deck":"KL","description":"Why it matters.","checklist":["Server","Plugin"]}"#)

        #expect(reply.book.office.findCard(4)?.description == "Why it matters.\n\n- [ ] Server\n- [ ] Plugin")
        #expect(!Self.text(reply).contains("Note:"))
    }

    /// "inbox" names the cards without a deck in office_add as in office_list. The smoke test of
    /// 2026-11-24 found it refused as an unknown deck.
    @Test
    func addTakesInboxAsTheCardsWithoutADeck() {
        let reply = Self.call("office_add", #"{"title":"Buy a cable","deck":"inbox"}"#)

        #expect(!Self.isError(reply))
        #expect(reply.book.office.findCard(4)?.deck == nil)
        #expect(Self.text(reply).contains("It went to the inbox."))
    }

    /// The agent makes a duty that comes back, and changes or stops its repeat (D-471, D-507).
    @Test
    func addAndEditSetTheRepeatOfACard() {
        let added = Self.call("office_add", #"{"title":"Pay the bills","checklist":["Paid"],"repeat":"weekly"}"#)
        #expect(!Self.isError(added))
        #expect(added.book.office.findCard(4)?.repeats == .weekly)

        let daily = Self.call("office_edit", #"{"ref":"AIKO-1","repeat":"daily"}"#)
        #expect(!Self.isError(daily))
        #expect(daily.book.office.findCard(1)?.repeats == .daily)

        let wrong = Self.call("office_add", #"{"title":"X","repeat":"monthly"}"#)
        #expect(Self.isError(wrong))
        #expect(!wrong.changed)
    }

    @Test
    func addIntoAReleaseNeedsTheOwnersWord() {
        let refused = Self.call("office_add", #"{"title":"X","release":1}"#)
        let asked = Self.call("office_add", #"{"title":"X","release":1,"ownerAsked":true}"#)

        #expect(Self.isError(refused))
        #expect(Self.text(refused).contains("ownerAsked: true"))
        #expect(!refused.changed)
        #expect(asked.book.office.findCard(4)?.release == 1)
    }

    @Test
    func doneIsRefusedWithTheNumberOfOpenItems() {
        let reply = Self.call("office_move", #"{"refs":["AIKO-1"],"when":"done"}"#)

        #expect(Self.isError(reply))
        #expect(!reply.changed)
        #expect(Self.text(reply).hasPrefix("Refused: AIKO-1 has 1 open checklist item."))
    }

    @Test
    func afterTheLastTickDoneWorksAndTheReleaseAsksForItsCriteria() {
        let ticked = Self.call("office_check", #"{"ref":"AIKO-1","action":"tick","item":2}"#)
        #expect(Self.text(ticked) == "AIKO-1 checklist (2 of 2 done):\n  1. [x] One\n  2. [x] Two")

        let done = Self.call("office_move", #"{"refs":["1"],"when":"done","changed":"Карточки   закрываются\nс одной строкой"}"#, ticked.book.office)

        #expect(!Self.isError(done))
        #expect(done.book.office.findCard(1)?.when == .done)
        #expect(done.book.office.findCard(1)?.changed == "Карточки закрываются с одной строкой")
        #expect(Self.text(done).contains("All its cards are done: offer the owner to go through the criteria"))
        #expect(Self.text(Self.call("office_show", #"{"refs":["AIKO-1"]}"#, done.book.office)).contains("Changed: Карточки закрываются с одной строкой"))

        let back = Self.call("office_move", #"{"refs":["1"],"when":"today"}"#, done.book.office)
        #expect(back.book.office.findCard(1)?.changed == nil)
    }

    @Test
    func doneAsksTheAgentWhatChangedForThePersonOneCardAtATime() {
        let ticked = Self.call("office_check", #"{"ref":"AIKO-1","action":"tick","item":2}"#)

        let bare = Self.call("office_move", #"{"refs":["1"],"when":"done"}"#, ticked.book.office)
        #expect(Self.isError(bare))
        #expect(!bare.changed)
        #expect(Self.text(bare).hasPrefix("Say in changed, in one line for the person, what changed now that AIKO-1 is done"))
        #expect(Self.isError(Self.call("office_move", #"{"refs":["1"],"when":"done","changed":"   "}"#, ticked.book.office)))

        let duty = Self.call("office_add", #"{"deck":"AIKO","title":"Read the inbox","when":"today","repeat":"daily"}"#, ticked.book.office)
        let both = Self.call("office_move", #"{"refs":["AIKO-1","AIKO-4"],"when":"done","changed":"One line"}"#, duty.book.office)
        #expect(!Self.isError(both))
        #expect(both.book.office.findCard(1)?.changed == "One line")
        #expect(both.book.office.findCard(4)?.done == true)
        #expect(both.book.office.findCard(4)?.changed == nil)
    }

    @Test
    func checkAddsAndRemovesItemsAndRefusesANumberOutOfRange() {
        let added = Self.call("office_check", #"{"ref":"AIKO-1","action":"add","text":"Three"}"#)
        #expect(Self.text(added).contains("3. [ ] Three"))

        let removed = Self.call("office_check", #"{"ref":"AIKO-1","action":"remove","item":2}"#)
        #expect(removed.book.office.findCard(1)?.description == "Why.\n- [x] One")

        #expect(Self.isError(Self.call("office_check", #"{"ref":"AIKO-1","action":"tick","item":9}"#)))
    }

    @Test
    func aCommentIsTheAgentsAndALongOneGetsANote() {
        let reply = Self.call("office_comment", #"{"ref":"AIKO-2","body":"1\n2\n3\n4\n5\n6\n7"}"#)

        #expect(reply.book.office.findCard(2)?.comments.first?.author == "agent")
        #expect(Self.text(reply).contains("Note: the comment is long."))
    }

    @Test
    func editChangesTheTextAndWarnsAboutALongDescription() {
        let reply = Self.call("office_edit", #"{"ref":"AIKO-2","description":"One. Two. Three.\n- [ ] Item"}"#)

        #expect(reply.book.office.findCard(2)?.description == "One. Two. Three.\n- [ ] Item")
        #expect(Self.text(reply).contains("Note: the description is longer than one or two sentences."))
        #expect(Self.isError(Self.call("office_edit", #"{"ref":"AIKO-2"}"#)))
    }

    @Test
    func moveTakesCardsAlongTheRow() {
        let reply = Self.call("office_move", ##"{"refs":["AIKO-2","#3"],"when":"today"}"##)

        #expect(Self.text(reply).hasPrefix("Today: AIKO-2, #3."))
        #expect(OfficeDay.list(reply.book.office, .today).map(\.number) == [2, 3])

        let later = Self.call("office_move", #"{"refs":["AIKO-2"],"when":"later"}"#, reply.book.office)
        #expect(later.book.office.findCard(2)?.when == .later)
        #expect(Self.isError(Self.call("office_move", #"{"refs":["AIKO-2"],"when":"someday"}"#)))
    }

    @Test
    func anIdeaThatBecomesABlockerIsCalledAnIdea() {
        let office = Self.sample()
        let idea = office.findCard(3)!.with { $0.type = .idea }

        let text = OfficeWords.blockChangeText(office, idea, idea.with { $0.type = .blocker })

        #expect(text.hasPrefix("#3 was an idea and is a blocker now."))
    }

    @Test
    func blockAndUnblockSetAndTakeOffTheLinksOfABlocker() {
        let blocked = Self.call("office_block", ##"{"ref":"#3","refs":["AIKO-1","AIKO-2"]}"##)

        #expect(Self.text(blocked) == "#3 was a task and is a blocker now. #3 blocks AIKO-1, AIKO-2 now.")
        #expect(blocked.book.office.findCard(3)?.type == .blocker)
        #expect(Self.text(Self.call("office_list", "{}", blocked.book.office)).contains("blocked"))

        let loop = Self.call("office_block", ##"{"ref":"AIKO-1","refs":["#3"]}"##, blocked.book.office)
        #expect(Self.isError(loop))
        #expect(Self.text(loop).hasPrefix("Refused: AIKO-1 cannot block these cards"))
        #expect(!loop.changed)

        let unblocked = Self.call("office_unblock", ##"{"ref":"#3","refs":["AIKO-1"]}"##, blocked.book.office)
        #expect(Self.text(unblocked) == "#3 blocks AIKO-2 now.")
        #expect(Self.text(Self.call("office_block", ##"{"ref":"#3","refs":["AIKO-1"]}"##, unblocked.book.office)) == "#3 blocks AIKO-2, AIKO-1 now.")
        let free = Self.call("office_unblock", ##"{"ref":"#3","refs":["AIKO-1","AIKO-2"]}"##, blocked.book.office)
        #expect(Self.text(free) == "#3 blocks no card now. It stays a blocker: office_edit changes its type.")
        #expect(free.book.office.findCard(3)?.type == .blocker)
        #expect(Self.isError(Self.call("office_block", ##"{"ref":"#3","refs":["AIKO-9"]}"##)))
    }

    // ---- the owner's word ----

    @Test(arguments: [
        ("office_set_release", #"{"refs":["AIKO-2"],"release":1}"#),
        ("office_release_edit", #"{"release":1,"name":"New name"}"#),
        ("office_release_edit", #"{"release":1,"criterion":1,"criterionText":"Decks open"}"#),
        ("office_release_plan", #"{"release":1,"column":"this_month"}"#),
        ("office_release_add", #"{"deck":"AIKO","name":"Next"}"#),
        ("office_delete", #"{"ref":"AIKO-2"}"#),
        ("office_archive", #"{"refs":["AIKO-2"]}"#),
        ("office_deck_add", #"{"name":"Kodiaks"}"#),
        ("office_deck_edit", #"{"deck":"AIKO","name":"Aiko app"}"#),
    ])
    func releaseChangesArchiveAndDeleteNeedOwnerAsked(_ tool: String, _ arguments: String) {
        let refused = Self.call(tool, arguments)
        #expect(Self.isError(refused))
        #expect(Self.text(refused).hasPrefix("Refused: only the owner decides this"))
        #expect(!refused.changed)

        let asked = Self.call(tool, arguments.replacingOccurrences(of: "}", with: ",\"ownerAsked\":true}"))
        #expect(!Self.isError(asked), "\(Self.text(asked))")
        #expect(asked.changed)
    }

    /// A deck made by the agent gets a code from its name when none is given, and the look the
    /// window would give it (2026-11-27: the agent could not make a deck at all).
    @Test
    func deckAddMakesADeckWithACodeFromItsName() {
        let reply = Self.call(
            "office_deck_add",
            #"{"name":"Code Crawler","kind":"product","icon":"gamepad","color":"teal","description":"My game.","ownerAsked":true}"#)

        #expect(!Self.isError(reply), "\(Self.text(reply))")
        let deck = reply.book.office.decks.last
        #expect(deck?.code == "CC" && deck?.name == "Code Crawler" && deck?.kind == .product)
        #expect(deck?.icon == "gamepad" && deck?.color == "teal" && deck?.description == "My game.")
        #expect(Self.text(reply) == "Made the deck CC · Code Crawler · product · icon gamepad · colour teal. Its code CC stays for good: the cards are numbered CC-1, CC-2 and so on.")
    }

    @Test(arguments: [
        (#"{"name":"Kodiaks","code":"AIKO","ownerAsked":true}"#, "Refused: this deck code is taken."),
        (#"{"name":" ","ownerAsked":true}"#, "Refused: the text is empty."),
        (#"{"name":"№ 1","ownerAsked":true}"#, "No free code can be made from this name. Give a code: 2 to 6 Latin letters or digits, a letter first."),
        (#"{"name":"Kodiaks","icon":"rocket","ownerAsked":true}"#, "No icon rocket. Icons: "),
        (#"{"name":"Kodiaks","color":"red","ownerAsked":true}"#, "No colour red. Colours: coral, "),
        (#"{"name":"Kodiaks","kind":"game","ownerAsked":true}"#, "No kind game. A deck is a product or an area."),
    ])
    func deckAddSaysWhatIsWrong(_ arguments: String, _ start: String) {
        let reply = Self.call("office_deck_add", arguments)

        #expect(Self.isError(reply))
        #expect(Self.text(reply).hasPrefix(start), "\(Self.text(reply))")
        #expect(!reply.changed)
    }

    /// One code is one deck in the whole Office (D-529): a code of the other environment is taken.
    @Test
    func deckAddSkipsAndRefusesACodeOfTheOtherEnvironment() {
        var work = OfficeData()
        work.decks = [OfficeDeck(code: "SP", name: "Small Projects")]
        let other = DayPlanOffice("work", work, here: false)

        let made = Self.call("office_deck_add", #"{"name":"Small Projects","ownerAsked":true}"#, other: other)
        let given = Self.call("office_deck_add", #"{"name":"Clocks","code":"SP","ownerAsked":true}"#, other: other)

        #expect(made.book.office.decks.last?.code == "SP2")
        #expect(Self.isError(given))
        #expect(Self.text(given).hasPrefix("Refused: this deck code is taken."), "\(Self.text(given))")
    }

    @Test
    func deckEditChangesOnlyWhatItIsGivenAndKeepsTheCode() {
        let reply = Self.call("office_deck_edit", #"{"deck":"aiko","kind":"area","color":"olive","ownerAsked":true}"#)

        #expect(!Self.isError(reply), "\(Self.text(reply))")
        let deck = reply.book.office.findDeck("AIKO")
        #expect(deck?.code == "AIKO" && deck?.name == "Aiko" && deck?.kind == .area && deck?.color == "olive")
        #expect(Self.text(reply).hasPrefix("The deck is AIKO · Aiko · area · icon "))
    }

    @Test(arguments: [
        (#"{"deck":"AIKO","ownerAsked":true}"#, "Nothing to change: give a name, a kind, an icon, a colour, a description or a folder."),
        (#"{"deck":"NOPE","name":"X","ownerAsked":true}"#, "Not found: deck NOPE."),
    ])
    func deckEditSaysWhatIsWrong(_ arguments: String, _ start: String) {
        let reply = Self.call("office_deck_edit", arguments)

        #expect(Self.isError(reply))
        #expect(Self.text(reply).hasPrefix(start), "\(Self.text(reply))")
    }

    @Test
    func archiveMovesTheCardIntoTheArchiveFile() {
        let reply = Self.call("office_archive", #"{"refs":["AIKO-2"],"ownerAsked":true}"#)

        #expect(reply.book.office.findCard(2) == nil)
        #expect(reply.book.archive.cards.map(\.number) == [2])
    }

    @Test
    func shippingIsRefusedEvenWithTheOwnersWord() {
        let reply = Self.call("office_ship", #"{"release":1,"ownerAsked":true}"#)

        #expect(Self.isError(reply))
        #expect(Self.text(reply).hasPrefix("Refused: only the owner ships a release"))
        #expect(!reply.changed)
    }

    @Test
    func theAgentTicksACriterionButTakesATickOffOnlyOnTheOwnersWord() {
        #expect(Self.isError(Self.call("office_tick_criterion", #"{"release":1,"criterion":2}"#)))
        let ticked = Self.call("office_tick_criterion", #"{"release":1,"criterion":2,"now":"звать продактов в канал"}"#)
        #expect(ticked.book.office.findRelease(1)?.criteria[1].done == true)
        #expect(ticked.book.office.findRelease(1)?.criteria[1].now == "звать продактов в канал")
        #expect(Self.text(Self.call("office_release", #"{"release":1}"#, ticked.book.office)).contains("     now: звать продактов в канал"))

        #expect(Self.isError(Self.call("office_tick_criterion", #"{"release":1,"criterion":2,"done":false}"#, ticked.book.office)))
        let untick = Self.call("office_tick_criterion", #"{"release":1,"criterion":2,"done":false,"ownerAsked":true}"#, ticked.book.office)
        #expect(!Self.isError(untick))
        #expect(untick.book.office.findRelease(1)?.criteria[1].now == nil)
    }

    @Test
    func wavesAreMadeOnTheOwnersWordAndTheAgentLaysCardsIntoThem() {
        #expect(Self.isError(Self.call("office_wave_add", #"{"release":1,"name":"Editors on Drafts"}"#)))

        let added = Self.call("office_wave_add", #"{"release":1,"name":"Editors on Drafts","ownerAsked":true}"#)
        #expect(Self.text(added) == "Added wave 1 · Editors on Drafts to release #1.")

        let laid = Self.call("office_set_wave", #"{"refs":["AIKO-1"],"wave":1}"#, added.book.office)
        let live = Self.call("office_wave_live", #"{"release":1,"wave":1}"#, laid.book.office)
        let release = Self.text(Self.call("office_release", #"{"release":1}"#, live.book.office))

        #expect(release.contains("Wave 1 · Editors on Drafts · live since"))
        #expect(release.range(of: "Wave 1").map { release[$0.lowerBound...].contains("AIKO-1") } == true)
        #expect(Self.text(Self.call("office_show", #"{"refs":["AIKO-1"]}"#, live.book.office)).contains("In wave 1 · Editors on Drafts · live"))

        let deleted = Self.call("office_wave_delete", #"{"release":1,"wave":1,"ownerAsked":true}"#, live.book.office)
        #expect(deleted.book.office.findCard(1)?.wave == nil)
        #expect(deleted.book.office.findCard(1)?.release == 1)
    }

    /// A spoiled Office never reads as an empty one: the answer names the file and the environment,
    /// and the start of a session says the same.
    @Test
    func aSpoiledOfficeIsNamedAndNeverReadAsEmpty() {
        #expect(OfficeServer.spoiledText("office.json", environment: "work").hasPrefix("Aiko could not read office.json of the environment work: the file is spoiled."))
        #expect(OfficeServer.spoiledText("office.json").hasPrefix("Aiko could not read office.json of this environment"))
        #expect(OfficeBridge.spoiledStartOutput("archive.json").contains("could not read archive.json"))
    }

    /// The daily norm warns and never refuses (D-606): the card comes into a full Today, and the
    /// answer asks the agent to tell the owner.
    @Test
    func aSessionTakesACardIntoAFullTodayWithAWarning() {
        let office = OfficeCards.move(Self.sample(), 1, .today, Self.now).office.with { $0.dailyNorm = 1 }

        let reply = Self.call("office_session_link", #"{"ref":"AIKO-2"}"#, office)

        #expect(!Self.isError(reply))
        #expect(reply.book.office.findCard(2)?.when == .today)
        #expect(Self.text(reply).contains("AIKO-2 came into a full Today."))
        #expect(Self.text(reply).contains("Tell the owner in one line."))
    }

    @Test
    func aReleaseEditWithOneRefusedStepChangesNothing() {
        let reply = Self.call("office_release_edit", #"{"release":1,"name":"New","criterion":9,"criterionText":"X","ownerAsked":true}"#)

        #expect(Self.isError(reply))
        #expect(!reply.changed)
    }

    // ---- the day ----

    @Test
    func planDayProposesWithinTheSumOfBothNormsAndChangesNothing() {
        // Only AIKO-1 stays free here: the second card and the inbox one are planned for tomorrow.
        var home = OfficeCards.move(Self.sample(), 2, .tomorrow, Self.now).office
        home = OfficeCards.move(home, 3, .tomorrow, Self.now).office.with { $0.dailyNorm = 1 }
        let work = Self.otherOffice().with { $0.dailyNorm = 1 }

        let reply = Self.call("office_plan_day", "{}", home, other: DayPlanOffice("work", work, here: false))

        let text = Self.text(reply)
        #expect(text.hasPrefix("Daily norm of both environments: 2. Today holds 0. Free: 2."))
        #expect(text.contains("AIKO-1 · First"))
        #expect(text.contains("KL-1 · Lesson · Later · first in the queue of Later · in the environment work, take it in a session there"))
        #expect(!reply.changed)
    }

    @Test
    func planDayAppliesOnlyTheRefsOfThisEnvironment() {
        let refused = Self.call("office_plan_day", #"{"apply":true,"refs":["AIKO-1","KL-77"]}"#)
        #expect(Self.isError(refused))
        #expect(!refused.changed)

        let applied = Self.call("office_plan_day", #"{"apply":true,"refs":["AIKO-1"]}"#)
        #expect(OfficeDay.list(applied.book.office, .today).map(\.number) == [1])
    }

    // ---- the session ----

    @Test
    func aSessionLinksToAReleaseAndTakesItsNextCard() {
        let reply = Self.call("office_session_link", #"{"release":1}"#)

        #expect(Self.text(reply) == "This session works on release #1 Aiko: Cards & Decks now: 0 of 1 cards done. Now: AIKO-1 · First · Today · release #1 Aiko: Cards & Decks · now in this session.")
        #expect(OfficeSessions.of(reply.book.office, Self.session)?.card == 1)
    }

    @Test
    func nextSkipsTheCardOfAnotherSessionAndSaysWhenAllAreDone() {
        var office = OfficeCards.setRelease(Self.sample(), 2, 1, .owner).office
        office = OfficeSessions.linkToCard(office, "other", 1, Self.now).office
        office = OfficeSessions.linkToRelease(office, Self.session, 1, Self.now).office

        let next = Self.call("office_session_next", "{}", office)
        #expect(Self.text(next).hasPrefix("Now: AIKO-2"))

        let taken = Self.call("office_session_next", #"{"ref":"AIKO-1"}"#, office)
        #expect(Self.isError(taken))
        #expect(Self.text(taken).contains("another session works on AIKO-1"))
    }

    @Test
    func anotherCardAsksForACommentOnTheOneLeft() {
        var office = OfficeCards.setRelease(Self.sample(), 2, 1, .owner).office
        office = OfficeSessions.linkToCard(office, Self.session, 1, Self.now).office

        let text = Self.text(Self.call("office_session_next", #"{"other":true}"#, office))

        #expect(text.hasPrefix("Now: AIKO-2"))
        #expect(text.contains("Before you leave AIKO-1, write a comment on it where you stopped."))
    }

    /// The start text after a compaction names the card the agent works on, not the one it was linked to.
    @Test
    func aChangeInAChecklistMovesTheLinkAndACommentDoesNot() {
        var office = OfficeCards.setRelease(Self.sample(), 2, 1, .owner).office
        office = OfficeSessions.linkToCard(office, Self.session, 1, Self.now).office

        let checkedOff = Self.call("office_check", #"{"ref":"AIKO-2","action":"add","text":"Step"}"#, office).book.office
        #expect(OfficeSessions.of(checkedOff, Self.session)?.card == 2)

        let commented = Self.call("office_comment", #"{"ref":"AIKO-1","body":"Stopped here."}"#, checkedOff).book.office
        #expect(OfficeSessions.of(commented, Self.session)?.card == 2)
    }

    @Test
    func withoutASessionIdTheLinkToolsSaySo() {
        let reply = Self.call("office_session_link", #"{"release":1}"#, session: nil)

        #expect(Self.isError(reply))
        #expect(Self.text(reply).hasPrefix("This session has no Aiko session id"))
    }

    @Test
    func unlinkLeavesTheCardsAsTheyAre() {
        let office = OfficeSessions.linkToCard(Self.sample(), Self.session, 1, Self.now).office

        let reply = Self.call("office_session_unlink", "{}", office)

        #expect(reply.book.office.sessions.isEmpty)
        #expect(reply.book.office.cards == office.cards)
    }
}
