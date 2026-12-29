import AikoKit
import Foundation

/// Asks an agent whether the person let the hooks of Aiko run (HooksReview). Its server starts for one
/// question, with no window and no request to a model, and takes a fifth of a second.
///
/// The twin of Commands/AgentHooks.cs.
enum AgentHooks {
    private static let patience: TimeInterval = 5

    /// False also when the agent did not answer: then the person is asked, as before.
    static func trusted(_ agent: AgentDescription, account: String, folder: String, hooks: [String]) async -> Bool {
        guard !agent.hooksServer.isEmpty, !hooks.isEmpty, let program = AgentSignIn.find(agent) else { return false }
        var variables = ProcessEnvironment.variables([])
        variables[agent.configVariable] = account
        let arguments = hooks + agent.hooksServer
        let environment = variables
        let answer = await Task.detached { ask(program, arguments, environment, folder) }.value
        if answer == nil {
            Log.write("hooks: \(agent.id) did not answer")
        }
        return answer ?? false
    }

    private static func ask(
        _ program: String, _ arguments: [String], _ environment: [String: String], _ folder: String
    ) -> Bool? {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: program)
        process.arguments = arguments
        process.environment = environment
        process.currentDirectoryURL = URL(fileURLWithPath: Store.home)
        let input = Pipe()
        let output = Pipe()
        process.standardInput = input
        process.standardOutput = output
        process.standardError = FileHandle.nullDevice
        // A program that is gone already must not take Aiko with it by a signal.
        _ = fcntl(input.fileHandleForWriting.fileDescriptor, F_SETNOSIGPIPE, 1)

        do {
            try process.run()
            let late = DispatchWorkItem { process.terminate() }
            DispatchQueue.global().asyncAfter(deadline: .now() + patience, execute: late)
            defer {
                late.cancel()
                if process.isRunning { process.terminate() }
            }

            let lines = HooksReview.lines(folder).map { $0 + "\n" }.joined()
            try input.fileHandleForWriting.write(contentsOf: Data(lines.utf8))
            return answer(from: output.fileHandleForReading)
        } catch {
            return nil
        }
    }

    /// Reads line by line until the answer; nil when the program ended without one.
    private static func answer(from output: FileHandle) -> Bool? {
        var read = Data()
        while true {
            let more = output.availableData
            guard !more.isEmpty else { return nil }
            read.append(more)
            while let end = read.firstIndex(of: UInt8(ascii: "\n")) {
                let line = String(decoding: read[read.startIndex..<end], as: UTF8.self)
                read = Data(read[read.index(after: end)...])
                if let trusted = HooksReview.trusted(line) {
                    return trusted
                }
            }
        }
    }
}
