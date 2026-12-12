import Foundation

/// What a read of office.json or archive.json gave. Spoiled means the text was there and was not an
/// Office of a schema Aiko knows: the caller keeps that file aside as .bad before it writes, the
/// same rule as the memory (StoredFile).
public struct OfficeRead<T: Sendable & Equatable>: Sendable, Equatable {
    public let value: T
    public let spoiled: Bool

    public init(_ value: T, spoiled: Bool) {
        self.value = value
        self.spoiled = spoiled
    }
}

/// office.json and archive.json, byte for byte as System.Text.Json writes them on Windows: two
/// spaces of indent, the keys in the order of the C# records, no key for a value that is nil, enum
/// names as they are spelled in C#, and "firstFreeCard" and "firstFreeRelease" at the end, because
/// Windows writes every public property, computed ones too. Lines end with "\n" here; Windows ends
/// them with "\r\n", and each side reads both.
public enum OfficeFile {
    public static let officeName = "office.json"
    public static let archiveName = "archive.json"
    public static let backupsName = "backups"

    public static func readOffice(_ json: String?) -> OfficeRead<OfficeData> {
        read(json, .empty) { root in
            let office = try OfficeJson.office(OfficeMigration.toHorizons(root))
            return (office, office.schema <= OfficeData.currentSchema)
        }
    }

    public static func readArchive(_ json: String?) -> OfficeRead<OfficeArchive> {
        read(json, .empty) { root in
            let archive = try OfficeJson.archive(OfficeMigration.toHorizons(root))
            return (archive, archive.schema <= OfficeArchive.currentSchema)
        }
    }

    public static func write(_ office: OfficeData) -> String {
        let written = office.with {
            $0.schema = OfficeData.currentSchema
            $0.nextCard = office.firstFreeCard
            $0.nextRelease = office.firstFreeRelease
        }
        return text(OfficeJson.node(written))
    }

    public static func write(_ archive: OfficeArchive) -> String {
        text(OfficeJson.node(archive.with { $0.schema = OfficeArchive.currentSchema }))
    }

    /// Whether a change writes the file. Before is the text of what was read, rolled the same after
    /// the day was brought to today, after the text the change gave. A file that reads well is
    /// written when anything differs. A spoiled file read as an empty Office: it is set aside and
    /// written over only when the change itself made something, never for a read or a refusal.
    public static func needsWrite(_ before: String, _ rolled: String, _ after: String, spoiled: Bool) -> Bool {
        spoiled ? after != rolled : after != before
    }

    /// The name a spoiled file is kept under: "office.json.bad", or "office.json.2.bad" and on when
    /// that is taken, so an older spoiled file is never written over.
    public static func badName(_ fileName: String, _ namesInFolder: [String]) -> String {
        let taken = Set(namesInFolder.map { $0.lowercased() })
        var name = fileName + ".bad"
        var number = 2
        while taken.contains(name.lowercased()) {
            name = "\(fileName).\(number).bad"
            number += 1
        }

        return name
    }

    private static func text(_ root: JsonObject) -> String {
        JsonNode.object(root).toJsonString(indented: true, escaping: .relaxed) + "\n"
    }

    private static func read<T>(
        _ json: String?, _ empty: T, _ parse: (JsonObject) throws -> (T, Bool)
    ) -> OfficeRead<T> {
        guard let json, !json.isBlankText else {
            return OfficeRead(empty, spoiled: false)
        }

        guard let root = JsonNode.parse(json)?.objectValue, let read = try? parse(root), read.1 else {
            return OfficeRead(empty, spoiled: true)
        }

        return OfficeRead(read.0, spoiled: false)
    }
}

/// The JSON of each record of the Office, one place for both ways.
///
/// Reading follows System.Text.Json: a key that is required on Windows and missing, a value of the
/// wrong type, a null for a number, a flag or an enum, a fraction where a whole number belongs: the
/// file is spoiled. Names of keys match exactly; enum names match in any case, and a number is
/// read as the place in the enum. A key that is missing gets the default of the record.
enum OfficeJson {
    struct Spoiled: Error {}

    // ---- writing ----

