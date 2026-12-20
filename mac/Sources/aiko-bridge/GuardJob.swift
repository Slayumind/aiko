import AikoKit
import Foundation

/// The hook before a command that cannot be undone (D-594). Outside the terminal of Aiko Claude Code
/// asks itself; inside it the question goes to the window and the hook waits for the answer. The
/// twin of GuardCommand in Aiko.Bridge.
extension Bridge {
    /// How often the hook looks for the answer, in microseconds.
    private static let pause: UInt32 = 250_000

    /// Anything that goes wrong is a refusal: exit code 2 blocks the command.
    static func guardCommand(_ input: String, _ agent: AgentDescription) -> Int32 {
        guard let call = GuardHook.read(input, bash: GuardHook.bashOf(agent, .macOS)) else { return 0 }
        let folder = call.folder.isEmpty ? FileManager.default.currentDirectoryPath : call.folder
        guard let risk = CommandGuard.check(
            call.command, call.shell, folder: folder, home: NSHomeDirectory(), temp: NSTemporaryDirectory()) else { return 0 }

        do {
            let verdict = try verdict(risk, folder)
            if let output = GuardHook.output(verdict, risk, agent) {
                write(output + "\n")
            }
            return 0
        } catch {
            FileHandle.standardError.write(Data((GuardHook.failedReason + "\n").utf8))
            return 2
        }
    }

    private static func verdict(_ risk: GuardRisk, _ folder: String) throws -> GuardVerdict {
        let session = ProcessInfo.processInfo.environment[TerminalEvent.sessionVariable]
        guard let session, let allowFile = GuardAsk.allowFile(session) else { return .askClaude }

        // A kind the owner allowed for this session runs without a question (D-598). The window
        // writes the file; the hook only reads it.
        let allowance = GuardAllowance.fromJson(Disk.readIfThere(permission(allowFile)))
        return try GuardHook.allowed(risk, allowance) ?? askWindow(session, risk, folder)
    }

    /// Writes the question in its own file, waits for the answer of the window and takes both files
    /// away.
    private static func askWindow(_ session: String, _ risk: GuardRisk, _ folder: String) throws -> GuardVerdict {
        let id = UUID().uuidString.replacingOccurrences(of: "-", with: "").lowercased()
        let ask = GuardAsk(id: id, kind: risk.kind, command: risk.command, folder: folder, askedAt: nowMs())
        guard let askFile = GuardAsk.askFile(session, id), let answerFile = GuardAsk.answerFile(session, id) else {
            throw Failed("no file for the question")
        }

        let askPath = permission(askFile)
        let answerPath = permission(answerFile)
        try Disk.writeInOneStep(FileWrite(path: askPath, text: ask.toJson()))
        defer {
            try? FileManager.default.removeItem(atPath: askPath)
            try? FileManager.default.removeItem(atPath: answerPath)
        }

        while true {
            if let verdict = GuardHook.answered(ask, GuardAnswer.fromJson(Disk.readIfThere(answerPath)), nowMs()) {
                return verdict
            }
            usleep(pause)
        }
    }

    private static func permission(_ name: String) -> String {
        (AikoFolders.forThisMac().permissionsFolder as NSString).appendingPathComponent(name)
    }

    private static func nowMs() -> Int64 { Int64(Date().timeIntervalSince1970 * 1000) }
}
