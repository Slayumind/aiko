using System.IO;
using System.Windows.Threading;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Shared;

namespace Aiko.Checks;

/// --try-office-store report.txt: the store of the Office window on an Office of its own in the
/// temp folder, never a real one. A change that fails keeps its words while only the window's own
/// write is heard, and loses them after a clean read of a write by someone else. A read that fails
/// is not tried again on every look, only after the next write the watch hears. Busy is said by the
/// scene, not by a screen; other refusals have words.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class OfficeStoreCheck
{
    public static int Run(string reportPath)
    {
        var report = new List<string>();
        var failed = false;
        void Check(string what, bool ok, string detail = "")
        {
            failed |= !ok;
            report.Add($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? $" ({detail})" : "")}");
        }

        var folder = Path.Combine(Path.GetTempPath(), "aiko-office-store-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var officePath = OfficeFolders.OfficePath(ThisComputer.Platform, folder);
            Agent(folder, "First");
            var store = new OfficeStore(new AikoEnvironment("Check", []) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
            Check("the store reads the Office", store.Office.Cards.Count == 1 && store.Trouble is null);

            using (new FileStream(officePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var busy = store.Change(o => OfficeCards.Add(o, null, "Mine", OfficeStore.Now, OfficeActor.Owner));
                Check("a change on a busy file is refused Busy", busy.Refusal == OfficeRefusal.Busy, busy.Refusal?.ToString() ?? "made");
            }

            Check("the trouble of the change is said", store.Trouble == Strings.OfficeBusy, store.Trouble ?? "none");
            store.Heard(OfficeFile.ArchiveName, null);
            Check("a file the failed change left as it was keeps the words", store.Trouble == Strings.OfficeBusy, store.Trouble ?? "none");

            Agent(folder, "Second");
            store.Heard(OfficeFile.OfficeName, File.ReadAllText(officePath));
            Check("a clean read after a write by someone else clears the words", store.Trouble is null, store.Trouble ?? "none");
            Check("and shows that write", store.Office.Cards.Count == 2, store.Office.Cards.Count.ToString());

            using (new FileStream(officePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                store.Heard(OfficeFile.OfficeName, null);
                Check("a read that fails keeps the Office as it was", store.Office.Cards.Count == 2 && store.Trouble == Strings.OfficeUnread, store.Trouble ?? "none");
            }

            Check("the failed read is not tried again on the next look", store.Trouble == Strings.OfficeUnread, store.Trouble ?? "none");
            store.Heard(OfficeFile.OfficeName, File.ReadAllText(officePath));
            Check("the next write heard reads again", store.Trouble is null && store.Office.Cards.Count == 2, store.Trouble ?? "none");

            var office = store.Office;
            Check("Busy has no words of a screen: the scene says it", OfficeLook.Refusal(OfficeResult.Refused(office, OfficeRefusal.Busy)) is null);
            Check("a card that is gone has words", OfficeLook.Refusal(OfficeResult.Refused(office, OfficeRefusal.NotFound)) == Strings.OfficeGone);
            Check("a shipped release has words", OfficeLook.Refusal(OfficeResult.Refused(office, OfficeRefusal.Shipped)) == Strings.OfficeShippedNoChange);
            Check("a reached goal has words", OfficeLook.Refusal(OfficeResult.Refused(office, OfficeRefusal.Shipped), goal: true) == Strings.OfficeReachedNoChange);
            Check("a step past the end of the row is quiet: the card stays", OfficeLook.Refusal(OfficeResult.Refused(office, OfficeRefusal.Edge)) is null);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }

        report.Add(failed ? "FAILED" : "ALL PASS");
        File.WriteAllLines(reportPath, report);
        return failed ? 1 : 0;
    }

    /// A change as an agent in a session makes it, through the bridge's way to the disk.
    private static void Agent(string folder, string title) =>
        OfficeDisk.Change(folder, OfficeStore.Today, (OfficeBook book, string? _) =>
        {
            var result = OfficeCards.Add(book.Office, null, title, OfficeStore.Now, OfficeActor.Agent);
            return (book with { Office = result.Office }, result);
        });
}