    static func node(_ office: OfficeData) -> JsonObject {
        var members: [(String, JsonNode)] = [
            ("schema", int(office.schema)),
            ("nextCard", int(office.nextCard)),
            ("nextRelease", int(office.nextRelease)),
            ("decks", .array(office.decks.map { .object(node($0)) })),
            ("cards", .array(office.cards.map { .object(node($0)) })),
            ("releases", .array(office.releases.map { .object(node($0)) })),
        ]
        add(&members, "day", office.day.map { .string($0.text) })
        members.append(("dailyNorm", int(office.dailyNorm)))
        add(&members, "carried", office.carried == 0 ? nil : int(office.carried))
        members.append(("sessions", .array(office.sessions.map { .object(node($0)) })))
        add(&members, "sessionHistory", office.sessionHistory.map { .array($0.map { .object(node($0)) }) })
        members += [
            ("firstFreeCard", int(office.firstFreeCard)),
            ("firstFreeRelease", int(office.firstFreeRelease)),
        ]
        return JsonObject(members)
    }

    static func node(_ archive: OfficeArchive) -> JsonObject {
        JsonObject([
            ("schema", int(archive.schema)),
            ("cards", .array(archive.cards.map { .object(node($0)) })),
        ])
    }

    private static func node(_ deck: OfficeDeck) -> JsonObject {
        JsonObject([
            ("code", .string(deck.code)),
            ("name", .string(deck.name)),
            ("icon", .string(deck.icon)),
            ("color", .string(deck.color)),
            ("kind", .string(deck.kind.rawValue)),
            ("description", .string(deck.description)),
            ("folders", .array(deck.folders.map(JsonNode.string))),
        ])
    }

    private static func node(_ card: OfficeCard) -> JsonObject {
        var members: [(String, JsonNode)] = [("number", int(card.number))]
        add(&members, "deck", card.deck.map(JsonNode.string))
        members += [
            ("title", .string(card.title)),
            ("description", .string(card.description)),
            ("when", .string(card.when.rawValue)),
            ("type", .string(card.type.rawValue)),
        ]
        add(&members, "release", card.release.map(int))
        add(&members, "wave", card.wave.map(int))
        add(&members, "criterion", card.criterion.map(int))
        members.append(("repeat", .string(card.repeats.rawValue)))
        add(&members, "repeatsOn", card.repeatsOn.map { .string($0.text) })
        members += [
            ("order", .number(OfficeNumber.text(card.order))),
            ("blocks", .array(card.blocks.map(int))),
            ("comments", .array(card.comments.map { .object(node($0)) })),
            ("created", moment(card.created)),
        ]
        add(&members, "doneAt", card.doneAt.map(moment))
        add(&members, "changed", card.changed.map(JsonNode.string))
        add(&members, "archivedAt", card.archivedAt.map(moment))
        return JsonObject(members)
    }

    private static func node(_ comment: OfficeComment) -> JsonObject {
        JsonObject([("at", moment(comment.at)), ("author", .string(comment.author)), ("body", .string(comment.body))])
    }

    private static func node(_ release: OfficeRelease) -> JsonObject {
        var members: [(String, JsonNode)] = [
            ("number", int(release.number)),
            ("deck", .string(release.deck)),
            ("name", .string(release.name)),
            ("goal", .string(release.goal)),
            ("criteria", .array(release.criteria.map { .object(node($0)) })),
            ("waves", .array(release.waves.map { .object(node($0)) })),
        ]
        add(&members, "month", release.month.map(JsonNode.string))
        members += [
            ("order", int(release.order)),
            ("moves", .array(release.moves.map { .object(node($0)) })),
        ]
        add(&members, "shippedAt", release.shippedAt.map(moment))
        add(&members, "fromVersion", release.fromVersion.map(JsonNode.string))
        add(&members, "toVersion", release.toVersion.map(JsonNode.string))
        add(&members, "reviewedAt", release.reviewedAt.map(moment))
        return JsonObject(members)
    }

    private static func node(_ criterion: ReleaseCriterion) -> JsonObject {
        var members: [(String, JsonNode)] = [("id", int(criterion.id)), ("text", .string(criterion.text)), ("done", .bool(criterion.done))]
        add(&members, "now", criterion.now.map(JsonNode.string))
        return JsonObject(members)
    }

    private static func node(_ wave: ReleaseWave) -> JsonObject {
        var members: [(String, JsonNode)] = [("id", int(wave.id)), ("name", .string(wave.name))]
        add(&members, "liveAt", wave.liveAt.map(moment))
        return JsonObject(members)
    }

