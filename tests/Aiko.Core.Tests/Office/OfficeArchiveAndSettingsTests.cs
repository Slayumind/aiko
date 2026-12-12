using Aiko.Core.Office;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests.Office;

/// The rules behind the archive screen, the Office part of the settings and the Office folder in
/// the session list.
public class OfficeArchiveAndSettingsTests
{
    private static readonly TimeSpan Moscow = TimeSpan.FromHours(3);

    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, Moscow);

    [Fact]
    public void Daily_norm_is_set_and_kept_between_one_and_the_most()
    {
        Assert.Equal(OfficeData.DefaultDailyNorm, OfficeData.Empty.DailyNorm);
        Assert.Equal(7, OfficeDay.SetDailyNorm(OfficeData.Empty, 7).Office.DailyNorm);
        Assert.Equal(1, OfficeDay.SetDailyNorm(OfficeData.Empty, 0).Office.DailyNorm);
        Assert.Equal(OfficeDay.MaxDailyNorm, OfficeDay.SetDailyNorm(OfficeData.Empty, 500).Office.DailyNorm);

        var office = OfficeDay.SetDailyNorm(OfficeData.Empty, 8).Office;
        Assert.Equal(8, OfficeFile.ReadOffice(OfficeFile.Write(office)).Value.DailyNorm);
    }

    [Fact]
    public void Session_rows_start_with_the_Office_folder_even_with_no_session()
    {
        const string Office = @"C:\Users\me\Aiko\office-aiko";
        var sessions = TerminalSessions.Empty.Add("s1", "Aiko", @"D:\code", "code", 1);

        var rows = SessionRows.For(sessions, "Aiko", _ => null, Office);

        Assert.Equal([Office, @"D:\code"], rows.Select(g => g.Folder));
        Assert.Empty(rows[0].Rows);
        Assert.Equal([@"D:\code"], SessionRows.For(sessions, "Aiko", _ => null).Select(g => g.Folder));
    }

    [Fact]
    public void A_session_in_the_Office_folder_spelled_otherwise_is_in_its_group()
    {
        const string Office = @"C:\Users\me\Aiko\office-aiko";
        var sessions = TerminalSessions.Empty
            .Add("s1", "Aiko", @"D:\code", "code", 1)
            .Add("s2", "Aiko", @"c:\users\me\aiko\office-aiko\", "office", 2);

        var groups = sessions.Groups("Aiko", Office);

        Assert.Equal([Office, @"D:\code"], groups.Select(g => g.Folder));
        Assert.Equal(["s2"], groups[0].Sessions.Select(s => s.Id));
    }

    [Fact]
    public void Ctrl_Tab_walks_the_sessions_in_the_order_of_the_list_with_the_Office_first()
    {
        const string Office = @"C:\Users\me\Aiko\office-aiko";
        var sessions = TerminalSessions.Empty
            .Add("s1", "Aiko", @"D:\code", "code", 1)
            .Add("s2", "Aiko", Office, "office", 2);
        var model = new TerminalWindowModel("Aiko", null);

        Assert.Equal("s2", model.ToNeighbour(1, sessions, Office).SessionId);
        Assert.Equal("s1", model.ToNeighbour(1, sessions).SessionId);
    }

    private static OfficeCard Card(int number, string deck, string title) =>
        new() { Number = number, Deck = deck, Title = title, Created = Now };
}
