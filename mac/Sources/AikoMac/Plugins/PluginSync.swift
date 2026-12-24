import AikoKit
import Foundation

/// Runs the real claude command the way a person would from a fresh terminal (D-203).
///
/// Never the claude on PATH: that is Aiko's shim, and in a bound folder it overrides the config
/// folder we ask for. Never with the variables of a Claude Code session either: inside a session
/// Claude Code ignores -y and refuses to run a command source.
///
/// The twin of Plugins/ClaudeCli.cs.
struct ClaudeCliProcess: ClaudeCli {
    let claude: String

    func run(configDirectory: String, arguments: [String], timeout: TimeInterval) -> CliResult {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: claude)
        process.arguments = arguments
        process.currentDirectoryURL = URL(fileURLWithPath: NSTemporaryDirectory())

        var environment = ProcessInfo.processInfo.environment
        for name in environment.keys
        where name == "CLAUDECODE" || name == ClaudeConfigFolder.variableName
            || name.hasPrefix("CLAUDE_CODE_") || name.hasPrefix("AIKO_") {
            environment.removeValue(forKey: name)
        }

        // Environment 1 runs without the variable, like a plain claude and the IDE panel (D-156).
        if !ClaudeConfigFolder.isDefault(.macOS, configDirectory, NSHomeDirectory()) {
            environment[ClaudeConfigFolder.variableName] = configDirectory
        }

        process.environment = environment
        // Both streams go nowhere rather than into a pipe nobody drains: a chatty command that
        // fills a pipe never exits.
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice
        process.standardInput = FileHandle.nullDevice

        do {
            try process.run()
        } catch {
            return CliResult(exitCode: -1, timedOut: false)
        }

        let deadline = Date().addingTimeInterval(timeout)
        while process.isRunning && Date() < deadline {
            Thread.sleep(forTimeInterval: 0.05)
        }

        if process.isRunning {
            process.terminate()
            return CliResult(exitCode: -1, timedOut: true)
        }

        return CliResult(exitCode: Int(process.terminationStatus), timedOut: false)
    }
}

/// The skills plugin that ships with this copy of Aiko, and its copy in the local marketplace
/// (D-234). Claude Code installs from the copy; the copy is renewed only when a file changed.
///
/// The twin of Plugins/SkillShelf.cs.
enum SkillShelf {
    private static let source: String = {
        let resources = Bundle.main.resourceURL?.path
            ?? (Bundle.main.executablePath.map { ($0 as NSString).deletingLastPathComponent } ?? ".")
        return (resources as NSString)
            .appendingPathComponent(SkillPlugin.folderName)
            .appending("/")
            .appending(SkillCatalog.pluginName)
    }()

    private nonisolated(unsafe) static var found: (plugin: SkillPlugin?, skills: [String])?

    static var shipped: SkillPlugin? { findShipped().plugin }

    static var skills: [String] { findShipped().skills }

    /// Copies the plugin into the marketplace folder when its files differ from the copy there, and
    /// removes every other plugin folder, such as the one-skill plugins of older versions.
    static func copyTo(_ marketplaceFolder: String) -> Bool {
        let target = (marketplaceFolder as NSString).appendingPathComponent(SkillPlugin.folderName)
        var changed = false

        if let plugin = shipped {
            changed = copy(to: (target as NSString).appendingPathComponent(plugin.name))
        }

        let inside = (try? FileManager.default.contentsOfDirectory(atPath: target)) ?? []
        for old in inside where old != shipped?.name {
            try? FileManager.default.removeItem(
                atPath: (target as NSString).appendingPathComponent(old))
        }

        return changed
    }

    /// Copies the plugin as it ships into this folder and says its version; nil when this build has
    /// none.
    static func copyPlugin(to target: String) -> String? {
        guard shipped != nil else { return nil }
        _ = copy(to: target)
        return SkillPlugin.versionOf(try? String(contentsOfFile: manifestIn(target), encoding: .utf8))
    }

