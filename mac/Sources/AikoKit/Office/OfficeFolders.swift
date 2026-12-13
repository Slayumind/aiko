import Foundation

/// The folder of the Office of each environment (D-496). Aiko makes it under the person's home,
/// ~/Aiko/office-<command without "aiko-">, and keeps its path in environments.json, so a later
/// rename of the command never loses the Office. The folder is the first project folder of its
/// environment: sessions started there run in that environment, and it cannot be unbound.
public enum OfficeFolders {
    public static let homeFolderName = "Aiko"

    public static func defaultFolder(
        _ platform: PlatformConventions, _ userProfile: String, _ environment: AikoEnvironment
    ) -> String {
        let command = environment.command
        let name = command.hasPrefix(LaunchCommand.prefix) && command.count > LaunchCommand.prefix.count
            ? String(command.dropFirst(LaunchCommand.prefix.count))
            : command
        return platform.join(userProfile, homeFolderName, "office-" + name)
    }

    /// Puts the Office folder of every environment first in its project folders. With the Office
    /// wanted (D-601), an environment without one gets its default, unless the person turned its
    /// Office off on its page; without the answer yes nobody gets a new one. An environment that
    /// has one keeps it. Changed is false when there was nothing to do.
    public static func ensure(
        _ settings: EnvironmentSettings, _ platform: PlatformConventions, _ userProfile: String
    ) -> (settings: EnvironmentSettings, changed: Bool) {
        var changed = false
        let wanted = settings.officeWanted == true
        let environments = settings.environments.map { environment in
            let given = wanted && environment.officeParked == nil ? defaultFolder(platform, userProfile, environment) : nil
            guard let folder = environment.officeFolder ?? given else {
                return environment
            }

            var fixedUp = environment
            fixedUp.officeFolder = folder
            fixedUp.projectFolders = [folder] + environment.projectFolders.filter { !RealClaude.sameFolder($0, folder) }
            if environment.officeFolder == nil || environment.projectFolders != fixedUp.projectFolders {
                changed = true
                return fixedUp
            }

            return environment
        }

        guard changed else {
            return (settings, false)
        }

        var copy = settings
        copy.environments = environments
        return (copy, true)
    }

    /// Whether this folder is the Office of some environment: such a folder cannot be unbound or
    /// bound to another environment.
    public static func isOffice(_ settings: EnvironmentSettings, _ folder: String) -> Bool {
        settings.environments.contains { environment in
            environment.officeFolder.map { RealClaude.sameFolder($0, folder) } ?? false
        }
    }

    /// The other environments with an Office of their own: every one but here, and not one that
    /// shares the Office folder of here. The window and the agent tools count "both environments"
    /// (D-491) from this one list.
    public static func others(_ settings: EnvironmentSettings, _ here: AikoEnvironment) -> [AikoEnvironment] {
        settings.environments.filter { environment in
            guard environment.name != here.name, let folder = environment.officeFolder else {
                return false
            }

            return !(here.officeFolder.map { RealClaude.sameFolder(folder, $0) } ?? false)
        }
    }

    public static func officePath(_ platform: PlatformConventions, _ folder: String) -> String {
        platform.join(folder, OfficeFile.officeName)
    }

    public static func archivePath(_ platform: PlatformConventions, _ folder: String) -> String {
        platform.join(folder, OfficeFile.archiveName)
    }

    public static func backupsPath(_ platform: PlatformConventions, _ folder: String) -> String {
        platform.join(folder, OfficeFile.backupsName)
    }
}
