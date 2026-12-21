import Foundation

/// How the person works with agents: language, plain text, actions outside the machine, where the
/// plan lives, the work cycle. A SessionStart hook of the rules plugin gives it to the model in every
/// environment, with the persona or without it (D-606). The twin of WorkingAgreement.cs.
///
/// It is not a part of the memory, so it has its own argument and its own job of the bridge.
/// WorkingAgreement.md beside this file is a resource of AikoKit and a copy of
/// src/Aiko.Core/WorkingAgreement.md, which Windows builds in: SwiftPM cannot take files from
/// outside the package. WorkingAgreementTests fails when the two copies differ.
public enum WorkingAgreement {
    /// "Aiko.Bridge agreement".
    public static let argument = "agreement"

    static let resource = "WorkingAgreement"

    /// The text, with "\n" line ends. Empty only when the resource is missing from the build.
    public static let text: String = {
        guard let url = resourceURL(), let text = try? String(contentsOf: url, encoding: .utf8) else {
            return ""
        }

        var trimmed = text.replacingOccurrences(of: "\r\n", with: "\n")
        while trimmed.hasSuffix("\n") {
            trimmed.removeLast()
        }

        return trimmed
    }()

    /// Whether the command asks for the agreement. Words after it are ignored, as for "hook".
    public static func isRequest(_ args: [String]) -> Bool {
        args.first == argument
    }

    /// The file in Contents/Resources of the app, where Scripts/make-app.sh puts it, as for the
    /// office skill (OfficePlugin.skillFolder). Bundle.module is the way for a build of SwiftPM.
    private static func resourceURL() -> URL? {
        if let app = Bundle.main.resourceURL?.appendingPathComponent(resource + ".md"),
           FileManager.default.fileExists(atPath: app.path) {
            return app
        }

        return Bundle.module.url(forResource: resource, withExtension: "md")
    }
}
