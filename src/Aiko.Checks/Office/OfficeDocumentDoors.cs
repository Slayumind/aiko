using System.IO;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.Checks;

/// The states a snapshot of a card or release window asks for, without a write to the real Office.
/// AIKO_TRY_ENVIRONMENT names the environment in the bar («Aiko · карточка»). AIKO_TRY_DOCUMENT:
/// session — a session works on the card or the release for 12 minutes; ticked — every item or
/// criterion is ticked; done — the card is done or the release shipped, every item ticked;
/// delete — the red strip asks; D-12 — the decision of that name, opened from the card. A state that changes the Office works on a copy of the folder in
/// the temp folder, so the real files stay as they are.
static class OfficeDocumentDoors
{
    public static string Door => Environment.GetEnvironmentVariable("AIKO_TRY_DOCUMENT") ?? "";

    /// The environment for the store: its name from AIKO_TRY_ENVIRONMENT, its folder the real one
    /// or a copy when the door changes the Office.
    public static AikoEnvironment EnvironmentFor(string folder)
    {
        var name = Environment.GetEnvironmentVariable("AIKO_TRY_ENVIRONMENT") is { Length: > 0 } given ? given : "Snapshot";
        return new AikoEnvironment(name, ["snapshot"]) { OfficeFolder = Door is "session" or "ticked" or "done" ? Copy(folder) : folder };
    }

    /// Puts a card into the state of the door.
    public static void Card(OfficeStore store, int number)
    {
        if (Door == "session")
        {
            store.Change(o => OfficeSessions.LinkToCard(o, "snapshot", number, OfficeStore.Now.AddMinutes(-12)));
            return;
        }

        if (Door is "ticked" or "done" && store.Office.FindCard(number) is { } card)
        {
            foreach (var item in Checklist.Items(card.Description).Where(i => !i.Done))
            {
                store.Change(o => OfficeCards.SetChecklistItem(o, number, item.Index, done: true));
            }

            if (Door == "done")
            {
                store.Change(o => OfficeCards.Done(o, number, OfficeStore.Now));
            }
        }
    }

    /// Puts a release into the state of the door.
    public static void Release(OfficeStore store, int number)
    {
        if (Door == "session")
        {
            store.Change(o => OfficeSessions.LinkToRelease(o, "snapshot", number, OfficeStore.Now.AddMinutes(-12)));
            return;
        }

        if (Door is "ticked" or "done" && store.Office.FindRelease(number) is { } release)
        {
            foreach (var criterion in release.Criteria.Where(c => !c.Done))
            {
                store.Change(o => OfficeReleases.Tick(o, number, criterion.Id, done: true, OfficeActor.Owner));
            }

            if (Door == "done")
            {
                store.Change(o => OfficeReleases.Ship(o, number, OfficeStore.Now, OfficeActor.Owner));
            }
        }
    }

    /// The red strip, after the page is drawn.
    public static void Ask(OfficeDocumentPage page)
    {
        if (Door == "delete")
        {
            page.AskDelete();
        }
    }

    private static string Copy(string folder)
    {
        var copy = CheckFolder.Fresh("snapshot-office");
        if (Directory.Exists(copy))
        {
            Directory.Delete(copy, recursive: true);
        }

        Directory.CreateDirectory(copy);
        foreach (var file in Directory.GetFiles(folder, "*.json"))
        {
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }

        return copy;
    }
}
