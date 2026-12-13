import Foundation

/// Says when a JSON file right in a folder was written or removed, by Aiko or by an agent. The twin
/// of JsonFolderWatcher.cs. FSEvents, not a folder descriptor: a writer that changes a file in place
/// leaves the folder itself untouched (SnapshotWatch says the same). No timers: between changes
/// Aiko sleeps (D-161).
@MainActor
final class JsonFolderWatch {
    private let folder: String
    private let changed: () -> Void
    /// Not isolated so that deinit can reach it; it is only set and used on the main queue.
    private nonisolated(unsafe) var stream: FSEventStreamRef?

    /// The folder with its links followed, as FSEvents names it: /var is /private/var on a Mac.
    private var real = ""

    init(folder: String, changed: @escaping () -> Void) {
        self.folder = folder
        self.changed = changed
    }

    func start() {
        guard stream == nil else { return }
        try? FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        real = (folder as NSString).resolvingSymlinksInPath

        var context = FSEventStreamContext(
            version: 0, info: Unmanaged.passUnretained(self).toOpaque(), retain: nil, release: nil, copyDescription: nil)
        let callback: FSEventStreamCallback = { _, info, count, paths, _, _ in
            guard let info else { return }
            let names = (Unmanaged<CFArray>.fromOpaque(paths).takeUnretainedValue() as? [String]) ?? []
            let watch = Unmanaged<JsonFolderWatch>.fromOpaque(info).takeUnretainedValue()
            MainActor.assumeIsolated {
                watch.heard(names.prefix(count))
            }
        }

        guard let made = FSEventStreamCreate(
            nil, callback, &context, [folder] as CFArray, FSEventStreamEventId(kFSEventStreamEventIdSinceNow), 0.05,
            UInt32(kFSEventStreamCreateFlagFileEvents | kFSEventStreamCreateFlagNoDefer | kFSEventStreamCreateFlagUseCFTypes))
        else {
            Log.write("office: could not watch the folder")
            return
        }

        FSEventStreamSetDispatchQueue(made, .main)
        FSEventStreamStart(made)
        stream = made
    }

    /// A guard: an owner that forgot stop() must not leave a stream that calls into freed memory.
    deinit {
        guard let stream else { return }
        FSEventStreamStop(stream)
        FSEventStreamInvalidate(stream)
        FSEventStreamRelease(stream)
    }

    func stop() {
        guard let stream else { return }
        FSEventStreamStop(stream)
        FSEventStreamInvalidate(stream)
        FSEventStreamRelease(stream)
        self.stream = nil
    }

    /// The lock file and the temporary file of a write say nothing; the JSON file moved in does.
    private func heard<Paths: Sequence<String>>(_ paths: Paths) {
        let matters = paths.contains { path in
            let file = (path as NSString).resolvingSymlinksInPath
            return file.hasSuffix(".json") && (file as NSString).deletingLastPathComponent == real
        }
        if matters {
            changed()
        }
    }
}
