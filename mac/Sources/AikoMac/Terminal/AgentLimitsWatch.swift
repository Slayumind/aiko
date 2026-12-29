import AikoKit
import Foundation

/// The limits of the agents beside Claude Code (AIKO-716), read from the files they keep of their
/// sessions. Nothing watches the disk: the window asks to read when it opens and when a session of the
/// agent did something. Only the end of the newest files is read, off the main thread, and only the
/// percents and the times are kept, in memory. What a record means is decided in CodexJournal. The twin
/// of AgentLimitsWatch.cs.
@MainActor
final class AgentLimitsWatch {
    /// A limit belongs to the account, so the newest files say it all; a few of them, because a session
    /// and its subagents write side by side.
    private nonisolated static let files = 4

    /// The records of a limit come with every answer: the last ones are in the end of the file.
    private nonisolated static let tail: UInt64 = 512 * 1024

    private var known: [String: LimitSnapshot] = [:]
    private var ends: [String: Date] = [:]
    private var reading: Set<String> = []
    private var again: Set<String> = []

    /// Whether a session of an agent runs in the window of Aiko, by the environment and the agent; nil until
    /// the window is made.
    var runsHere: ((String, String) -> Bool)?

    /// Whether Claude Code works in an environment outside the window. Without it nobody can tell.
    var worksOutside: ((AikoEnvironment) -> Bool)?

    /// New numbers came.
    var changed: (() -> Void)?

    /// What is known of every agent of an environment but Claude Code, whose limits come another way.
    func of(_ environment: AikoEnvironment) -> [AgentLimit] {
        environment.agentFolders.sorted { $0.key < $1.key }
            .filter { AgentCatalog.find($0.key)?.journal != nil }
            .map { AgentLimit($0.key, known[$0.value] ?? .noData(environment.name)) }
    }

    /// Every agent of an environment with what is known of its limits and whether the person works with it
    /// now: Claude Code by its own snapshot, the agent of the environment first.
    func all(_ environment: AikoEnvironment, _ claude: LimitSnapshot?) -> [AgentLimit] {
        let all = ([AgentLimit(AgentCatalog.claudeId, claude ?? .noData(environment.name))] + of(environment)).map {
            AgentLimit($0.agent, $0.snapshot, inUse: inUse(environment, $0.agent))
        }
        return all.filter { $0.agent == environment.defaultAgent } + all.filter { $0.agent != environment.defaultAgent }
    }

    /// The hooks that tell of the sessions outside come with the persona (D-206).
    private func inUse(_ environment: AikoEnvironment, _ agent: String) -> Bool {
        AgentLimit.works(
            agent,
            runsHere: runsHere?(environment.name, agent) ?? false,
            outside: environment.persona ? worksOutside?(environment) : nil)
    }

    /// When the last turn of a conversation ended on the limit; nil when it did not, or is not known.
    func endOf(_ conversation: String) -> Date? { ends[conversation] }

    /// Reads the files of the agents of this environment. A call during a reading reads once more after it.
    func read(_ environment: AikoEnvironment) {
        for (id, account) in environment.agentFolders {
            guard let journal = AgentCatalog.find(id)?.journal, journal.format == CodexJournal.format else { continue }
            guard reading.insert(account).inserted else {
                again.insert(account)
                continue
            }

            let before = known[account] ?? .noData(environment.name)
            let folder = (account as NSString).appendingPathComponent(journal.folder)
            DispatchQueue.global(qos: .utility).async { [weak self] in
                let read = Self.newest(folder, before)
                DispatchQueue.main.async { MainActor.assumeIsolated { self?.came(environment, account, read.limits, read.ends) } }
            }
        }
    }

    private func came(_ environment: AikoEnvironment, _ account: String, _ read: LimitSnapshot, _ found: [String: Date?]) {
        reading.remove(account)
        var moved = known[account] != read
        known[account] = read
        for (conversation, end) in found {
            moved = moved || ends[conversation] != end
            ends[conversation] = end
        }
        if moved {
            changed?()
        }
        if again.remove(account) != nil {
            self.read(environment)
        }
    }

    /// The limits after the newest files, and of each of their conversations when its last turn ended on
    /// the limit.
    private nonisolated static func newest(_ folder: String, _ before: LimitSnapshot) -> (limits: LimitSnapshot, ends: [String: Date?]) {
        let walker = FileManager.default.enumerator(
            at: URL(fileURLWithPath: folder), includingPropertiesForKeys: [.contentModificationDateKey])
        var found: [(file: URL, written: Date)] = []
        while let file = walker?.nextObject() as? URL {
            guard file.pathExtension == "jsonl",
                  let written = try? file.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate
            else { continue }
            found.append((file, written))
        }
        var known = before
        var ends: [String: Date?] = [:]
        for one in found.sorted(by: { $0.written > $1.written }).prefix(files).reversed() {
            let text = end(one.file)
            known = CodexJournal.limits(text, known)
            if let conversation = CodexJournal.conversationOf(one.file.path) {
                ends[conversation] = CodexJournal.limitEnd(text)
            }
        }
        return (known, ends)
    }

    private nonisolated static func end(_ file: URL) -> String {
        guard let handle = try? FileHandle(forReadingFrom: file) else { return "" }
        defer { try? handle.close() }
        guard let length = try? handle.seekToEnd(), (try? handle.seek(toOffset: length > tail ? length - tail : 0)) != nil,
              let data = try? handle.readToEnd() else { return "" }
        return String(decoding: data, as: UTF8.self)
    }
}
