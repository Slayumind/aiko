import Foundation

/// Tells the agent that a message was dictated. The twin of DictatedMark.cs. A recogniser mishears
/// names and terms, and an agent that does not know it reads the wrong word as the wish of the person.
///
/// The window writes the mark when it sends dictated words: only the time, never the words. The hook
/// of the next message takes it away and gives the model one line of context. The file is named by
/// TerminalEvent.fileName. Rows: spec/cases/dictated-mark.
public enum DictatedMark {
    /// A busy agent takes the next message late. A mark older than this belongs to a message that
    /// never reached the hook.
    public static let kept: TimeInterval = 30 * 60

    public static let context =
        "Aiko voice: this message, or a part of it, was dictated and turned into text by a recogniser. "
        + "Words may be misheard, most often names, terms, commands and file names. Read them by their meaning and by the work at hand. "
        + "When a piece makes no sense and a wrong guess would change what you do, ask before you act and quote that piece word for word. "
        + "When the meaning is clear, just do the work and say nothing about the dictation."

    public static func toJson(_ now: Date) -> String { "{\"at\":\(milliseconds(now))}\n" }

    /// The line for the model, or nil when there is no mark or it is not of this message.
    public static func said(_ json: String?, _ now: Date) -> String? {
        guard let json, let at = JsonNode.parse(json)?["at"]?.int64Value else { return nil }
        let age = milliseconds(now) - at
        return age >= 0 && age <= Int64(kept * 1000) ? context : nil
    }

    private static func milliseconds(_ time: Date) -> Int64 { Int64((time.timeIntervalSince1970 * 1000).rounded()) }
}
