import Foundation

/// The cards of one wave of a release, or the cards without a wave (wave is nil).
public struct WaveGroup: Sendable, Equatable {
    public let wave: ReleaseWave?
    public let cards: [OfficeCard]
}

/// The waves of a release (D-592): the parts of it that go to production one by one. The owner
/// makes, renames and deletes a wave; the agent lays the cards of the release into waves and marks a
/// wave live after its own check. A deleted wave leaves its cards in the release without a wave.
/// Rows: spec/cases/office-waves. The twin of OfficeWaves.cs.
public enum OfficeWaves {
    public static func add(_ office: OfficeData, _ release: Int, _ name: String, _ actor: OfficeActor) -> OfficeResult {
        if name.isBlankText {
            return .refused(office, .emptyTitle)
        }

        return change(office, release, actor, ownerOnly: true) { found in
            let id = (found.waves.map(\.id).max() ?? 0) + 1
            return found.with { $0.waves.append(ReleaseWave(id: id, name: name.trimmedText)) }
        }
    }

    public static func rename(_ office: OfficeData, _ release: Int, _ wave: Int, _ name: String, _ actor: OfficeActor) -> OfficeResult {
        if name.isBlankText {
            return .refused(office, .emptyTitle)
        }

        return changeWave(office, release, wave, actor, ownerOnly: true) { $0.name = name.trimmedText }
    }

    /// The wave goes; its cards stay in the release without a wave.
    public static func delete(_ office: OfficeData, _ release: Int, _ wave: Int, _ actor: OfficeActor) -> OfficeResult {
        let result = change(office, release, actor, ownerOnly: true) { found in
            found.waves.contains { $0.id == wave } ? found.with { $0.waves.removeAll { $0.id == wave } } : nil
        }
        guard result.done else { return result }
        return result.with {
            $0.office.cards = result.office.cards.map { card in
                card.release == release && card.wave == wave ? card.with { $0.wave = nil } : card
            }
        }
    }

    /// Live, or in progress again: the agent marks it after its own check, as it ticks a criterion.
    public static func setLive(
        _ office: OfficeData, _ release: Int, _ wave: Int, _ live: Bool, _ now: OfficeMoment, _ actor: OfficeActor
    ) -> OfficeResult {
        changeWave(office, release, wave, actor, ownerOnly: false) { $0.liveAt = live ? $0.liveAt ?? now : nil }
    }

    /// A card of the release goes into one of its waves, or out of its wave with nil. A card of
    /// another release, or of none, takes no wave of this one.
    public static func put(_ office: OfficeData, _ card: Int, _ wave: Int?) -> OfficeResult {
        guard let found = office.findCard(card) else {
            return .refused(office, .notFound)
        }

        guard let owner = found.release.flatMap(office.findRelease) else {
            return .refused(office, .otherDeck)
        }

        if let wave, !owner.waves.contains(where: { $0.id == wave }) {
            return .refused(office, .notFound)
        }

        return OfficeCards.replace(office, found.with { $0.wave = wave })
    }

    /// The cards of a release by its waves in their order, then the cards without a wave.
    public static func groups(_ office: OfficeData, _ release: Int) -> [WaveGroup] {
        let cards = office.cards.filter { $0.release == release }
        let waves = office.findRelease(release)?.waves ?? []
        let groups = waves.map { wave in WaveGroup(wave: wave, cards: cards.filter { $0.wave == wave.id }) }
        let loose = cards.filter { card in !waves.contains { $0.id == card.wave } }
        return loose.isEmpty ? groups : groups + [WaveGroup(wave: nil, cards: loose)]
    }

    private static func changeWave(
        _ office: OfficeData, _ release: Int, _ wave: Int, _ actor: OfficeActor, ownerOnly: Bool,
        _ change: (inout ReleaseWave) -> Void
    ) -> OfficeResult {
        self.change(office, release, actor, ownerOnly: ownerOnly) { found in
            guard found.waves.contains(where: { $0.id == wave }) else { return nil }
            return found.with { $0.waves = found.waves.map { $0.id == wave ? $0.with(change) : $0 } }
        }
    }

    /// change gives nil when the wave is not there.
    private static func change(
        _ office: OfficeData, _ number: Int, _ actor: OfficeActor, ownerOnly: Bool,
        _ change: (OfficeRelease) -> OfficeRelease?
    ) -> OfficeResult {
        if ownerOnly && actor == .agent {
            return .refused(office, .ownerOnly)
        }

        guard let release = office.findRelease(number) else {
            return .refused(office, .notFound)
        }

        if release.shipped {
            return .refused(office, .shipped)
        }

        guard let changed = change(release) else {
            return .refused(office, .notFound)
        }

        return OfficeResult(office.with { $0.releases = office.releases.map { $0.number == number ? changed : $0 } }, number: number)
    }
}