    private static func node(_ span: SessionSpan) -> JsonObject {
        var members: [(String, JsonNode)] = [("session", .string(span.session)), ("deck", .string(span.deck))]
        add(&members, "release", span.release.map(int))
        add(&members, "card", span.card.map(int))
        members.append(("from", moment(span.from)))
        add(&members, "to", span.to.map(moment))
        return JsonObject(members)
    }

    private static func node(_ move: ReleaseMove) -> JsonObject {
        var members: [(String, JsonNode)] = [("from", .string(move.from))]
        add(&members, "to", move.to.map(JsonNode.string))
        members.append(("on", .string(move.on.text)))
        return JsonObject(members)
    }

    private static func node(_ link: SessionLink) -> JsonObject {
        var members: [(String, JsonNode)] = [("session", .string(link.session)), ("deck", .string(link.deck))]
        add(&members, "release", link.release.map(int))
        add(&members, "card", link.card.map(int))
        members.append(("since", moment(link.since)))
        return JsonObject(members)
    }

    private static func int(_ value: Int) -> JsonNode { .number(String(value)) }

    private static func moment(_ value: OfficeMoment) -> JsonNode { .string(value.jsonText) }

    /// Windows leaves a null out of the file.
    private static func add(_ members: inout [(String, JsonNode)], _ key: String, _ value: JsonNode?) {
        if let value {
            members.append((key, value))
        }
    }

    // ---- reading ----

    static func office(_ root: JsonObject) throws -> OfficeData {
        let fields = Fields(root)
        var office = OfficeData()
        office.schema = try fields.optional("schema", Value.int) ?? office.schema
        office.nextCard = try fields.optional("nextCard", Value.int) ?? office.nextCard
        office.nextRelease = try fields.optional("nextRelease", Value.int) ?? office.nextRelease
        office.decks = try fields.list("decks", deck)
        office.cards = try fields.list("cards", card)
        office.releases = try fields.list("releases", release)
        office.day = try fields.nullable("day", Value.day)
        // A norm of 0 or less reads as the default, as OfficeFile.WithDefaults does on Windows.
        let norm = try fields.optional("dailyNorm", Value.int) ?? office.dailyNorm
        office.dailyNorm = norm > 0 ? norm : OfficeData.defaultDailyNorm
        office.carried = try fields.optional("carried", Value.int) ?? office.carried
        office.sessions = try fields.list("sessions", session)
        office.sessionHistory = try fields.nullable("sessionHistory") { node in
            guard let spans = node.arrayValue else { throw Spoiled() }
            return try spans.map(span)
        }
        return office
    }

    static func archive(_ root: JsonObject) throws -> OfficeArchive {
        let fields = Fields(root)
        var archive = OfficeArchive(cards: try fields.list("cards", card))
        archive.schema = try fields.optional("schema", Value.int) ?? archive.schema
        return archive
    }

    private static func deck(_ node: JsonNode) throws -> OfficeDeck {
        let fields = try Fields(node)
        var deck = OfficeDeck(code: try fields.required("code", Value.string), name: try fields.required("name", Value.string))
        deck.icon = try fields.nullable("icon", Value.string) ?? deck.icon
        deck.color = OfficeDecks.storedColor(try fields.nullable("color", Value.string) ?? deck.color)
        deck.kind = try fields.optional("kind", Value.enumCase) ?? deck.kind
        deck.description = try fields.nullable("description", Value.string) ?? deck.description
        deck.folders = try fields.list("folders", Value.string)
        return deck
    }

    private static func card(_ node: JsonNode) throws -> OfficeCard {
        let fields = try Fields(node)
        var card = OfficeCard(
            number: try fields.required("number", Value.int),
            deck: try fields.nullable("deck", Value.string),
            title: try fields.required("title", Value.string),
            created: try fields.required("created", Value.moment))
        card.description = try fields.nullable("description", Value.string) ?? card.description
        card.when = try fields.optional("when", Value.enumCase) ?? card.when
        card.type = try fields.optional("type", Value.enumCase) ?? card.type
        card.release = try fields.nullable("release", Value.int)
        card.wave = try fields.nullable("wave", Value.int)
        card.criterion = try fields.nullable("criterion", Value.int)
        card.repeats = try fields.optional("repeat", Value.enumCase) ?? card.repeats
        card.repeatsOn = try fields.nullable("repeatsOn", Value.day)
        card.order = try fields.optional("order", Value.double) ?? card.order
        card.blocks = try fields.list("blocks", Value.int)
        card.comments = try fields.list("comments", comment)
        card.doneAt = try fields.nullable("doneAt", Value.moment)
        card.changed = try fields.nullable("changed", Value.string)
        card.archivedAt = try fields.nullable("archivedAt", Value.moment)
        return card
    }

