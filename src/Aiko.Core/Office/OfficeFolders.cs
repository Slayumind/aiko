namespace Aiko.Core.Office;

/// The folder of the Office of each environment (D-496). Aiko makes it under the person's home,
/// ~/Aiko/office-<command without "aiko-">, and keeps its path in environments.json, so a later rename of the
/// command never loses the Office. The folder is the first project folder of its environment:
/// sessions started there run in that environment, and it cannot be unbound.
public static class OfficeFolders
{
    public const string HomeFolderName = "Aiko";

    public static string Default(PlatformConventions platform, string userProfile, AikoEnvironment environment)
    {
        var command = environment.Command;
        var name = command.StartsWith(LaunchCommand.Prefix, StringComparison.Ordinal) && command.Length > LaunchCommand.Prefix.Length
            ? command[LaunchCommand.Prefix.Length..]
            : command;
        return platform.Join(userProfile, HomeFolderName, "office-" + name);
    }

    /// Puts the Office folder of every environment first in its project folders. With the Office
    /// wanted (D-601), an environment without one gets its default, unless the person turned its
    /// Office off on its page; without the answer yes nobody gets a new one. An environment that
    /// has one keeps it. Changed is false when there was nothing to do.
    public static (EnvironmentSettings Settings, bool Changed) Ensure(EnvironmentSettings settings, PlatformConventions platform, string userProfile)
    {
        var changed = false;
        var wanted = settings.OfficeWanted == true;
        var environments = settings.Environments.Select(environment =>
        {
            if ((environment.OfficeFolder ?? (wanted && environment.OfficeParked is null ? Default(platform, userProfile, environment) : null)) is not { } folder)
            {
                return environment;
            }

            var others = environment.ProjectFolders.Where(f => !RealClaude.SameFolder(f, folder)).ToList();
            var fixedUp = environment with { OfficeFolder = folder, ProjectFolders = [folder, .. others] };
            if (environment.OfficeFolder is null || !environment.ProjectFolders.SequenceEqual(fixedUp.ProjectFolders))
            {
                changed = true;
                return fixedUp;
            }

            return environment;
        }).ToList();

        return (changed ? settings with { Environments = environments } : settings, changed);
    }

    /// Whether this folder is the Office of some environment: such a folder cannot be unbound or
    /// bound to another environment.
    public static bool IsOffice(EnvironmentSettings settings, string folder) =>
        settings.Environments.Any(e => e.OfficeFolder is { } office && RealClaude.SameFolder(office, folder));

    /// The other environments with an Office of their own: every one but here, and not one that
    /// shares the Office folder of here. The window and the agent tools count "both environments"
    /// (D-491) from this one list.
    public static IReadOnlyList<AikoEnvironment> Others(EnvironmentSettings settings, AikoEnvironment here) =>
        settings.Environments
            .Where(e => e.Name != here.Name && e.OfficeFolder is { } folder
                && !(here.OfficeFolder is { } own && RealClaude.SameFolder(folder, own)))
            .ToList();

    public static string OfficePath(PlatformConventions platform, string folder) => platform.Join(folder, OfficeFile.OfficeName);

    public static string ArchivePath(PlatformConventions platform, string folder) => platform.Join(folder, OfficeFile.ArchiveName);

    public static string BackupsPath(PlatformConventions platform, string folder) => platform.Join(folder, OfficeFile.BackupsName);
}
