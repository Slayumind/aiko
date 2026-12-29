import CryptoKit
import Foundation

/// What runs in a session: an agent, or a shell in the same folder (D-350).
public enum SessionKind: Sendable {
    case agent
    case shell
}

/// One session of the terminal as Aiko remembers it between runs (D-293): which conversation of
/// Claude Code it is and where it runs. Not a word of the conversation is here.
public struct TerminalSession: Sendable, Equatable {
    public let id: String
    /// Changes only when its environment is renamed.
    public internal(set) var environment: String
    public let folder: String
    public var name: String

    public var kind: SessionKind = .agent

    /// The id of the description of the agent (AgentCatalog). Nobody asks a shell for it.
    public var agent = AgentCatalog.claudeId

    /// Claude Code has the conversation on disk, so the next start resumes it.
    public var started = false

    /// A closed session is out of the list. Its id is kept, so the conversation can be found again.
    public var closed = false

    /// When something last happened in it, in seconds since 1970. Zero when nothing did.
    public var lastUsed: Int64 = 0

    /// The person gave the name: the title of Claude Code does not change it any more (D-352).
    public var named = false
    /// The conversation the session went on in after /clear; empty while it is the first one, whose
    /// id is the id of the session (D-453).
    public var conversation = ""

    /// The conversation to come back to; empty while the agent has not told one.
    public var resumeId: String {
        (AgentCatalog.find(agent) ?? AgentCatalog.claude).conversationOf(id, conversation)
    }

    public init(id: String, environment: String, folder: String, name: String) {
        self.id = id
        self.environment = environment
        self.folder = folder
        self.name = name
    }
}

/// The sessions of one folder, as one group of the list.
public struct SessionGroup: Sendable, Equatable {
    public let folder: String
    public let name: String
    public let sessions: [TerminalSession]
}

/// The sessions of the terminal, in the order the person put them, and the one that was open last.
///
/// This is the file terminal.json. The list changes only through the methods here; each of them
/// gives a new list.
///
/// The twin of TerminalSessions.cs.
public struct TerminalSessions: Sendable, Equatable {
    public private(set) var sessions: [TerminalSession]
    public private(set) var lastId: String?

    /// Where the window stood when it was closed. Nil until it was closed once.
    public private(set) var window: WindowPlace?

    /// The widths the person gave the side panels by a drag of their lines, by the key of the
    /// panel (PaneWidths.key). A panel that is not here has its default width (D-560).
    public private(set) var panes: [String: Double] = [:]

    /// The hooks that have run, by the account folder of an agent that asks the person to review them:
    /// a short hash of their text. Other text is another review (AgentLaunchPlan.hooksText).
    public private(set) var reviewed: [String: String] = [:]

    /// Whether the person still has to let these hooks run in this folder. No text, nothing to ask.
    public func asksHooks(_ folder: String, _ hooks: String) -> Bool {
        !hooks.isEmpty && reviewed[folder] != Self.hashOf(hooks)
    }

    /// A hook came from a session of this folder, so the person let them run.
    public func hooksRan(_ folder: String, _ hooks: String) -> TerminalSessions {
        guard asksHooks(folder, hooks) else { return self }
        var next = self
        next.reviewed[folder] = Self.hashOf(hooks)
        return next
    }

    private static func hashOf(_ text: String) -> String {
        String(SHA256.hash(data: Data(text.utf8)).map { String(format: "%02x", $0) }.joined().prefix(16))
    }

    /// The session that was open last in each environment, by its name: back in an environment, the
    /// window opens on it, not on the first of the list.
    public private(set) var lastIn: [String: String] = [:]

    /// The environment the window showed last, also one with no session: Aiko starts there.
    public private(set) var shown: String?

    /// The number of the shape of the file. A newer Aiko that changes the shape writes a higher one.
    public static let schemaVersion = 1