    private static func copy(to target: String) -> Bool {
        let manager = FileManager.default
        let names = (manager.enumerator(atPath: source)?.allObjects as? [String]) ?? []
        let files = names
            .map { (relative: $0, path: (source as NSString).appendingPathComponent($0)) }
            .filter { !isDirectory($0.path) }
            .sorted { $0.relative < $1.relative }

        let contents = files.compactMap { file -> (path: String, content: Data)? in
            guard let data = manager.contents(atPath: file.path) else { return nil }
            return (file.relative, data)
        }

        guard let manifestText = try? String(contentsOfFile: manifestIn(source), encoding: .utf8),
              let manifest = SkillPlugin.versionedManifest(
                  manifestText, SkillPlugin.contentHash(contents))
        else {
            return false
        }

        if let copied = try? String(contentsOfFile: manifestIn(target), encoding: .utf8),
           SkillPlugin.versionOf(copied) == SkillPlugin.versionOf(manifest) {
            return false
        }

        // A new folder moved into place in one step, so Claude Code never copies half a plugin.
        let temporary = target + ".\(ProcessInfo.processInfo.processIdentifier).tmp"
        try? manager.removeItem(atPath: temporary)

        do {
            for file in files {
                let destination = (temporary as NSString).appendingPathComponent(file.relative)
                try manager.createDirectory(
                    atPath: (destination as NSString).deletingLastPathComponent,
                    withIntermediateDirectories: true)
                try manager.copyItem(atPath: file.path, toPath: destination)
            }

            try manifest.write(toFile: manifestIn(temporary), atomically: true, encoding: .utf8)
            try? manager.removeItem(atPath: target)
            try manager.createDirectory(
                atPath: (target as NSString).deletingLastPathComponent, withIntermediateDirectories: true)
            try manager.moveItem(atPath: temporary, toPath: target)
            return true
        } catch {
            Log.write("plugins: could not copy the skills plugin (\(error.localizedDescription))")
            try? manager.removeItem(atPath: temporary)
            return false
        }
    }

    private static func findShipped() -> (plugin: SkillPlugin?, skills: [String]) {
        if let found { return found }

        let manifest = try? String(contentsOfFile: manifestIn(source), encoding: .utf8)
        guard let plugin = SkillPlugin.fromManifest(manifest) else {
            found = (nil, [])
            return found!
        }

        let skillsFolder = (source as NSString).appendingPathComponent(SkillPlugin.skillsFolder)
        let skills = ((try? FileManager.default.contentsOfDirectory(atPath: skillsFolder)) ?? [])
            .filter {
                FileManager.default.fileExists(
                    atPath: (skillsFolder as NSString).appendingPathComponent($0) + "/SKILL.md")
            }
            .sorted()

        found = (plugin, skills)
        return found!
    }

    private static func manifestIn(_ pluginFolder: String) -> String {
        (pluginFolder as NSString).appendingPathComponent(".claude-plugin/plugin.json")
    }

    private static func isDirectory(_ path: String) -> Bool {
        var directory: ObjCBool = false
        return FileManager.default.fileExists(atPath: path, isDirectory: &directory) && directory.boolValue
    }
}

/// Brings every Claude Code folder in line with the persona switches (D-201, D-234).
///
/// What a folder should have is decided in AikoKit.PluginPlan; this reads the files, writes the
/// marketplace and runs claude. All of it happens on one background queue, one folder after
/// another: two claude processes writing the same settings.json would lose a change.
///
/// The twin of Plugins/PluginSync.cs.
enum PluginSync {
    private static let queue = DispatchQueue(label: "org.slayumind.aiko.plugins")

    /// Checks every folder and changes only what differs. Reading three small files per folder is
    /// all it costs when nothing is to be done.
    static func request(_ why: String) {
        enqueue { reconcile(why, updatePersona: false) }
    }

