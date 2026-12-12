import Foundation

/// The person's yes to the Office (D-601): the step «Офис» of the checklist answers for every
/// environment at once, and the page of an environment turns its own Office off and on again. An
/// environment without an Office folder has no Office plugin, no permission for its tools and no
/// Office in the window (PluginPlan): the folder is the switch. Folders on disk are never deleted
/// here. Rows: spec/cases/office-consent. The twin of OfficeConsent.cs.
public enum OfficeConsent {
    /// The answer of the checklist. Yes gives every environment its Office, except one turned off
    /// on its page; «not now» takes the Office of every environment away. The folders stay on disk,
    /// and a later yes finds each one at its default place again.
    public static func answer(
        _ settings: EnvironmentSettings, _ wanted: Bool, _ platform: PlatformConventions, _ userProfile: String
    ) -> EnvironmentSettings {
        var answered = settings
        answered.officeWanted = wanted
        if wanted {
            return OfficeFolders.ensure(answered, platform, userProfile).settings
        }

        answered.environments = settings.environments.map(forgotten)
        return answered
    }

    /// The switch on the page of an environment. On brings back the parked folder, or the default
    /// one; it also counts as the yes of the checklist, which was asked for both environments.
    public static func turn(
        _ settings: EnvironmentSettings, _ environment: String, _ on: Bool, _ platform: PlatformConventions, _ userProfile: String
    ) -> EnvironmentSettings {
        var turned = settings
        turned.environments = settings.environments.map { found in
            guard found.name == environment else { return found }
            guard on else { return off(found) }
            var copy = found
            copy.officeFolder = found.officeFolder ?? found.officeParked ?? OfficeFolders.defaultFolder(platform, userProfile, found)
            copy.officeParked = nil
            return copy
        }
        turned.officeWanted = on ? true : settings.officeWanted
        return OfficeFolders.ensure(turned, platform, userProfile).settings
    }

    /// For a file written before the question existed (schema 4), where every environment got its
    /// Office without being asked: an Office that holds decks or cards is a yes already; otherwise
    /// the Offices go and the question stays open, so the checklist asks it once. A file with an
    /// answer is left as it is. Changed is false when nothing changed.
    public static func migrate(
        _ settings: EnvironmentSettings, holdsWork: (String) -> Bool
    ) -> (settings: EnvironmentSettings, changed: Bool) {
        let folders = settings.environments.compactMap(\.officeFolder)
        if settings.officeWanted != nil || folders.isEmpty {
            return (settings, false)
        }

        var migrated = settings
        if folders.contains(where: holdsWork) {
            migrated.officeWanted = true
        } else {
            migrated.environments = settings.environments.map(forgotten)
        }

        return (migrated, true)
    }

    /// Whether the checklist opens on the step «Офис» at start: once, while the question is open.
    public static func opensOnStart(_ settings: EnvironmentSettings) -> Bool {
        settings.hasEnvironments && settings.officeWanted == nil
    }

    /// Whether the Office of an environment is on.
    public static func isOn(_ environment: AikoEnvironment) -> Bool {
        environment.officeFolder != nil
    }

    /// The Office of an environment off: its folder parked and out of the project folders.
    private static func off(_ environment: AikoEnvironment) -> AikoEnvironment {
        guard let folder = environment.officeFolder else {
            return environment
        }

        var copy = environment
        copy.officeFolder = nil
        copy.officeParked = folder
        copy.projectFolders = environment.projectFolders.filter { !RealClaude.sameFolder($0, folder) }
        return copy
    }

    /// Off with nothing parked: an Office nobody turned off on its page.
    private static func forgotten(_ environment: AikoEnvironment) -> AikoEnvironment {
        var copy = off(environment)
        copy.officeParked = nil
        return copy
    }
}