    /// Sessions of a kind this version does not know, written by a newer Aiko: kept as they were,
    /// written back after the others, never started and not in the list. An older Aiko would
    /// otherwise start them as Claude Code and drop their kind with the next save.
    public private(set) var kept: [JsonNode] = []

    public static let empty = TerminalSessions(sessions: [], lastId: nil)

    // MARK: - Reading the list

    public func find(_ id: String) -> TerminalSession? {
        sessions.first { $0.id == id }
    }

    /// The sessions of an environment that are in the list, in its order.
    public func open(_ environment: String) -> [TerminalSession] {
        sessions.filter { !$0.closed && $0.environment == environment }
    }

    /// The list of an environment: a group for each folder that has a session in the list. The
    /// groups stand in the order their folders first appear in the file, closed sessions counted,
    /// so a group does not jump when its first session is closed. The pinned folder, the Office of
    /// the environment (D-496), stands first and is there even with no session in it. The bound
    /// folders of the environment stay with no session too, after the others, so a new session
    /// has a folder to start in (D-557). A session started in the pinned or a bound folder under
    /// another spelling of the path (case, a slash at the end) is in that group.
    public func groups(_ environment: String, pinned: String? = nil, bound: [String] = []) -> [SessionGroup] {
        var kept: [String] = pinned.map { [$0] } ?? []
        for folder in bound where !kept.contains(where: { RealClaude.sameFolder($0, folder) }) {
            kept.append(folder)
        }

        func groupOf(_ folder: String) -> String {
            kept.first { RealClaude.sameFolder(folder, $0) } ?? folder
        }

        var folders: [String] = []
        let fromSessions = sessions.filter { $0.environment == environment }.map { groupOf($0.folder) }
        for folder in Array(kept.prefix(pinned == nil ? 0 : 1)) + fromSessions + kept where !folders.contains(folder) {
            folders.append(folder)
        }

        let inList = open(environment)
        let groups = folders
            .map { folder in
                SessionGroup(
                    folder: folder,
                    name: SessionName.folderName(folder),
                    sessions: Self.byAgent(inList.filter { groupOf($0.folder) == folder }))
            }

        // A project folder with no session of its own leaves the list while a folder inside it has one.
        return groups.filter { group in
            !group.sessions.isEmpty || group.folder == pinned
                || (kept.contains(group.folder)
                    && !groups.contains { !$0.sessions.isEmpty && FolderPaths.below(group.folder, $0.folder) })
        }
    }

    /// Where the sessions of an agent stand in a group: in the order of the catalog, and the command
    /// lines last (D-661).
    private static func place(_ session: TerminalSession) -> Int {
        if session.kind == .shell { return .max }
        return AgentCatalog.all.firstIndex { $0.id == session.agent } ?? AgentCatalog.all.count
    }

    /// The sort of Swift does not promise to be stable, so the place in the list decides between equals.
    private static func byAgent(_ sessions: [TerminalSession]) -> [TerminalSession] {
        sessions.enumerated()
            .sorted { (place($0.element), $0.offset) < (place($1.element), $1.offset) }
            .map(\.element)
    }

    /// The sessions of an environment as the person sees them, from the top row down.
    private func listed(_ environment: String) -> [TerminalSession] {
        groups(environment).flatMap(\.sessions)
    }

    /// The session the window opens on in an environment: the one open there last, or the top row.
    public func toOpen(_ environment: String) -> TerminalSession? {
        let listed = self.listed(environment)
        return listed.first { $0.id == lastIn[environment] } ?? listed.first
    }

    // MARK: - Changing the list