    /// The persona text changed, for example the temperament: installed persona plugins take the
    /// new text for the next session.
    static func personaChanged() {
        enqueue { reconcile("persona changed", updatePersona: true) }
    }

    /// For an environment that is going: its keys already left settings.json, and this takes out
    /// what Claude Code keeps in its own plugin files.
    static func remove(_ folders: [String], _ why: String) {
        enqueue { removeFrom(folders, why) }
    }

    /// The same work while the caller waits, for the way out: after this Aiko deletes the folder
    /// the marketplace lives in, so it cannot be left running behind us. A deadline keeps a slow
    /// Claude Code from holding the removal open for ever; whatever is left undone only means
    /// Claude Code keeps a record of plugins that no longer load. The twin of PluginSync.RemoveNow.
    static func removeNow(_ folders: [String], _ why: String, deadline: Date) {
        queue.sync { removeFrom(folders, why, deadline: deadline) }
    }

    private static func enqueue(_ work: @escaping @Sendable () -> Void) {
        queue.async(execute: work)
    }

    private static func reconcile(_ why: String, updatePersona: Bool) {
        let environments = EnvironmentSettings.fromJson(read(Store.folders.environmentsFile))
        AgentPluginSync.reconcile(environments)
        let skills = SkillShelf.skills

        let folders = environments.environments
            .flatMap { environment in
                environment.configDirectories.map { folder in
                    (folder: folder,
                     environment: environment,
                     desired: PluginPlan.desired(environment, skills: skills),
                     state: state(of: folder))
                }
            }

        // The permission for the memory tools goes with Aiko: on where she is on, off where she is
        // off. Where the rule is already right this only reads the file.
        // The permission for the Office tools goes with the Office of the environment, and a
        // second environment does not read the CLAUDE.md of the first (D-543).
        for folder in folders {
            _ = ClaudeSettingsFile.setMemoryPermission(folder.folder, allowed: folder.environment.persona)
            _ = ClaudeSettingsFile.setOfficePermission(
                folder.folder, allowed: folder.environment.officeFolder != nil)
            _ = ClaudeSettingsFile.setClaudeMdExclude(folder.folder)
        }

        // With the persona off everywhere and nothing of ours installed, Aiko writes nothing at all.
        if folders.allSatisfy({
            $0.desired.isEmpty && $0.state.installed.isEmpty && $0.state.enabled.isEmpty
        }) {
            return
        }

        guard let written = writeMarketplace() else { return }

        let update = updatePersona || written.marketplaceChanged
        let plans = folders
            .map { folder -> (folder: String, elsewhere: String?, hash: String?, officeHash: String?, rulesHash: String?, steps: [PluginStep]) in
                let hash = personaHash(folder.environment)
                let officeHash = officeHash(folder.folder, folder.environment)
                let personaFile = PersonaPluginOutput.syncedFile(Store.folders, folder.folder)
                let officeFile = OfficePlugin.syncedFile(Store.folders, folder.folder)
                let rulesHash = rulesHash()
                let rulesFile = RulesPlugin.syncedFile(Store.folders, folder.folder)
                return (folder.folder, folder.state.marketplaceFolder, hash, officeHash, rulesHash,
                        stepsFor(folder.desired, folder.state,
                                 updatePersona: update || isStale(personaFile, hash),
                                 updateOffice: written.marketplaceChanged || isStale(officeFile, officeHash),
                                 updateRules: written.marketplaceChanged || isStale(rulesFile, rulesHash),
                                 skillsChanged: written.skillsChanged))
            }
            .filter { !$0.steps.isEmpty }

        guard !plans.isEmpty else { return }
        guard let claude = ClaudeLauncher.findClaude() else {
            Log.write("plugins: claude not found, nothing changed")
            return
        }

        let cli = ClaudeCliProcess(claude: claude)
        for plan in plans {
            // The log keeps only the name of that folder (LogText): a trace of what moved it.
            if let elsewhere = plan.elsewhere, plan.steps.contains(where: { $0.kind == .addMarketplace }) {
                Log.write("plugins: the marketplace of \((plan.folder as NSString).lastPathComponent) stood in another place: '\(elsewhere)'")
            }

            let results = PluginReconciler.apply(cli: cli, configDirectory: plan.folder, steps: plan.steps)
            noteSynced(PersonaPluginOutput.syncedFile(Store.folders, plan.folder),
                       PersonaPlugin.name, plan.hash, results)
            noteSynced(OfficePlugin.syncedFile(Store.folders, plan.folder),
                       OfficePlugin.name, plan.officeHash, results)
            noteSynced(RulesPlugin.syncedFile(Store.folders, plan.folder),
                       RulesPlugin.name, plan.rulesHash, results)
            tell(why, plan.folder, results)
        }
    }

