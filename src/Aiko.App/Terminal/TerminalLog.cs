using Aiko.Core;

namespace Aiko.App;

/// The only place in the terminal that writes to the log of Aiko (D-298).
///
/// A method here takes numbers, yes or no, the name of an environment and an agent of our own catalog,
/// null for a shell. It takes no other text, so a command, a path, an id or a line of the terminal
/// cannot reach the log through it. A test reads this file and the rest of the folder to keep it so.
static class TerminalLog
{
    public static void Started(string environment, AgentDescription? agent, bool resumed) =>
        Log.Write($"terminal: {Name(agent)} started for {environment}{(agent is null ? "" : resumed ? ", a resumed conversation" : ", a new conversation")}");

    public static void StartFailed(string environment, AgentDescription? agent, int error) =>
        Log.Write($"terminal: {Name(agent)} did not start for {environment}, error {error}");

    /// A Ctrl+click on an address or a file in a command line found no program to open it.
    public static void LinkNotOpened() =>
        Log.Write("terminal: a link in the output of a command line did not open");

    /// The icon of the pin on the taskbar could not be changed (D-632).
    public static void PinNotChanged(int error) =>
        Log.Write($"taskbar: the icon of the pin did not change, error 0x{error:x8}");

    public static void Exited(string environment, AgentDescription? agent, int exitCode) =>
        Log.Write($"terminal: {Name(agent)} for {environment} exited with {exitCode}");

    private static string Name(AgentDescription? agent) => agent?.Program ?? "a shell";
}