    /// A new session at the end of the list. An empty name becomes the folder with a number. An
    /// id that is already taken, or one without an environment or a folder, changes nothing.
    public func add(
        id: String, environment: String, folder: String, name: String, now: Int64, kind: SessionKind = .agent,
        agent: String = AgentCatalog.claudeId
    ) -> TerminalSessions {
        let place = SessionName.folderPath(folder)
        if id.isEmpty || environment.isEmpty || place.isEmpty || find(id) != nil {
            return self
        }

        let given = SessionName.clean(name)
        var session = TerminalSession(
            id: id,
            environment: environment,
            folder: place,
            name: given.isEmpty ? SessionName.defaultName(place, taken: namesIn(environment, place)) : given)
        session.kind = kind
        session.agent = agent
        session.lastUsed = now

        var next = self
        next.sessions.append(session)
        return next.withLast(id)
    }

    /// The names the open sessions of a folder already have.
    public func namesIn(_ environment: String, _ folder: String) -> [String] {
        let place = SessionName.folderPath(folder)
        return open(environment).filter { $0.folder == place }.map(\.name)
    }

    /// An empty name changes nothing: a session is never left without one.
    public func rename(_ id: String, _ name: String) -> TerminalSessions {
        let clean = SessionName.clean(name)
        return clean.isEmpty ? self : with(id) {
            $0.name = clean
            $0.named = true
        }
    }

    /// Claude Code named the conversation in its title (D-352). A name the person gave stays, and
    /// a shell keeps its own.
    public func titled(_ id: String, _ name: String) -> TerminalSessions {
        let clean = SessionName.clean(name)
        guard !clean.isEmpty, let session = find(id), !session.named, session.kind == .agent, session.name != clean else {
            return self
        }

        return with(id) { $0.name = clean }
    }

    /// A closed session the palette found comes back to the list at its old place, and the window
    /// goes into it (D-346). A session in the list is only opened.
    public func reopen(_ id: String, now: Int64) -> TerminalSessions {
        guard let session = find(id) else {
            return self
        }
        if !session.closed {
            return opened(id)
        }

        return with(id) {
            $0.closed = false
            $0.lastUsed = now
        }.withLast(id)
    }

    /// A conversation started outside Aiko joins the list as a session that Claude Code already
    /// has, so it starts with --resume (D-353). One that is already a session is reopened.
    public func found(_ conversation: Conversation, now: Int64) -> TerminalSessions {
        if find(conversation.id) != nil {
            return reopen(conversation.id, now: now)
        }

        let added = add(
            id: conversation.id, environment: conversation.environment, folder: conversation.folder,
            name: conversation.name, now: now)
        return added.find(conversation.id) == nil ? self : added.markStarted(conversation.id)
    }

    /// Claude Code has the conversation now.
    /// The session goes on in this conversation. An empty id or the one it has changes nothing.
    public func moveToConversation(_ id: String, _ conversation: String) -> TerminalSessions {
        guard !conversation.isEmpty, let session = find(id), session.resumeId != conversation else { return self }
        return with(id) { $0.conversation = conversation == id ? "" : conversation }
    }

    /// The session that went on in this conversation after /clear.
    public func ownerOfConversation(_ conversation: String) -> TerminalSession? {
        sessions.first { $0.conversation == conversation }
    }

    public func markStarted(_ id: String) -> TerminalSessions {
        with(id) { $0.started = true }
    }

    public func used(_ id: String, now: Int64) -> TerminalSessions {
        with(id) { $0.lastUsed = now }
    }

    /// A renamed environment takes its sessions with it: they are known by its name.
    public func renameEnvironment(_ from: String, _ to: String) -> TerminalSessions {
        guard from != to else { return self }
        var copy = self
        copy.sessions = sessions.map { session in
            var renamed = session
            if renamed.environment == from { renamed.environment = to }
            return renamed
        }
        copy.lastIn = Dictionary(uniqueKeysWithValues: lastIn.map { ($0.key == from ? to : $0.key, $0.value) })
        copy.shown = shown == from ? to : shown
        return copy
    }