    /// The hash of the persona plugin this folder should have now, or nil when the bridge is not
    /// found: then nothing is compared and nothing is noted.
    private static func personaHash(_ environment: AikoEnvironment) -> String? {
        guard environment.persona, let bridge = BridgePath.current() else { return nil }

        return PersonaPlugin.contentHash(PersonaPlugin.files(Store.persona().temperament, bridge))
    }

    /// The hash of the Office plugin, or nil where the environment has no Office or the bridge is
    /// not found. Without it an installed aiko-office kept the bridge path and the skill of the
    /// Aiko that installed it.
    private static func officeHash(_ folder: String, _ environment: AikoEnvironment) -> String? {
        guard environment.officeFolder != nil, let bridge = BridgePath.current() else { return nil }

        return PersonaPlugin.contentHash(OfficePlugin.files(bridge, folder))
    }

    /// The hash of the rules plugin, the same for every environment; nil when the bridge is not found.
    private static func rulesHash() -> String? {
        BridgePath.current().map { PersonaPlugin.contentHash(RulesPlugin.files($0)) }
    }

    private static func isStale(_ syncedFile: String, _ hash: String?) -> Bool {
        guard let hash else { return false }

        return PersonaPluginOutput.needsUpdate(read(syncedFile), hash)
    }

    /// Noted only after Claude Code took the plugin: a failed install or update is tried again.
    private static func noteSynced(
        _ path: String, _ plugin: String, _ hash: String?,
        _ results: [(step: PluginStep, result: CliResult)]
    ) {
        let id = AikoMarketplace.pluginId(plugin)
        let taken = results.contains {
            $0.result.succeeded && $0.step.target == id && ($0.step.kind == .install || $0.step.kind == .update)
        }
        guard let hash, taken else { return }

        // Not noted when this fails: the next sync updates the plugin once more, which costs a
        // few seconds.
        try? FileManager.default.createDirectory(
            atPath: (path as NSString).deletingLastPathComponent, withIntermediateDirectories: true)
        try? hash.write(toFile: path, atomically: true, encoding: .utf8)
    }

    private static func removeFrom(_ folders: [String], _ why: String, deadline: Date? = nil) {
        let withPlugins = folders
            .filter { FileManager.default.fileExists(atPath: $0) }
            .map { (folder: $0, steps: PluginPlan.removal(state(of: $0))) }
            .filter { !$0.steps.isEmpty }

        guard !withPlugins.isEmpty else { return }
        guard let claude = ClaudeLauncher.findClaude() else {
            Log.write("plugins: \(why): claude not found, the plugins stay turned off")
            return
        }

        let cli = ClaudeCliProcess(claude: claude)
        for plan in withPlugins {
            let results = PluginReconciler.apply(
                cli: cli,
                configDirectory: plan.folder,
                steps: plan.steps,
                now: deadline == nil ? nil : { Date() },
                deadline: deadline)

            // The command writes an empty enabledPlugins back into the file Aiko just cleaned.
            _ = ClaudeSettingsFile.tidyAfterPluginRemoval(plan.folder)
            tell(why, plan.folder, results)
        }
    }

