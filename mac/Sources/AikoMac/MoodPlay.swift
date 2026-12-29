import AikoKit
import AppKit

/// The face Aiko has now: the one at rest, which follows the limits (D-673), and for two seconds after an
/// event the one of the event (D-199, D-211). Which face and for how long is decided in AikoKit's
/// TrayMood; this only listens and keeps two short timers: one runs while the face of an event stays, the
/// other only while a limit that is shown somewhere is still to turn over.
///
/// The twin of Tray/TrayMoodPlayer.cs. With the persona off everywhere no session is watched, and she is
/// calm.
@MainActor
final class MoodPlay {
    private var activity: ActivityWatch?
    private var timer: Timer?
    private var look: Timer?

    /// The names of the environments whose sessions may bring a face, and the snapshot names of
    /// their folders. Kept lower cased, the way the Windows set ignores case.
    private var talking: Set<String> = []
    private var limits: [(name: String, agents: [AgentLimit])] = []
    private var room: Int?
    private var atRest = AikoFace.fresh
    private var showing: FaceMoment?

    /// The face to draw changed.
    var faceChanged: ((AikoFace) -> Void)?

    /// The limits are to be shown again with no new number to say so: one may have turned over, or a session
    /// of Claude Code outside the window came or went.
    var limitsDue: (() -> Void)?

    /// Whether Claude Code works in this environment outside the window of Aiko (D-675).
    func worksOutside(_ environment: AikoEnvironment) -> Bool {
        activity?.anyOutside(Self.names(environment)) ?? false
    }

    /// The names of an environment in the files of its sessions, lower cased.
    private static func names(_ environment: AikoEnvironment) -> Set<String> {
        Set((environment.configDirectories.map(SnapshotName.forConfigDirectory) + [environment.name]).map { $0.lowercased() })
    }

    private var face: AikoFace { showing?.face ?? atRest }

    /// Called at startup and after every settings change.
    func follow(_ environments: EnvironmentSettings) {
        talking = Set(environments.environments.filter(\.persona).flatMap(Self.names))

        if TrayMood.hasFace(environments), activity == nil {
            let watch = ActivityWatch(folder: Store.folders.activityFolder)
            watch.changed = { [weak self] before, after in self?.onActivity(before, after) }
            watch.outsideEnded = { [weak self] in self?.limitsDue?() }
            activity = watch
        } else if !TrayMood.hasFace(environments), activity != nil {
            activity?.stop()
            activity = nil
            room = nil
            endMoment()
        }

        rest()
    }

    /// Called with the limits of the agents of every environment, whenever a number changes. A limit brings
    /// a face of its own only when no environment where she talks has an agent with room left.
    func onLimits(_ environments: [(name: String, agents: [AgentLimit])]) {
        limits = environments
        rest()
        guard activity != nil else { return }

        let now = Date()
        let rooms = environments.filter { talking.contains($0.name.lowercased()) }.map { LimitBadge.room($0.agents, now) }
        let before = room
        room = TrayMood.room(rooms)
        if let face = TrayMood.forLimit(before, room) {
            // Rested again is how she is now: another limit may still keep her tired.
            show(face == .fresh ? atRest : face)
        }
    }

    func stop() {
        timer?.invalidate()
        look?.invalidate()
        activity?.stop()
        activity = nil
        faceChanged = nil
        limitsDue = nil
    }

    /// The face at rest, by the limits known last.
    private func rest() {
        let now = Date()
        tell {
            atRest = TrayMood.rest(
                limits.map { LimitBadge.nearest($0.agents, now)?.percent },
                limits.map { LimitBadge.room($0.agents, now) },
                persona: activity != nil)
        }

        look?.invalidate()
        look = nil
        let reset = limits.flatMap(\.agents).compactMap { $0.snapshot.nextReset(now) }.min()
        if let wait = TrayMood.lookAgainIn(reset, now) {
            look = Timer.scheduledTimer(withTimeInterval: wait, repeats: false) { _ in
                MainActor.assumeIsolated { self.limitsDue?() }
            }
        }
    }

    private func onActivity(_ before: ActivityRecord?, _ after: ActivityRecord) {
        if talking.contains(after.environment.lowercased()), let face = TrayMood.forActivity(before, after, Date()) {
            show(face)
        }
        if after.outside, before?.outside != true {
            limitsDue?()
        }
    }

    private func show(_ face: AikoFace) {
        let next = TrayMood.next(showing, face, Date())
        guard next != showing else { return }

        // Started again, so a new face gets its full two seconds. The face needs a moment to
        // arrive, and the two seconds count from when it is there.
        timer?.invalidate()
        timer = Timer.scheduledTimer(
            withTimeInterval: TrayMood.showFor + Motion.screen, repeats: false
        ) { _ in
            MainActor.assumeIsolated { self.endMoment() }
        }
        tell { showing = next }
    }

    private func endMoment() {
        timer?.invalidate()
        timer = nil
        tell { showing = nil }
    }

    private func tell(_ change: () -> Void) {
        let before = face
        change()
        if face != before {
            Log.write("face: \(face)\(showing == nil ? ", at rest" : "")")
            faceChanged?(face)
        }
    }
}
