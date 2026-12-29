using System.Text.Json;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// The picture of the taskbar button and the app id of the terminal window, from
/// spec/cases/taskbar-button (D-418).
public class TaskbarLookTests
{
    [Fact]
    public void Every_look_case_draws_the_same_way()
    {
        foreach (var row in SpecCases.Json("taskbar-button").GetProperty("looks").EnumerateArray())
        {
            var look = ButtonLook.For(
                Enum.Parse<PinPicture>(row.GetProperty("pin").GetString()!),
                row.GetProperty("moment").GetBoolean(),
                Enum.Parse<BadgeKind>(row.GetProperty("badge").GetString()!));

            Assert.Equal(
                new ButtonLook(
                    Enum.Parse<ButtonCentre>(row.GetProperty("centre").GetString()!),
                    Enum.Parse<ButtonCorner>(row.GetProperty("corner").GetString()!)),
                look);
        }
    }

    [Fact]
    public void Every_identity_case_chooses_the_same_id()
    {
        var cases = SpecCases.Json("taskbar-button");
        var program = cases.GetProperty("program").GetString()!;
        foreach (var row in cases.GetProperty("identities").EnumerateArray())
        {
            var pins = row.GetProperty("pins").EnumerateArray()
                .Select(pin => new TaskbarPin(Text(pin.GetProperty("appId")), Text(pin.GetProperty("target"))));

            var (appId, pinned) = TaskbarIdentity.Choose(pins, program);

            var name = row.GetProperty("name").GetString();
            Assert.True(Text(row.GetProperty("appId")) == appId, $"{name}: app id {appId}");
            Assert.True(row.GetProperty("pinned").GetBoolean() == pinned, $"{name}: pinned {pinned}");
        }
    }

    [Fact]
    public void Aiko_changes_the_icon_of_a_pin_only_when_it_is_its_own()
    {
        var cases = SpecCases.Json("taskbar-button");
        var program = cases.GetProperty("program").GetString()!;
        var pictures = cases.GetProperty("pictures").GetString()!;
        foreach (var row in cases.GetProperty("icons").EnumerateArray())
        {
            var may = TaskbarIdentity.MayDraw(Text(row.GetProperty("file")), program, pictures);

            Assert.True(row.GetProperty("may").GetBoolean() == may, row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void A_window_finds_the_shortcut_of_its_pin_after_an_update_too()
    {
        var cases = SpecCases.Json("taskbar-button");
        var program = cases.GetProperty("program").GetString()!;
        foreach (var row in cases.GetProperty("stands").EnumerateArray())
        {
            var pin = row.GetProperty("pin");

            var stands = TaskbarIdentity.StandsOn(new TaskbarPin(Text(pin.GetProperty("appId")), Text(pin.GetProperty("target"))), Text(row.GetProperty("window"))!, program);

            Assert.True(row.GetProperty("stands").GetBoolean() == stands, row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void The_shortcut_id_is_the_one_Velopack_gives()
    {
        Assert.Equal("velopack.Slayumind.Aiko", TaskbarIdentity.Shortcut);
    }

    [Fact]
    public void A_pin_made_from_the_button_is_found_in_the_list_of_pins()
    {
        byte[] head = [0x00, 0x14, 0x1F, 0x80];
        var named = head.Concat(System.Text.Encoding.Unicode.GetBytes(@"x\Slayumind.Aiko.Terminal")).Concat(head).ToArray();

        Assert.True(TaskbarIdentity.ListsOwnPin(named));
        Assert.False(TaskbarIdentity.ListsOwnPin(head.Concat(System.Text.Encoding.Unicode.GetBytes("velopack.Slayumind.Aiko")).ToArray()));
        Assert.False(TaskbarIdentity.ListsOwnPin(head.Concat(System.Text.Encoding.ASCII.GetBytes("Slayumind.Aiko.Terminal")).ToArray()));
        Assert.False(TaskbarIdentity.ListsOwnPin([]));
    }

    [Fact]
    public void A_shortcut_the_taskbar_follows_under_a_temporary_name_is_found()
    {
        static byte[] Utf16(string text) => System.Text.Encoding.Unicode.GetBytes(text);
        byte[] odd = [0x01, .. Utf16("\0Aiko.lnk~RF935057.TMP\0"), .. Utf16("Fork.lnk~RF11.TMP\0"), 0x02];

        Assert.Equal(["Aiko.lnk~RF935057.TMP"], TaskbarIdentity.LostNames(odd, "Aiko.lnk"));
        Assert.Equal(["Aiko.lnk~RF935057.TMP"], TaskbarIdentity.LostNames(odd.AsSpan(1), "Aiko.lnk"));
        Assert.Empty(TaskbarIdentity.LostNames(Utf16("\0Aiko.lnk\0"), "Aiko.lnk"));
        Assert.Empty(TaskbarIdentity.LostNames([], "Aiko.lnk"));
    }

    private static string? Text(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : value.GetString();
}
