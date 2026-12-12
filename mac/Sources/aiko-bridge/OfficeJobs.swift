import AikoKit
import Foundation

/// The jobs of the aiko-office plugin: its build, its server and its hook at session start. What to
/// answer is decided in `OfficeServer` and `OfficeBridge`; this finds the Office of the session,
/// reads it under its lock and writes it back. The twin of the Office part of Aiko.Bridge.
extension Bridge {
    /// The Claude Code folder the plugin was built for, or the one this run belongs to for an older
    /// plugin without it in the arguments.
    static func officeConfigDirectory(_ arguments: [String]) -> String {
        OfficeBridge.configDirectoryFrom(arguments) ?? configDirectory(AikoFolders.forThisMac())
    }

    /// The session start hook of the Office plugin: a few lines for the model, and the work of the
    /// session when Aiko's terminal linked it (D-547). Nothing at all when this folder is not an
    /// environment with an Office or its Office cannot be read.
    static func answerOfficeStart(_ configDirectory: String, _ input: String) {
        guard let environments = locateOffice(configDirectory), let folder = officeFolder(environments.here),
              let office = try? OfficeDisk.read(folder, OfficeMoment.now().day).office else {
            return
        }

        let session = ProcessInfo.processInfo.environment[TerminalEvent.sessionVariable]
        write(OfficeBridge.startOutput(office, OfficeBridge.startFrom(environments.here.name, input, session)))
    }

    /// The MCP server with the Office tools: one JSON-RPC message per line, until Claude Code closes
    /// the input. The Office is read again for every call under its lock, because the window and
    /// the sessions of both environments change it too.
    static func serveOffice(_ configDirectory: String) -> Int32 {
        let version = serverVersion()
        let session = OfficeBridge.sessionId(ProcessInfo.processInfo.environment[TerminalEvent.sessionVariable])

        while let line = readLine(strippingNewline: true) {
            let blank = line.allSatisfy { $0.isWhitespace }
            if !blank, let reply = answerOfficeLine(line, version, session, configDirectory) {
                write(reply + "\n")
            }
        }

        return 0
    }

    /// The Office plugin for the environment of this run, the same way as the persona plugin.
    static func buildOfficePlugin() -> Int32 {
        do {
            let folders = AikoFolders.forThisMac()
            guard let bridge = Bundle.main.executablePath else {
                throw Failed("the bridge does not know its own path")
            }

            let build = BridgeWork.officePlugin(
                folders: folders, configDirectory: configDirectory(folders), bridgePath: bridge)
            if !FileManager.default.fileExists(atPath: build.folder) {
                try Disk.writeFolderInOneStep(build.folder, build.files)
            }

            clearOldPluginFolders(build.folder)
            write(build.folder + "\n")
            return 0
        } catch {
            FileHandle.standardError.write(Data("Aiko could not build the Office plugin: \(error)\n".utf8))
            return 1
        }
    }

    /// A change that could not be written is answered as a failed tool call: the model must not
    /// read "done" for a change that is not in the file. Every error of a call ends in a reply, so
    /// the server goes on with the next line.
    private static func answerOfficeLine(
        _ line: String, _ version: String, _ session: String?, _ configDirectory: String
    ) -> String? {
        let now = OfficeMoment.now()
        let empty = OfficeServerInput(
            OfficeBook(.empty, .empty), now, version, "",
            session: session, folder: FileManager.default.currentDirectoryPath)
        if !OfficeServer.readsOffice(line) {
            return OfficeServer.answer(line, empty).line
        }

        guard let environments = locateOffice(configDirectory), officeFolder(environments.here) != nil else {
            return OfficeServer.noOfficeReply(line)
        }

        // The agent of any environment works with the whole Office (D-563): only the environments
        // with an Office folder take part.
        let all = ([environments.here] + environments.others).filter { officeFolder($0) != nil }
        do {
            if OfficeServer.spans(line) {
                let inputs = try all.map { environment -> OfficeServerInput in
                    var input = empty
                    input.environment = environment.name
                    input.book = try OfficeDisk.read(environment.officeFolder!, now.day)
                    input.others = { OfficeDisk.readOthers(all.filter { $0 != environment }, now.day) }
                    return input
                }
                return OfficeServer.answerAcross(line, inputs)
            }

            let decks = try all.map { environment in
                OfficeRouteEnvironment(
                    environment.name, try OfficeDisk.read(environment.officeFolder!, now.day).office.decks.map(\.code))
            }
            let target = OfficeServer.targetOf(line, decks, here: environments.here.name)
            let there = all.first { $0.name == target } ?? environments.here
            var input = empty
            input.environment = there.name
            input.others = { OfficeDisk.readOthers(all.filter { $0 != there }, now.day) }
            return try OfficeDisk.change(there.officeFolder!, now.day) { book, spoiled in
                // A spoiled file reads as an empty Office: the agent must neither read it nor fill it.
                if let spoiled {
                    return (book, OfficeServer.spoiledReply(line, spoiled))
                }

                input.book = book
                let reply = OfficeServer.answer(line, input)
                return (reply.book, reply.line)
            }
        } catch let partly as OfficePartlyWritten {
            return OfficeServer.partlyWrittenReply(line, partly.written, partly.notWritten)
        } catch where isDiskError(error) {
            return OfficeServer.writeFailedReply(line)
        } catch {
            // A failure nobody foresaw: the call fails, and the server goes on with the next line,
            // as AnswerOfficeLineSafely does on Windows. Only the kind of error goes to the log.
            FileHandle.standardError.write(Data("Aiko Office: \(type(of: error))\n".utf8))
            return OfficeServer.failedReply(line)
        }
    }

    /// An error of the disk or of the lock: the change is not in the file.
    private static func isDiskError(_ error: Error) -> Bool {
        if error is Failed || error is CocoaError {
            return true
        }

        let domain = (error as NSError).domain
        return domain == NSPOSIXErrorDomain || domain == NSCocoaErrorDomain
    }

    /// The environment of the Claude Code folder this session runs in, found the same way as the
    /// status line finds it: by CLAUDE_CONFIG_DIR, or ~/.claude without it.
    private static func locateOffice(_ configDirectory: String) -> OfficeEnvironments? {
        OfficeBridge.locate(loadEnvironments(), configDirectory)
    }

    /// The environments Aiko knows: the real file, or the copy AIKO_TRY_ENVIRONMENTS names for a
    /// manual run against a copy of an Office.
    private static func loadEnvironments() -> EnvironmentSettings {
        let tried = ProcessInfo.processInfo.environment[OfficeBridge.environmentsFileVariable] ?? ""
        let path = tried.isEmpty ? AikoFolders.forThisMac().environmentsFile : tried
        return EnvironmentSettings.fromJson(Disk.readIfThere(path))
    }

    /// The Office folder of an environment, when it is there on the disk.
    private static func officeFolder(_ environment: AikoEnvironment?) -> String? {
        var isFolder: ObjCBool = false
        guard let folder = environment?.officeFolder,
              FileManager.default.fileExists(atPath: folder, isDirectory: &isFolder), isFolder.boolValue else {
            return nil
        }

        return folder
    }
}