    private static func stepsFor(
        _ desired: Set<String>, _ state: PluginState,
        updatePersona: Bool, updateOffice: Bool, updateRules: Bool, skillsChanged: Bool
    ) -> [PluginStep] {
        var steps = PluginPlan.steps(
            desired: desired, state: state, marketplaceFolder: Store.folders.marketplaceFolder)

        let persona = AikoMarketplace.pluginId(PersonaPlugin.name)
        if updatePersona && desired.contains(persona) && state.installed.contains(persona) {
            steps.append(PluginStep(.update, persona))
        }

        let office = AikoMarketplace.pluginId(OfficePlugin.name)
        if updateOffice && desired.contains(office) && state.installed.contains(office) {
            steps.append(PluginStep(.update, office))
        }

        let rules = AikoMarketplace.pluginId(RulesPlugin.name)
        if updateRules && desired.contains(rules) && state.installed.contains(rules) {
            steps.append(PluginStep(.update, rules))
        }

        // The skills plugin got other files with a new Aiko: installed copies take the new version.
        let skills = AikoMarketplace.pluginId(SkillCatalog.pluginName)
        if skillsChanged && desired.contains(skills) && state.installed.contains(skills) {
            steps.append(PluginStep(.update, skills))
        }

        return steps
    }

    private static func state(of folder: String) -> PluginState {
        PluginState.read(
            settingsJson: read((folder as NSString).appendingPathComponent("settings.json")),
            installedJson: read((folder as NSString).appendingPathComponent("plugins/installed_plugins.json")),
            knownMarketplacesJson: read((folder as NSString).appendingPathComponent("plugins/known_marketplaces.json")))
    }

    /// Written only when the text differs, so the marketplace folder is not touched for nothing.
    private static func writeMarketplace() -> (marketplaceChanged: Bool, skillsChanged: Bool)? {
        guard let bridge = BridgePath.current(),
              let command = AikoMarketplace.personaCommand(.macOS, bridge, Store.folders)
        else {
            Log.write("plugins: no command Claude Code would accept for the bridge, nothing changed")
            return nil
        }

        let skillsChanged = SkillShelf.copyTo(Store.folders.marketplaceFolder)
        let path = Store.folders.marketplaceFile
        // The Office plugin comes from the bridge as the persona does (D-510). Without it the plan
        // of plugins asked to install aiko-office from a marketplace that did not list it.
        let json = AikoMarketplace.json(
            command, skills: SkillShelf.shipped,
            officeCommand: AikoMarketplace.officeCommand(.macOS, bridge, Store.folders),
            rulesCommand: AikoMarketplace.rulesCommand(.macOS, bridge, Store.folders))
        let before = read(path)

        guard before != json else {
            return (false, skillsChanged)
        }

        do {
            try FileManager.default.createDirectory(
                atPath: (path as NSString).deletingLastPathComponent, withIntermediateDirectories: true)
            try json.write(toFile: path, atomically: true, encoding: .utf8)
        } catch {
            Log.write("plugins: marketplace could not be written (\(error.localizedDescription))")
            return nil
        }

        return (before != nil, skillsChanged)
    }

    private static func tell(
        _ why: String, _ folder: String, _ results: [(step: PluginStep, result: CliResult)]
    ) {
        let failed = results.filter { !$0.result.succeeded }
        let names = failed
            .map { "\($0.step.kind) exit \($0.result.exitCode)\($0.result.timedOut ? " timeout" : "")" }
            .joined(separator: ", ")

        Log.write("plugins: \(why): \((folder as NSString).lastPathComponent): "
            + "\(results.map { "\($0.step.kind)" }.joined(separator: ", ")), \(failed.count) failed"
            + (failed.isEmpty ? "" : " (\(names))"))
    }

    private static func read(_ path: String) -> String? {
        try? String(contentsOfFile: path, encoding: .utf8)
    }
}