    private static func comment(_ node: JsonNode) throws -> OfficeComment {
        let fields = try Fields(node)
        return OfficeComment(
            at: try fields.required("at", Value.moment),
            author: try fields.nullable("author", Value.string) ?? "owner",
            body: try fields.required("body", Value.string))
    }

    private static func release(_ node: JsonNode) throws -> OfficeRelease {
        let fields = try Fields(node)
        var release = OfficeRelease(
            number: try fields.required("number", Value.int),
            deck: try fields.required("deck", Value.string),
            name: try fields.required("name", Value.string))
        release.goal = try fields.nullable("goal", Value.string) ?? release.goal
        release.criteria = try fields.list("criteria", criterion)
        release.waves = try fields.list("waves", wave)
        release.month = try fields.nullable("month", Value.string)
        release.order = try fields.optional("order", Value.int) ?? release.order
        release.moves = try fields.list("moves", move)
        release.shippedAt = try fields.nullable("shippedAt", Value.moment)
        release.fromVersion = try fields.nullable("fromVersion", Value.string)
        release.toVersion = try fields.nullable("toVersion", Value.string)
        release.reviewedAt = try fields.nullable("reviewedAt", Value.moment)
        return release
    }

    private static func criterion(_ node: JsonNode) throws -> ReleaseCriterion {
        let fields = try Fields(node)
        var criterion = ReleaseCriterion(
            id: try fields.required("id", Value.int),
            text: try fields.required("text", Value.string),
            done: try fields.optional("done", Value.bool) ?? false)
        criterion.now = try fields.nullable("now", Value.string)
        return criterion
    }

    private static func wave(_ node: JsonNode) throws -> ReleaseWave {
        let fields = try Fields(node)
        return ReleaseWave(
            id: try fields.required("id", Value.int),
            name: try fields.required("name", Value.string),
            liveAt: try fields.nullable("liveAt", Value.moment))
    }

    private static func span(_ node: JsonNode) throws -> SessionSpan {
        let fields = try Fields(node)
        return SessionSpan(
            session: try fields.required("session", Value.string),
            deck: try fields.required("deck", Value.string),
            release: try fields.nullable("release", Value.int),
            card: try fields.nullable("card", Value.int),
            from: try fields.required("from", Value.moment),
            to: try fields.nullable("to", Value.moment))
    }

    private static func move(_ node: JsonNode) throws -> ReleaseMove {
        let fields = try Fields(node)
        return ReleaseMove(
            from: try fields.required("from", Value.string),
            to: try fields.nullable("to", Value.string),
            on: try fields.required("on", Value.day))
    }

    private static func session(_ node: JsonNode) throws -> SessionLink {
        let fields = try Fields(node)
        return SessionLink(
            session: try fields.required("session", Value.string),
            deck: try fields.required("deck", Value.string),
            release: try fields.nullable("release", Value.int),
            card: try fields.nullable("card", Value.int),
            since: try fields.required("since", Value.moment))
    }

    /// The keys of one object of the file.
    private struct Fields {
        let object: JsonObject

        init(_ object: JsonObject) {
            self.object = object
        }

        init(_ node: JsonNode) throws {
            guard let object = node.objectValue else { throw Spoiled() }
            self.object = object
        }

        /// A key Windows marks as required: the file is spoiled without it.
        func required<T>(_ key: String, _ read: (JsonNode) throws -> T) throws -> T {
            guard let node = object[key] else { throw Spoiled() }
            return try read(node)
        }

        /// A value that cannot be null: missing gives nil, null spoils the file.
        func optional<T>(_ key: String, _ read: (JsonNode) throws -> T) throws -> T? {
            try object[key].map(read)
        }

