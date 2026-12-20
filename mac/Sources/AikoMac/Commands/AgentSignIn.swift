import AikoKit
import Foundation

/// The sign-in of an agent beside Claude Code, done by its own program in the folder of one
/// environment. Aiko starts the program and reads only its exit code: what the program prints and
/// what it keeps in the folder are never read or logged (D-649).
///
/// The twin of Commands/AgentSignIn.cs.
@MainActor
enum AgentSignIn {
    /// Looked up at every start: an update may move the program.
    nonisolated static func find(_ agent: AgentDescription) -> String? {
        guard let account = agent.account else { return nil }
        return AgentAccounts.findProgram(
            .macOS, account, freshPath: ClaudeLauncher.freshPath(), userProfile: Store.home, localData: "",
            exists: { FileManager.default.isExecutableFile(atPath: $0) },
            newestFirst: newestFirst)
    }

    /// Whether the folder is signed in, as the program says.
    static func isSignedIn(_ agent: AgentDescription, _ folder: String) async -> Bool {
        guard FileManager.default.fileExists(atPath: folder), let account = agent.account else { return false }
        return await run(agent, folder, account.status) { _ in }
    }

    /// Opens the sign-in page in the browser and waits until the person is done there. False when
    /// the program gave up or was stopped; started hands over the program, to stop it.
    static func signIn(_ agent: AgentDescription, _ folder: String, started: (Process) -> Void) async -> Bool {
        guard let account = agent.account else { return false }
        do {
            try FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        } catch {
            Log.write("sign-in: no folder for \(agent.id) (\(error.localizedDescription))")
            return false
        }
        return await run(agent, folder, account.signIn, started: started)
    }

    private static func run(
        _ agent: AgentDescription, _ folder: String, _ arguments: [String], started: (Process) -> Void
    ) async -> Bool {
        guard let program = find(agent) else { return false }

        let process = Process()
        process.executableURL = URL(fileURLWithPath: program)
        process.arguments = arguments
        process.currentDirectoryURL = URL(fileURLWithPath: Store.home)
        var variables = ProcessEnvironment.variables([])
        variables[agent.configVariable] = folder
        process.environment = variables
        process.standardInput = FileHandle.nullDevice
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice

        return await withCheckedContinuation { (done: CheckedContinuation<Bool, Never>) in
            process.terminationHandler = { ended in
                done.resume(returning: ended.terminationReason == .exit && ended.terminationStatus == 0)
            }
            do {
                try process.run()
                started(process)
            } catch {
                process.terminationHandler = nil
                Log.write("sign-in: \(agent.id) did not run (\(error.localizedDescription))")
                done.resume(returning: false)
            }
        }
    }

    private nonisolated static func newestFirst(_ place: String) -> [String] {
        let folders = (try? FileManager.default.contentsOfDirectory(
            at: URL(fileURLWithPath: place), includingPropertiesForKeys: [.contentModificationDateKey])) ?? []
        func changed(_ folder: URL) -> Date {
            (try? folder.resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate ?? .distantPast
        }
        return folders.sorted { changed($0) > changed($1) }.map(\.path)
    }
}
