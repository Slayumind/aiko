import Foundation

/// What one recording took from the Mac, as one line of the log: the engine, the length of the sound, the
/// wait for the text after the second press, the processor time and the memory. Numbers only: what a
/// person said never goes there (PRIVACY.md). The twin of VoiceMeter.cs.
final class VoiceMeter: @unchecked Sendable {
    private let engine: String
    private let processor = VoiceMeter.processorTime()
    private let memory = VoiceMeter.footprint()
    private let lock = NSLock()
    private var closed: Date?
    private var most: Int64 = 0

    init(_ engine: String) {
        self.engine = engine
    }

    /// The mic is closed: from here the person waits for the text.
    func finishing() {
        lock.withLock { closed = Date() }
    }

    /// Called while the model is loaded: the most memory seen is the one in the line.
    func look() {
        let now = Self.footprint() - memory
        lock.withLock { most = max(most, now) }
    }

    func line(samples: Int) -> String {
        let (wait, most) = lock.withLock { (closed.map { Date().timeIntervalSince($0) } ?? 0, self.most) }
        return String(
            format: "voice input: %@, %.1f s of sound, text %.2f s after the end, processor %.1f s, memory %lld MB",
            engine, Double(samples) / Microphone.rate, wait, Self.processorTime() - processor, most / (1024 * 1024))
    }

    private static func processorTime() -> Double {
        var usage = rusage()
        getrusage(RUSAGE_SELF, &usage)
        func seconds(_ time: timeval) -> Double { Double(time.tv_sec) + Double(time.tv_usec) / 1_000_000 }
        return seconds(usage.ru_utime) + seconds(usage.ru_stime)
    }

    /// The memory Activity Monitor shows for the app.
    private static func footprint() -> Int64 {
        var info = task_vm_info_data_t()
        var count = mach_msg_type_number_t(MemoryLayout<task_vm_info_data_t>.size / MemoryLayout<natural_t>.size)
        let answer = withUnsafeMutablePointer(to: &info) { pointer in
            pointer.withMemoryRebound(to: integer_t.self, capacity: Int(count)) {
                task_info(mach_task_self_, task_flavor_t(TASK_VM_INFO), $0, &count)
            }
        }
        return answer == KERN_SUCCESS ? Int64(info.phys_footprint) : 0
    }
}
