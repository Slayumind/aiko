import AikoKit
import AppKit

/// --try-spend: the spend scan on made-up journals in the temporary folder (D-556): a session and a
/// subagent, read twice and then with a line more. No file of a real environment is opened.
@MainActor
enum SpendCheck {
    static func run() {
        let root = (NSTemporaryDirectory() as NSString).appendingPathComponent("aiko-try-spend")
        let office = root + "/office"
        let sessions = root + "/claude/projects/app"
        let agents = sessions + "/s1/subagents"
        let manager = FileManager.default
        try? manager.removeItem(atPath: root)
        for folder in [office, agents] {
            try? manager.createDirectory(atPath: folder, withIntermediateDirectories: true)
        }
        try? line("m1", tokens: 10).write(toFile: sessions + "/s1.jsonl", atomically: true, encoding: .utf8)
        try? line("m2", tokens: 7).write(toFile: agents + "/a1.jsonl", atomically: true, encoding: .utf8)
        try? #"{"agentType":"Explore"}"#.write(toFile: agents + "/a1.meta.json", atomically: true, encoding: .utf8)

        var environment = AikoEnvironment("Trial", [root + "/claude"])
        environment.officeFolder = office
        let settings = EnvironmentSettings([environment])
        Task { @MainActor in
            await scan(settings)
            check("a session and a subagent are counted", total(environment) == 17, "\(total(environment))")
            let counts = SpendScan.load([environment], OfficeStore.today)
            check("the subagent has its type", counts.contains { $0.agent == "Explore" && $0.input == 7 })

            await scan(settings)
            check("a second run adds nothing twice", total(environment) == 17, "\(total(environment))")

            if let file = FileHandle(forWritingAtPath: sessions + "/s1.jsonl") {
                _ = try? file.seekToEnd()
                try? file.write(contentsOf: Data((line("m3", tokens: 5) + #"{"type":"assistant","#).utf8))
                try? file.close()
            }
            await scan(settings)
            check("a new line is added, a half-written one waits", total(environment) == 22, "\(total(environment))")
            try? manager.removeItem(atPath: root)
            NSApp.terminate(nil)
        }
    }

    private static func scan(_ settings: EnvironmentSettings) async {
        await withCheckedContinuation { done in
            SpendScan.run(settings) { done.resume() }
        }
    }

    private static func total(_ environment: AikoEnvironment) -> Int64 {
        SpendScan.load([environment], OfficeStore.today).map(\.input).reduce(0, +)
    }

    private static func line(_ message: String, tokens: Int) -> String {
        let now = ISO8601DateFormatter().string(from: Date())
        return #"{"type":"assistant","timestamp":"\#(now)","cwd":"/work/app","sessionId":"s1","message":{"id":"\#(message)","#
            + #""model":"claude-opus-5-5","usage":{"input_tokens":\#(tokens),"output_tokens":0}}}"# + "\n"
    }

    private static func check(_ what: String, _ ok: Bool, _ seen: String = "") {
        Log.write("self test: spend \(ok ? "ok" : "FAIL") \(what)\(ok || seen.isEmpty ? "" : " [\(seen)]")")
    }
}