        /// A value that may be null.
        func nullable<T>(_ key: String, _ read: (JsonNode) throws -> T) throws -> T? {
            guard let node = object[key], node != .null else { return nil }
            return try read(node)
        }

        /// A list; missing or null is an empty one, as OfficeFile.ReadOffice makes it on Windows.
        func list<T>(_ key: String, _ read: (JsonNode) throws -> T) throws -> [T] {
            guard let node = object[key], node != .null else { return [] }
            guard let items = node.arrayValue else { throw Spoiled() }
            return try items.map(read)
        }
    }

    /// One value of the file in the type its key needs.
    private enum Value {
        static func int(_ node: JsonNode) throws -> Int {
            guard let value = node.int64Value, value >= Int64(Int32.min), value <= Int64(Int32.max) else {
                throw Spoiled()
            }
            return Int(value)
        }

        static func double(_ node: JsonNode) throws -> Double {
            guard let value = node.doubleValue, value.isFinite else { throw Spoiled() }
            return value
        }

        static func bool(_ node: JsonNode) throws -> Bool {
            guard let value = node.boolValue else { throw Spoiled() }
            return value
        }

        /// A null string reads as an empty one: the records of the Mac have no null text.
        static func string(_ node: JsonNode) throws -> String {
            if node == .null { return "" }
            guard let value = node.stringValue else { throw Spoiled() }
            return value
        }

        static func day(_ node: JsonNode) throws -> DateOnly {
            guard let text = node.stringValue, let day = MemoryFile.day(text) else { throw Spoiled() }
            return day
        }

        static func moment(_ node: JsonNode) throws -> OfficeMoment {
            guard let text = node.stringValue, let moment = OfficeMoment.parse(text) else { throw Spoiled() }
            return moment
        }

        static func enumCase<T: RawRepresentable & CaseIterable>(_ node: JsonNode) throws -> T where T.RawValue == String {
            let cases = Array(T.allCases)
            if let name = node.stringValue, let found = cases.first(where: { $0.rawValue.sameIgnoringCase(name.trimmedText) }) {
                return found
            }

            if let place = node.int64Value, place >= 0, place < cases.count {
                return cases[Int(place)]
            }

            throw Spoiled()
        }
    }
}

/// A double as .NET writes it: the shortest digits that read back the same, "1" for a whole
/// number, and the form "1E+17" or "1E-05" when the exponent is 17 or more or below -4.
enum OfficeNumber {
    static func text(_ value: Double) -> String {
        if value == 0 {
            return "0"
        }

        let (digits, exponent) = shortest(abs(value))
        let sign = value < 0 ? "-" : ""
        if exponent >= 17 || exponent < -4 {
            let rest = digits.dropFirst()
            let mantissa = rest.isEmpty ? String(digits.prefix(1)) : "\(digits.prefix(1)).\(rest)"
            return sign + mantissa + "E" + (exponent < 0 ? "-" : "+") + String(format: "%02d", abs(exponent))
        }

        if exponent < 0 {
            return sign + "0." + String(repeating: "0", count: -exponent - 1) + digits
        }

        if digits.count <= exponent + 1 {
            return sign + digits + String(repeating: "0", count: exponent + 1 - digits.count)
        }

        let point = digits.index(digits.startIndex, offsetBy: exponent + 1)
        return sign + digits[..<point] + "." + digits[point...]
    }

    /// The significant digits Swift prints for the value, and the power of ten of the first one.
    private static func shortest(_ value: Double) -> (digits: String, exponent: Int) {
        let text = "\(value)".lowercased()
        let parts = text.split(separator: "e")
        let mantissa = String(parts[0])
        let power = parts.count > 1 ? Int(parts[1]) ?? 0 : 0

        let point = mantissa.firstIndex(of: ".")
        let whole = point.map { String(mantissa[..<$0]) } ?? mantissa
        let fraction = point.map { String(mantissa[mantissa.index(after: $0)...]) } ?? ""

        var all = whole + fraction
        var exponent = whole.count - 1 + power
        while all.hasPrefix("0") && all.count > 1 {
            all.removeFirst()
            exponent -= 1
        }
        while all.hasSuffix("0") && all.count > 1 {
            all.removeLast()
        }
        return (all, exponent)
    }
}
