import Foundation

/// What is read from folders off the main thread, kept by its key while the window lives. A reading
/// older than freshFor is given once more while a new one is made, so what changes in the folders
/// meanwhile comes in too. The twin of FolderCache.cs.
@MainActor
final class FolderCache<Value: Sendable> {
    private let freshFor: TimeInterval = 30

    private struct Reading {
        var value: Value?
        let made: Date
        var waiting: [@MainActor () -> Void] = []
    }

    private let read: @Sendable (String) -> Value
    private var readings: [String: Reading] = [:]

    init(_ read: @escaping @Sendable (String) -> Value) { self.read = read }

    /// The reading if it is ready, or nil; ready is called on the main thread once it is.
    func get(_ key: String, ready: @escaping @MainActor () -> Void) -> Value? {
        guard let reading = readings[key] else {
            start(key, Reading(made: Date(), waiting: [ready]))
            return nil
        }
        guard let value = reading.value else {
            readings[key]?.waiting.append(ready)
            return nil
        }
        if Date().timeIntervalSince(reading.made) > freshFor { start(key, Reading(value: value, made: Date())) }
        return value
    }

    private func start(_ key: String, _ reading: Reading) {
        readings[key] = reading
        let read = read
        Task.detached(priority: .utility) {
            let value = read(key)
            await MainActor.run {
                let waiting = self.readings[key]?.waiting ?? []
                self.readings[key] = Reading(value: value, made: Date())
                waiting.forEach { $0() }
            }
        }
    }
}
