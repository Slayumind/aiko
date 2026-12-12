import AikoKit
import Foundation

/// The questions of the guard that wait for the owner (D-594): one file per question, written by the
/// hook in the bridge and taken away by it when the answer came or the time ran out. A session may
/// wait on several at once (its subagents); the window shows the oldest and answers by a file beside
/// it. No timers here: the file system says when a question came or went. The twin of GuardAsks.cs.
@MainActor
final class GuardAsks {
    private let folder = Store.folders.permissionsFolder
    private var source: DispatchSourceFileSystemObject?
    private var asks: [String: [GuardAsk]] = [:]

    /// Answered here, while the hook has not yet taken the question away.
    private var answered: Set<String> = []

    /// A question came or went.
    var changed: (() -> Void)?

    init() {
        try? FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        asks = read()
        watch()
    }

    /// The oldest question a session waits on, or nil.
    func of(_ session: String) -> GuardAsk? {
        asks[session]?.min { $0.askedAt < $1.askedAt }
    }

    /// The owner's answer: the hook reads it and lets the command run once, or refuses it. For the
    /// session (D-598) the kind of the command is written for the session first, so the next command
    /// of that kind runs without a question.
    func answer(_ session: String, allow: Bool, forSession: Bool = false) {
        guard let ask = of(session), let file = GuardAsk.answerFile(session, ask.id) else { return }
        do {
            if allow, forSession, let allowFile = GuardAsk.allowFile(session) {
                let allowance = GuardAllowance.fromJson(text(allowFile)).with(ask.kind)
                try allowance.toJson().write(toFile: path(allowFile), atomically: true, encoding: .utf8)
            }
            let now = Int64(Date().timeIntervalSince1970 * 1000)
            let answer = GuardAnswer(id: ask.id, allow: allow, at: now, forSession: allow && forSession)
            try answer.toJson().write(toFile: path(file), atomically: true, encoding: .utf8)
        } catch {
            // The question stays: the owner can answer again, and without an answer it expires.
            TerminalLog.guardAnswerNotWritten()
            return
        }

        answered.insert(ask.id)
        look()
    }

    /// A session closed: what was allowed for it goes with it (D-598).
    func forget(_ session: String) {
        if let file = GuardAsk.allowFile(session) {
            try? FileManager.default.removeItem(atPath: path(file))
        }
    }

    /// Aiko starts with new sessions: what was allowed for the old ones asks again (D-598),
    /// and a question whose hook was stopped goes.
    func forgetLeftovers() {
        let now = Int64(Date().timeIntervalSince1970 * 1000)
        for name in names() where GuardAsk.isLeftover(name, text(name), now) {
            try? FileManager.default.removeItem(atPath: path(name))
        }
    }

    /// The branch of the repository the folder is in, read from its HEAD; nil outside one.
    static func branch(of folder: String) -> String? {
        var place = URL(fileURLWithPath: folder).standardizedFileURL
        while true {
            let git = place.appendingPathComponent(".git")
            var isFolder: ObjCBool = false
            if FileManager.default.fileExists(atPath: git.path, isDirectory: &isFolder) {
                return isFolder.boolValue ? head(git) : linkedHead(git, from: place)
            }

            guard place.path != "/" else { return nil }
            place.deleteLastPathComponent()
        }
    }

    /// A worktree: .git is a file that names the folder of its HEAD.
    private static func linkedHead(_ git: URL, from place: URL) -> String? {
        guard let link = try? String(contentsOf: git, encoding: .utf8), link.hasPrefix("gitdir:") else { return nil }
        let path = link.dropFirst("gitdir:".count).trimmingCharacters(in: .whitespacesAndNewlines)
        return head(URL(fileURLWithPath: path, relativeTo: place))
    }

    private static func head(_ folder: URL) -> String? {
        GuardWords.branch(try? String(contentsOf: folder.appendingPathComponent("HEAD"), encoding: .utf8))
    }

    private func watch() {
        let descriptor = open(folder, O_EVTONLY)
        guard descriptor >= 0 else { return }
        let source = DispatchSource.makeFileSystemObjectSource(fileDescriptor: descriptor, eventMask: .write, queue: .main)
        source.setEventHandler { [weak self] in
            MainActor.assumeIsolated { self?.look() }
        }
        source.setCancelHandler { close(descriptor) }
        self.source = source
        source.resume()
    }

    /// Something in the folder changed. The folder holds a file or two, so it is read whole.
    private func look() {
        let now = read()
        guard now != asks else { return }
        asks = now
        changed?()
    }

    private func read() -> [String: [GuardAsk]] {
        let now = Int64(Date().timeIntervalSince1970 * 1000)
        var found: [String: [GuardAsk]] = [:]
        for name in names().sorted() {
            guard let file = GuardAsk.ofAskFile(name), let ask = GuardAsk.fromJson(text(name)),
                  ask.id == file.id, !ask.expired(now), !answered.contains(ask.id) else { continue }
            found[file.session, default: []].append(ask)
        }
        return found
    }

    private func names() -> [String] {
        (try? FileManager.default.contentsOfDirectory(atPath: folder)) ?? []
    }

    private func text(_ name: String) -> String? { try? String(contentsOfFile: path(name), encoding: .utf8) }

    private func path(_ name: String) -> String { (folder as NSString).appendingPathComponent(name) }
}
