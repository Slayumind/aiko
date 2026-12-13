using System.Runtime.CompilerServices;

namespace Aiko.Checks.Bridge;

/// Moves the folders of Aiko into the home of the check before the first line of the bridge runs.
static class CheckFolders
{
    /// The home of the check; the same name is in CheckBridge of Aiko.Checks.
    private const string Variable = "CHECK_HOME_OF_AIKO";

    /// Without a home this bridge stops: it must never write into the real folders.
    [ModuleInitializer]
    internal static void Move()
    {
        if (Environment.GetEnvironmentVariable(Variable) is not { Length: > 0 } home)
        {
            Console.Error.WriteLine($"{Variable} is not set: this bridge works only for a check.");
            Environment.Exit(2);
            return;
        }

        ThisComputer.MoveFolders(home);
    }
}
