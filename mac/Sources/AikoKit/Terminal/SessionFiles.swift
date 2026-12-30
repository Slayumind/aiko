/// The files each session read or changed since Aiko started, from the events of its hook. Voice
/// input tells their names to the recogniser (VoiceHint). Kept in memory only. The twin of
/// SessionFiles.cs.
public struct SessionFiles: Sendable {
    /// The hint holds about twenty names; the older ones would never reach it.
    private static let kept = 60

    private var touches: [String: [FileTouch]] = [:]

    public init() {}

    public mutating func add(_ session: String, _ happened: TerminalEvent) {
        guard let touch = FileTouch.from(happened) else { return }
        touches[session, default: []].append(touch)
        if touches[session, default: []].count > Self.kept {
            touches[session]?.removeFirst()
        }
    }

    /// The newest first, each once.
    public func of(_ session: String) -> [String] { VoiceHint.files(touches[session] ?? []) }

    public mutating func forget(_ session: String) { touches[session] = nil }
}
