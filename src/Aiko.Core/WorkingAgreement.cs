namespace Aiko.Core;

/// How the person works with agents: language, plain text, actions outside the machine, where the
/// plan lives, the work cycle. A SessionStart hook of the persona plugin gives it to the model, so
/// it comes and goes with the persona switch, like the memory (D-285).
///
/// It is not a part of the memory, so it has its own argument and its own job of the bridge.
/// The text lives in WorkingAgreement.md beside this file and is built into the core. The Mac has
/// a copy of the same file; a test keeps the two the same.
public static class WorkingAgreement
{
    /// "Aiko.Bridge.exe agreement".
    public const string Argument = "agreement";

    public static string Text { get; } = ReadText();

    /// Whether the command asks for the agreement. Words after it are ignored, as for "hook".
    public static bool IsRequest(IReadOnlyList<string> args) => args.Count >= 1 && args[0] == Argument;

    /// additionalContext goes to the model; the person does not see it.
    public static string HookOutput() => MemoryBridge.HookOutput("SessionStart", Text);

    private static string ReadText()
    {
        using var stream = typeof(WorkingAgreement).Assembly.GetManifestResourceStream("working-agreement.md")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n").TrimEnd('\n');
    }
}
