import AikoKit
import Foundation

/// The spend journal on disk (D-556): Aiko reads the journals of Claude Code and of Codex of every environment
/// with an Office from where it stopped, and adds the counters to the files of the month beside that
/// Office. It runs when Aiko starts and when the spend view opens, off the main thread, one run at a
/// time. What to count is decided in the core (SpendReader); here are only the files. The twin of
/// SpendScan.cs.
enum SpendScan {
    private static let block = 16 * 1024 * 1024

    /// One queue, so a run that finds another one going waits for it and adds nothing twice.
    private static let queue = DispatchQueue(label: "aiko.spend", qos: .utility)

    /// Reads what is new, then calls back on the main thread.
    @MainActor
    static func run(_ settings: EnvironmentSettings, then: (@MainActor @Sendable () -> Void)? = nil) {
        let today = OfficeStore.today
        // The conversations of Codex have ids of its own; the Office knows the sessions of Aiko.
        let sessions = settings.environments.contains { !$0.agentFolders.isEmpty } ? Store.terminal() : .empty
        queue.async {
            for environment in settings.environments {
                guard let folder = officeFolder(environment) else { continue }
                do {
                    try run(environment, folder, today, sessions)
                } catch {
                    Log.write("spend: \(environment.name) not read (\(type(of: error)))")
                }
            }
            if let then {
                DispatchQueue.main.async { MainActor.assumeIsolated { then() } }
            }
        }
    }

    /// The counters of every environment with an Office, for the months of the last 30 days.
    static func load(_ environments: [AikoEnvironment], _ today: DateOnly) -> [SpendCount] {
        let months = Set([today, today.addingDays(-30)].map { SpendJournal.fileName(Heartbeat.monthKey($0)) }).sorted()
        return environments.compactMap(officeFolder).flatMap { folder in
            months.flatMap { SpendJournal.read(text(join(folder, $0))) }
        }
    }

    private static func officeFolder(_ environment: AikoEnvironment) -> String? {
        environment.officeFolder.flatMap { FileManager.default.fileExists(atPath: $0) ? $0 : nil }
    }

    private static func run(
        _ environment: AikoEnvironment, _ folder: String, _ today: DateOnly, _ sessions: TerminalSessions
    ) throws {
        let placesFile = join(folder, SpendJournal.readFileName)
        var places = SpendJournal.readPlaces(text(placesFile))
        // A spoiled Office reads as empty: the spend still counts, by folder, without decks.
        let office = try OfficeDisk.readChecked(folder, today).book.office
        var added: [SpendCount] = []
        for file in environment.configDirectories.flatMap({ journals(join($0, "projects")) }) {
            let agent = agent(of: file)
            let found = try read(file, from: places[file] ?? SpendPlace()) {
                SpendReader.read(SpendChunk($0, bytes: $1, from: $2, agent: agent), environment.name, office)
            }
            added += found.counts
            places[file] = found.next
        }
        for (id, account) in environment.agentFolders {
            guard let agent = AgentCatalog.find(id), let journal = agent.journal, journal.format == CodexJournal.format else { continue }
            for file in journals(join(account, journal.folder)) {
                let found = try read(file, from: places[file] ?? SpendPlace()) {
                    SpendReader.readCodex(SpendChunk($0, bytes: $1, from: $2), environment.name, office, agent) {
                        sessions.ownerOfConversation($0)?.id
                    }
                }
                added += found.counts
                places[file] = found.next
            }
        }

        for (month, counts) in Dictionary(grouping: added, by: { SpendJournal.fileName($0.day) }) {
            let path = join(folder, month)
            try write(SpendJournal.write(SpendJournal.merge(SpendJournal.read(text(path)), counts)), to: path)
        }
        try write(SpendJournal.writePlaces(places), to: placesFile)
    }

    /// The journals in a folder written since the counting began.
    private static func journals(_ folder: String) -> [String] {
        let walker = FileManager.default.enumerator(at: URL(fileURLWithPath: folder), includingPropertiesForKeys: [.contentModificationDateKey])
        let start = startOfCounting
        var found: [String] = []
        while let file = walker?.nextObject() as? URL {
            guard file.pathExtension == "jsonl",
                  let written = try? file.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate,
                  written >= start else { continue }
            found.append(file.path)
        }
        return found
    }

    private static var startOfCounting: Date {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = .current
        let day = SpendJournal.start
        return calendar.date(from: DateComponents(year: day.year, month: day.month, day: day.day)) ?? .distantPast
    }

    /// What one journal says from the saved place on, in blocks of whole lines: a journal can be
    /// hundreds of megabytes.
    private static func read(
        _ path: String, from start: SpendPlace, _ count: (String, Int64, SpendPlace) -> SpendRead
    ) throws -> (counts: [SpendCount], next: SpendPlace) {
        let file = try FileHandle(forReadingFrom: URL(fileURLWithPath: path))
        defer { try? file.close() }
        var place = start.inFile(of: Int64(try file.seekToEnd()))
        try file.seek(toOffset: UInt64(place.offset))

        var counts: [SpendCount] = []
        var kept = Data()
        while let next = try autoreleasepool(invoking: { try file.read(upToCount: block) }), !next.isEmpty {
            kept.append(next)
            let whole = SpendReader.wholeLines(kept)
            guard whole > 0 else { continue }
            let text = String(decoding: kept.prefix(whole), as: UTF8.self)
            let read = count(text, Int64(whole), place)
            counts += read.counts
            place = read.next
            kept = Data(kept.dropFirst(whole))
        }
        return (counts, place)
    }

    /// The type of a subagent, from the file Claude Code keeps beside its journal; nil for a session.
    private static func agent(of path: String) -> String? {
        let file = URL(fileURLWithPath: path)
        guard file.deletingLastPathComponent().lastPathComponent.lowercased() == "subagents" else { return nil }
        return SpendJournal.agentType(text(file.deletingPathExtension().path + ".meta.json")) ?? "subagent"
    }

    private static func text(_ path: String) -> String? { try? String(contentsOfFile: path, encoding: .utf8) }

    private static func write(_ text: String, to path: String) throws {
        try text.write(toFile: path, atomically: true, encoding: .utf8)
    }

    private static func join(_ folder: String, _ name: String) -> String { (folder as NSString).appendingPathComponent(name) }
}