    /// The sessions after the settings changed under an open window. An environment keeps its
    /// folder of Claude Code when it is renamed, so the folder tells which old name is which new one.
    public func follow(_ before: EnvironmentSettings, _ after: EnvironmentSettings) -> TerminalSessions {
        var next = self
        for old in before.environments {
            let sameFolder = { (environment: AikoEnvironment) in
                environment.configDirectories.map { $0.lowercased() } == old.configDirectories.map { $0.lowercased() }
            }
            if let renamed = after.environments.first(where: { $0.name != old.name && sameFolder($0) }),
               !after.environments.contains(where: { $0.name == old.name }) {
                next = next.renameEnvironment(old.name, renamed.name)
            }
        }
        return next
    }

    /// The window shows this environment and in it this session, or none, as an environment without
    /// sessions. Nothing changes when it showed them already, so a redraw writes no file.
    public func showing(_ environment: String, _ id: String?) -> TerminalSessions {
        if let id, let session = find(id), !session.closed, session.environment == environment {
            return lastId == id && shown == environment ? self : withLast(id)
        }
        guard lastId != nil || shown != environment else { return self }
        var next = self
        next.lastId = nil
        next.shown = environment
        return next
    }

    /// The person went into this session.
    public func opened(_ id: String) -> TerminalSessions {
        withLast(id)
    }

    /// The session is the one open last, in the window and in its environment.
    private func withLast(_ id: String) -> TerminalSessions {
        guard let session = find(id), !session.closed else {
            return self
        }
        var next = self
        next.lastId = id
        next.shown = session.environment
        next.lastIn[session.environment] = id
        return next
    }

    /// Takes the session out of the list. If it was the one the window was on, the window goes to
    /// its neighbour in the same environment: the next one, or the one before.
    public func close(_ id: String) -> TerminalSessions {
        guard let closing = find(id), !closing.closed else {
            return self
        }

        let around = listed(closing.environment)
        let at = around.firstIndex { $0.id == id } ?? 0
        let neighbour = at + 1 < around.count ? around[at + 1] : at > 0 ? around[at - 1] : nil

        var next = with(id) { $0.closed = true }
        if lastId == id {
            next.lastId = neighbour?.id
        }
        if lastIn[closing.environment] == id {
            next.lastIn[closing.environment] = neighbour?.id
        }
        return next
    }

    /// The window was closed at this place. It is kept in whole units; a place that is not a
    /// place at all changes nothing.
    public func placed(_ place: WindowPlace) -> TerminalSessions {
        guard let whole = Self.whole(place) else {
            return self
        }
        var next = self
        next.window = whole
        return next
    }

    /// The width the person gave a side panel, or nil when it keeps its default.
    public func paneWidth(_ pane: Pane) -> Double? { panes[PaneWidths.key(pane)] }

    /// A side panel was dragged to this width. It is kept in whole units; a width that is not a
    /// width at all changes nothing.
    public func withPane(_ pane: Pane, _ width: Double) -> TerminalSessions {
        guard width.isFinite, width > 0 else {
            return self
        }
        var next = self
        next.panes[PaneWidths.key(pane)] = width.rounded()
        return next
    }

    /// Only the panels this version knows, each with a width above zero; the rest is dropped.
    private static func panesIn(_ node: JsonNode?) -> [String: Double] {
        guard let node, node.isObject else {
            return [:]
        }
        var panes: [String: Double] = [:]
        for pane in Pane.allCases {
            let key = PaneWidths.key(pane)
            if let width = node[key]?.doubleValue, width.isFinite, width > 0 {
                panes[key] = width.rounded()
            }
        }
        return panes
    }

    /// A place in the file needs all four numbers; a width or a height of zero or less is no place.
    private static func placeIn(_ node: JsonNode?) -> WindowPlace? {
        guard let node, node.isObject,
              let left = node["left"]?.doubleValue, let top = node["top"]?.doubleValue,
              let width = node["width"]?.doubleValue, let height = node["height"]?.doubleValue else {
            return nil
        }
        return whole(WindowPlace(
            left: left, top: top, width: width, height: height, maximized: node["maximized"]?.boolValue == true))
    }

