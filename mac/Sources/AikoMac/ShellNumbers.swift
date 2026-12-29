import AikoKit
import Foundation

/// The numbers the shell shows, read from where they are kept: the snapshot files the bridge writes
/// and the settings. The rules for what a number means are in AikoKit; this class only brings the
/// sources together. The twin of ShellNumbers.cs.
@MainActor
final class ShellNumbers {
    /// The snapshot files, once the shell has started the watch.
    var watch: SnapshotWatch?

    /// The reader of the limits of the agents beside Claude Code, once the shell has made it.
    var agents: AgentLimitsWatch?

    /// Plan and sign-in per environment. Read when the card opens, not on every new number:
    /// .claude.json can be large, and neither the plan nor the sign-in changes between two answers.
    private var accounts: [String: CardAccount] = [:]

    /// Environments where Aiko's line is not in the Claude Code settings, so no numbers can ever
    /// arrive. Worked out when the settings change rather than every time the card is drawn.
    private var noAccess: Set<String> = []

    /// What every environment last reported, in the order the settings hold them.
    func snapshots() -> [LimitSnapshot] {
        EnvironmentSnapshots.combine(Store.environments(), watch?.byFile ?? [:])
    }

    /// The latest limits of one environment. Nil when nothing was reported for it yet.
    func snapshot(for environment: String) -> LimitSnapshot? {
        snapshots().first { $0.environment == environment }
    }

    /// Every environment with the limits of all its agents, in the order the settings hold them.
    func limits() -> [(name: String, agents: [AgentLimit])] {
        Store.environments().environments.map { environment in
            let claude = snapshot(for: environment.name)
            return (environment.name, agents?.all(environment, claude) ?? [AgentLimit(AgentCatalog.claudeId, claude ?? .noData(environment.name))])
        }
    }

    /// What the tooltip says: each environment by one of its agents (LimitBadge.told), the one on its button
    /// in the window while somebody works there. An environment with nothing reported yet says so in words.
    func cards() -> [CardState] {
        let now = Date()
        // TODO: direct mode has no poller on macOS yet, so the status line is the only source of Claude Code.
        return limits().map { one in
            let card = CardState.from((LimitBadge.told(one.agents, now) ?? one.agents[0]).snapshot, now)
            return CardState(
                environment: one.name, freshness: card.freshness, updatedAt: card.updatedAt, rows: card.rows, workingUntil: card.workingUntil)
        }
    }

    /// The card for all the environments, with what the card alone needs: the plan and whether
    /// Aiko's line is in the settings.
    func card() -> CardModel {
        CardModel.from(cards(), Date(), noAccess: noAccess, accounts: accounts)
    }

    func readAccounts() {
        accounts = Store.accounts(Store.environments())
    }

    func noteWhereWeHaveNoAccess() {
        let patch = SettingsJsonPatch(.macOS)
        var missing: Set<String> = []

        for environment in Store.environments().environments where !environment.directMode {
            for folder in environment.configDirectories {
                let path = ClaudeSettingsEditor.pathIn(folder)
                let text = (try? String(contentsOfFile: path, encoding: .utf8)) ?? ""
                if !patch.hasOurLine(text) {
                    missing.insert(environment.name)
                }
            }
        }

        noAccess = missing
    }
}
