namespace Aiko.Core.Office;

/// The person's yes to the Office (D-601): the step «Офис» of the checklist answers for every
/// environment at once, and the page of an environment turns its own Office off and on again. An
/// environment without an Office folder has no Office plugin, no permission for its tools and no
/// Office in the window (PluginPlan, PluginSync): the folder is the switch. Folders on disk are
/// never deleted here. Rows: spec/cases/office-consent.
public static class OfficeConsent
{
    /// The answer of the checklist. Yes gives every environment its Office, except one turned off
    /// on its page; «not now» takes the Office of every environment away, its folder kept as
    /// parked, so a later yes finds it again.
    public static EnvironmentSettings Answer(EnvironmentSettings settings, bool wanted, PlatformConventions platform, string userProfile)
    {
        if (wanted)
        {
            return OfficeFolders.Ensure(settings with { OfficeWanted = true }, platform, userProfile).Settings;
        }

        return settings with
        {
            OfficeWanted = false,
            Environments = [.. settings.Environments.Select(e => Off(e) with { OfficeParked = null })],
        };
    }

    /// The switch on the page of an environment. On brings back the parked folder, or the default
    /// one; it also counts as the yes of the checklist, which was asked for both environments.
    public static EnvironmentSettings Turn(EnvironmentSettings settings, string environment, bool on, PlatformConventions platform, string userProfile)
    {
        var environments = settings.Environments
            .Select(e => e.Name != environment ? e
                : on ? e with { OfficeFolder = e.OfficeFolder ?? e.OfficeParked ?? OfficeFolders.Default(platform, userProfile, e), OfficeParked = null }
                : Off(e))
            .ToList();
        var turned = settings with { Environments = environments, OfficeWanted = on ? true : settings.OfficeWanted };
        return OfficeFolders.Ensure(turned, platform, userProfile).Settings;
    }

    /// For a file written before the question existed (schema 4), where every environment got its
    /// Office without being asked: an Office that holds decks or cards is a yes already; otherwise
    /// the Offices go and the question stays open, so the checklist asks it once. A file with an
    /// answer is left as it is. Changed is false when nothing changed.
    public static (EnvironmentSettings Settings, bool Changed) Migrate(EnvironmentSettings settings, Func<string, bool> holdsWork)
    {
        if (settings.OfficeWanted is not null || !settings.Environments.Any(e => e.OfficeFolder is not null))
        {
            return (settings, false);
        }

        if (settings.Environments.Any(e => e.OfficeFolder is { } folder && holdsWork(folder)))
        {
            return (settings with { OfficeWanted = true }, true);
        }

        return (settings with { Environments = [.. settings.Environments.Select(e => Off(e) with { OfficeParked = null })] }, true);
    }

    /// Whether the checklist opens on the step «Офис» at start: once, while the question is open.
    public static bool OpensOnStart(EnvironmentSettings settings) =>
        settings.HasEnvironments && settings.OfficeWanted is null;

    /// Whether the Office of an environment is on.
    public static bool IsOn(AikoEnvironment environment) => environment.OfficeFolder is not null;

    /// The Office of an environment off: its folder parked and out of the project folders.
    private static AikoEnvironment Off(AikoEnvironment environment) => environment.OfficeFolder is not { } folder
        ? environment
        : environment with
        {
            OfficeFolder = null,
            OfficeParked = folder,
            ProjectFolders = [.. environment.ProjectFolders.Where(f => !RealClaude.SameFolder(f, folder))],
        };
}
