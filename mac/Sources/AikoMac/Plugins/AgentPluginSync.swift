import AikoKit
import Foundation

/// Gives the skills of Aiko to the agents beside Claude Code, in the folder of each environment.
/// The agent installs them itself; Aiko fills a marketplace of plain folders and notes the versions
/// each folder took, so nothing runs when nothing changed. It runs on the queue of PluginSync.
///
/// The twin of Plugins/AgentPluginSync.cs.
enum AgentPluginSync {
    private static let patience: TimeInterval = 120

    private static var market: String {
        PlatformConventions.macOS.join(Store.folders.localFolder, "agent-marketplace")
    }

    static func reconcile(_ settings: EnvironmentSettings) {
        let homes = settings.environments.flatMap { environment in
            environment.agentFolders.sorted { $0.key < $1.key }.compactMap { id, folder in
                AgentCatalog.find(id).map { (environment: environment, agent: $0, folder: folder) }
            }
        }.filter { $0.agent.plugins != nil && FileManager.default.fileExists(atPath: $0.folder) }
        guard !homes.isEmpty else { return }

        let skills = SkillShelf.copyPlugin(to: inMarket(SkillPlugin.folderName, SkillCatalog.pluginName))
        do {
            try writeMarket()
        } catch {
            Log.write("plugins: no marketplace for the other agents (\(error.localizedDescription))")
            return
        }
        for home in homes {
            bring(home.agent, home.folder, AgentShelf.wanted(home.environment, skills))
        }
    }

    private static func bring(_ agent: AgentDescription, _ folder: String, _ wanted: [String: String]) {
        guard let plugins = agent.plugins, let program = AgentSignIn.find(agent) else { return }
        let note = inMarket("taken-" + SnapshotName.forConfigDirectory(folder) + ".txt")
        let taken = AgentShelf.readNote(try? String(contentsOfFile: note, encoding: .utf8))
        let commands = AgentShelf.commands(plugins, market, taken: taken, wanted: wanted)
        guard !commands.isEmpty else { return }

        for command in commands where !run(program, command, agent, folder) {
            // No note: the next start of Aiko tries again.
            Log.write("plugins: \(agent.id) did not take its skills")
            return
        }

        try? AgentShelf.note(wanted).write(toFile: note, atomically: true, encoding: .utf8)
        Log.write("plugins: \(agent.id) has \(wanted.count) plugins")
    }

    /// Runs the program in the folder of the account; true when it ended well.
    private static func run(_ program: String, _ arguments: [String], _ agent: AgentDescription, _ folder: String) -> Bool {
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
        do {
            try process.run()
        } catch {
            return false
        }

        let deadline = Date().addingTimeInterval(patience)
        while process.isRunning, Date() < deadline {
            Thread.sleep(forTimeInterval: 0.05)
        }
        if process.isRunning {
            process.terminate()
            return false
        }
        return process.terminationReason == .exit && process.terminationStatus == 0
    }

    private static func writeMarket() throws {
        try write(inMarket(".claude-plugin", "marketplace.json"), AgentShelf.marketplace())
        for (path, text) in AgentShelf.officeFiles() {
            try write(inMarket(SkillPlugin.folderName, OfficePlugin.name, path), text)
        }
    }

    private static func write(_ path: String, _ text: String) throws {
        if (try? String(contentsOfFile: path, encoding: .utf8)) == text { return }
        try FileManager.default.createDirectory(
            atPath: (path as NSString).deletingLastPathComponent, withIntermediateDirectories: true)
        try text.write(toFile: path, atomically: true, encoding: .utf8)
    }

    private static func inMarket(_ parts: String...) -> String {
        parts.reduce(market) { ($0 as NSString).appendingPathComponent($1) }
    }
}
