using System.Text.Json;

namespace Aiko.Core.Tests;

/// The faces are made by the design system and come as tools/faces.json (D-669). tools/faces.py writes
/// them into both cores, and these tests find a core that is behind the list.
public class FaceArtTests
{
    private static readonly JsonElement List =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(SpecCases.Repository(), "tools", "faces.json"))).RootElement.GetProperty("faces");

    public static TheoryData<FaceGround, double> EveryLook => new()
    {
        { FaceGround.Dark, 16 }, { FaceGround.Dark, 32 }, { FaceGround.Dark, 33 },
        { FaceGround.Light, 16 }, { FaceGround.Light, 32 }, { FaceGround.Light, 33 },
    };

    [Theory]
    [MemberData(nameof(EveryLook))]
    public void Every_mood_is_drawn_as_the_design_system_drew_it(FaceGround ground, double pixels)
    {
        Assert.Equal(List.GetProperty("moods").EnumerateObject().Select(mood => mood.Name), Enum.GetNames<AikoMood>().Select(Lower));
        Assert.All(Enum.GetValues<AikoMood>(), mood =>
        {
            var picture = FaceArt.Draw(mood, ground, pixels);
            Assert.Equal(Shapes(Lower(mood.ToString()), null, ground, Size(pixels)), picture.Shapes);
            Assert.Equal(Frame(Size(pixels)), picture.Frame);
        });
    }

    [Theory]
    [MemberData(nameof(EveryLook))]
    public void Every_state_wears_its_mood_and_its_sign(FaceGround ground, double pixels)
    {
        var states = List.GetProperty("states");
        Assert.Equal(states.EnumerateObject().Select(state => state.Name).Order(), Enum.GetNames<AikoFace>().Order());
        Assert.All(Enum.GetValues<AikoFace>(), face =>
        {
            var state = states.GetProperty(face.ToString());
            Assert.Equal(Shapes(state.GetProperty("mood").GetString()!, Text(state, "sign"), ground, Size(pixels)), FaceArt.Draw(face, ground, pixels).Shapes);
        });
    }

    private static string Size(double pixels) => pixels <= List.GetProperty("smallUpTo").GetDouble() ? "small" : "large";

    private static FaceFrame Frame(string size)
    {
        var view = List.GetProperty("view").GetProperty(size);
        return new FaceFrame(view[0].GetDouble(), view[1].GetDouble(), view[2].GetDouble());
    }

    /// The head, the features of the mood, and the sign over them.
    private static IEnumerable<FaceShape> Shapes(string mood, string? sign, FaceGround ground, string size)
    {
        var under = Lower(ground.ToString());
        IEnumerable<JsonElement> shapes = [
            List.GetProperty("head").GetProperty(size).GetProperty(under),
            .. List.GetProperty("moods").GetProperty(mood).GetProperty(size).EnumerateArray(),
            .. sign is null ? [] : List.GetProperty("signs").GetProperty(sign).GetProperty(under).EnumerateArray().ToArray(),
        ];
        return shapes.Select(one => new FaceShape(Text(one, "path")!, Text(one, "fill"), Text(one, "line"), one.TryGetProperty("wide", out var wide) ? wide.GetDouble() : 0));
    }

    private static string? Text(JsonElement one, string name) => one.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static string Lower(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