    private static func whole(_ place: WindowPlace) -> WindowPlace? {
        let numbers = [place.left, place.top, place.width, place.height]
        guard numbers.allSatisfy(\.isFinite), place.width > 0, place.height > 0 else {
            return nil
        }
        return WindowPlace(
            left: place.left.rounded(), top: place.top.rounded(),
            width: place.width.rounded(), height: place.height.rounded(), maximized: place.maximized)
    }

    /// The person dragged a session to another place in its folder: it now stands just before the
    /// session "before", or last in the folder when "before" is nil (D-400). Only the sessions of
    /// that folder trade places, in the places they had in the list, so the order of the folders
    /// and of everything else stays. A session of another folder or environment changes nothing.
    public func moved(_ id: String, before: String?) -> TerminalSessions {
        guard let moving = find(id), before != id else {
            return self
        }

        func together(_ session: TerminalSession) -> Bool {
            session.environment == moving.environment && session.folder == moving.folder
                && Self.place(session) == Self.place(moving)
        }
        if let before {
            guard let anchor = find(before), together(anchor) else {
                return self
            }
        }

        let places = sessions.indices.filter { together(sessions[$0]) }
        var order = places.map { sessions[$0] }.filter { $0.id != id }
        let at = before.flatMap { name in order.firstIndex { $0.id == name } } ?? order.count
        order.insert(moving, at: at)

        var next = self
        for (index, place) in places.enumerated() {
            next.sessions[place] = order[index]
        }
        return next
    }

    private func with(_ id: String, _ change: (inout TerminalSession) -> Void) -> TerminalSessions {
        var next = self
        for index in next.sessions.indices where next.sessions[index].id == id {
            change(&next.sessions[index])
        }
        return next
    }

    // MARK: - The file

    /// Never fails. A broken file is an empty list; a session without an id, an environment or
    /// a folder is left out, and so is a second session with an id that was already read.
    public static func fromJson(_ json: String?) -> TerminalSessions {
        guard let root = JsonNode.parse(json), root.isObject else {
            return empty
        }

        var sessions: [TerminalSession] = []
        var kept: [JsonNode] = []
        for item in root["sessions"]?.arrayValue ?? [] {
            if !knownKind(item) {
                kept.append(item)
            } else if let session = sessionIn(item), !sessions.contains(where: { $0.id == session.id }) {
                sessions.append(session)
            }
        }

        // What is remembered of an environment is a session that is open in it; anything else is forgotten.
        func openIn(_ environment: String, _ id: String?) -> Bool {
            sessions.contains { $0.id == id && !$0.closed && $0.environment == environment }
        }
        let last = sessions.first { $0.id == root["last"]?.stringValue && !$0.closed }
        var read = TerminalSessions(sessions: sessions, lastId: last?.id, window: placeIn(root["window"]))
        for member in root["lastIn"]?.objectValue?.members ?? [] where openIn(member.key, member.value.stringValue) {
            read.lastIn[member.key] = member.value.stringValue
        }
        if let last {
            read.lastIn[last.environment] = last.id
        }
        read.shown = last?.environment ?? root["shown"]?.stringValue.flatMap { $0.isEmpty ? nil : $0 }
        read.kept = kept
        read.panes = panesIn(root["panes"])
        for member in root["hooks"]?.objectValue?.members ?? [] {
            read.reviewed[member.key] = member.value.stringValue
        }
        return read
    }

