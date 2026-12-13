namespace Aiko.Core.Office;

/// The waves of a release (D-592): the parts of it that go to production one by one. The owner
/// makes, renames and deletes a wave; the agent lays the cards of the release into waves and marks a
/// wave live after its own check. A deleted wave leaves its cards in the release without a wave.
/// Rows: spec/cases/office-waves.
public static class OfficeWaves
{
    public static OfficeResult Add(OfficeData office, int release, string name, OfficeActor actor) =>
        string.IsNullOrWhiteSpace(name)
            ? OfficeResult.Refused(office, OfficeRefusal.EmptyTitle)
            : Change(office, release, actor, ownerOnly: true, r => r with
            {
                Waves = [.. r.Waves, new ReleaseWave { Id = r.Waves.Select(w => w.Id).DefaultIfEmpty(0).Max() + 1, Name = name.Trim() }],
            });

    public static OfficeResult Rename(OfficeData office, int release, int wave, string name, OfficeActor actor) =>
        string.IsNullOrWhiteSpace(name)
            ? OfficeResult.Refused(office, OfficeRefusal.EmptyTitle)
            : ChangeWave(office, release, wave, actor, ownerOnly: true, w => w with { Name = name.Trim() });

    /// The wave goes; its cards stay in the release without a wave.
    public static OfficeResult Delete(OfficeData office, int release, int wave, OfficeActor actor)
    {
        var result = Change(office, release, actor, ownerOnly: true, r => r.Waves.Any(w => w.Id == wave)
            ? r with { Waves = [.. r.Waves.Where(w => w.Id != wave)] }
            : null);
        return result.Done
            ? result with { Office = result.Office with { Cards = [.. result.Office.Cards.Select(c => c.Release == release && c.Wave == wave ? c with { Wave = null } : c)] } }
            : result;
    }

    /// Live, or in progress again: the agent marks it after its own check, as it ticks a criterion.
    public static OfficeResult SetLive(OfficeData office, int release, int wave, bool live, DateTimeOffset now, OfficeActor actor) =>
        ChangeWave(office, release, wave, actor, ownerOnly: false, w => w with { LiveAt = live ? w.LiveAt ?? now : null });

    /// A card of the release goes into one of its waves, or out of its wave with null. A card of
    /// another release, or of none, takes no wave of this one.
    public static OfficeResult Put(OfficeData office, int card, int? wave)
    {
        if (office.FindCard(card) is not { } found || found.Release is not { } release || office.FindRelease(release) is not { } owner)
        {
            return OfficeResult.Refused(office, office.FindCard(card) is null ? OfficeRefusal.NotFound : OfficeRefusal.OtherDeck);
        }

        if (wave is { } id && owner.Waves.All(w => w.Id != id))
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        return OfficeCards.Replace(office, found with { Wave = wave });
    }

    /// The cards of a release by its waves in their order, then the cards without a wave.
    public static IReadOnlyList<(ReleaseWave? Wave, IReadOnlyList<OfficeCard> Cards)> Groups(OfficeData office, int release)
    {
        var cards = office.Cards.Where(c => c.Release == release).ToList();
        var waves = office.FindRelease(release)?.Waves ?? [];
        var known = waves.Select(w => w.Id).ToHashSet();
        List<(ReleaseWave?, IReadOnlyList<OfficeCard>)> groups = [.. waves.Select(w => ((ReleaseWave?)w, (IReadOnlyList<OfficeCard>)[.. cards.Where(c => c.Wave == w.Id)]))];
        var loose = cards.Where(c => c.Wave is not { } id || !known.Contains(id)).ToList();
        if (loose.Count > 0)
        {
            groups.Add((null, loose));
        }

        return groups;
    }

    private static OfficeResult ChangeWave(OfficeData office, int release, int wave, OfficeActor actor, bool ownerOnly, Func<ReleaseWave, ReleaseWave> change) =>
        Change(office, release, actor, ownerOnly, r => r.Waves.Any(w => w.Id == wave)
            ? r with { Waves = [.. r.Waves.Select(w => w.Id == wave ? change(w) : w)] }
            : null);

    /// change gives null when the wave is not there.
    private static OfficeResult Change(OfficeData office, int number, OfficeActor actor, bool ownerOnly, Func<OfficeRelease, OfficeRelease?> change)
    {
        if (ownerOnly && actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (office.FindRelease(number) is not { } release)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (release.Shipped)
        {
            return OfficeResult.Refused(office, OfficeRefusal.Shipped);
        }

        if (change(release) is not { } changed)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        return new OfficeResult(office with { Releases = [.. office.Releases.Select(r => r.Number == number ? changed : r)] }, Number: number);
    }
}