    public func toJson() -> String {
        var root = JsonObject()
        root["schemaVersion"] = .number(String(Self.schemaVersion))
        root["sessions"] = .array(sessions.map { session in
            var file = JsonObject()
            file["id"] = .string(session.id)
            file["environment"] = .string(session.environment)
            file["folder"] = .string(session.folder)
            file["name"] = .string(session.name)
            // A session of Claude Code is the old shape of the file: a shell and other agents are named.
            if session.kind == .shell || session.agent != AgentCatalog.claudeId {
                file["kind"] = .string(session.kind == .shell ? Self.shellWord : session.agent)
            }
            file["started"] = .bool(session.started)
            file["closed"] = .bool(session.closed)
            // Only a name the person gave is marked, so older files keep their shape.
            if session.named {
                file["named"] = .bool(true)
            }
            file["lastUsed"] = .number(String(session.lastUsed))
            if !session.conversation.isEmpty {
                file["conversation"] = .string(session.conversation)
            }
            return .object(file)
        } + kept)
        let lastEnvironment = lastId.flatMap { find($0)?.environment }
        if let lastId {
            root["last"] = .string(lastId)
        }
        // The last session of the environment of "last" is "last" itself.
        let others = lastIn.filter { $0.key != lastEnvironment }
        if !others.isEmpty {
            var remembered = JsonObject()
            for (environment, id) in others.sorted(by: { $0.key < $1.key }) {
                remembered[environment] = .string(id)
            }
            root["lastIn"] = .object(remembered)
        }
        if let shown, shown != lastEnvironment {
            root["shown"] = .string(shown)
        }
        if let window {
            var place = JsonObject()
            place["left"] = .number(String(Int64(window.left)))
            place["top"] = .number(String(Int64(window.top)))
            place["width"] = .number(String(Int64(window.width)))
            place["height"] = .number(String(Int64(window.height)))
            place["maximized"] = .bool(window.maximized)
            root["window"] = .object(place)
        }
        if !panes.isEmpty {
            var widths = JsonObject()
            for (key, width) in panes.sorted(by: { $0.key < $1.key }) {
                widths[key] = .number(String(Int64(width)))
            }
            root["panes"] = .object(widths)
        }
        if !reviewed.isEmpty {
            var hooks = JsonObject()
            for (folder, hash) in reviewed.sorted(by: { $0.key < $1.key }) {
                hooks[folder] = .string(hash)
            }
            root["hooks"] = .object(hooks)
        }

        return JsonNode.object(root).toJsonString(indented: true, escaping: .relaxed) + "\n"
    }

    private static let shellWord = "shell"

    /// No kind is Claude Code, the old shape of the file; a shell and the agents of the catalog are
    /// what this version runs.
    private static func knownKind(_ item: JsonNode) -> Bool {
        guard item.isObject, let kind = item["kind"] else { return true }
        guard let word = kind.stringValue else { return true }
        return word.isEmpty || word == shellWord || AgentCatalog.find(word) != nil
    }

    private static func sessionIn(_ item: JsonNode) -> TerminalSession? {
        let id = item["id"]?.stringValue ?? ""
        let environment = item["environment"]?.stringValue ?? ""
        let folder = SessionName.folderPath(item["folder"]?.stringValue)
        if id.isEmpty || environment.isEmpty || folder.isEmpty {
            return nil
        }

        let name = SessionName.clean(item["name"]?.stringValue)
        var session = TerminalSession(
            id: id, environment: environment, folder: folder,
            name: name.isEmpty ? SessionName.folderName(folder) : name)

        let kind = item["kind"]?.stringValue
        session.kind = kind == shellWord ? .shell : .agent
        session.agent = AgentCatalog.find(kind)?.id ?? AgentCatalog.claudeId
        session.started = item["started"]?.boolValue == true
        session.closed = item["closed"]?.boolValue == true
        session.named = item["named"]?.boolValue == true
        session.lastUsed = item["lastUsed"]?.int64Value ?? 0
        // It becomes an argument of the agent, so only a real id is taken.
        if let conversation = item["conversation"]?.stringValue, conversation.utf8.count == 36, UUID(uuidString: conversation) != nil {
            session.conversation = conversation
        }
        return session
    }
}
