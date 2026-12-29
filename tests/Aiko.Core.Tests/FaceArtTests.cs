using System.Text.Json;

namespace Aiko.Core.Tests;

/// The faces are made by the design system and come as tools/faces.json (D-669). tools/faces.py writes
/// them into both cores, and these tests find a core that is behind the list.
public class FaceArtTests
{
    private static readonly JsonElement List =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(SpecCases.Repository(), "tools", "faces.json"))).RootElement.GetProperty("faces");

    public static TheoryData<double> EverySize => [16, 32, 33];

    [Theory]
    [MemberData(nameof(EverySize))]
    public void Every_mood_is_drawn_as_the_design_system_drew_it(double pixels)
    {
        Assert.Equal(List.GetProperty("moods").EnumerateObject().Select(mood => mood.Name), Enum.GetNames<AikoMood>().Select(Lower));
        Assert.All(Enum.GetValues<AikoMood>(), mood =>
        {
            var picture = FaceArt.Draw(mood, pixels);
            Assert.Equal(Head(Size(pixels)), picture.Head);
            Assert.Equal(Features(Lower(mood.ToString()), null, Size(pixels)), picture.Features);
            Assert.Equal(Frame(Size(pixels)), picture.Frame);
        });
    }

    [Theory]
    [MemberData(nameof(EverySize))]
    public void Every_state_wears_its_mood_and_its_sign(double pixels)
    {
        var states = List.GetProperty("states");
        Assert.Equal(states.EnumerateObject().Select(state => state.Name).Order(), Enum.GetNames<AikoFace>().Order());
        Assert.All(Enum.GetValues<AikoFace>(), face =>
        {
            var state = states.GetProperty(face.ToString());
            var picture = FaceArt.Draw(face, pixels);
            Assert.Equal(Head(Size(pixels)), picture.Head);
            Assert.Equal(Features(state.GetProperty("mood").GetString()!, Text(state, "sign"), Size(pixels)), picture.Features);
        });
    }

    /// The button of the window and the pin beside it draw the face in many sizes: the head is as large in
    /// each as on the icon of the app.
    [Fact]
    public void An_icon_has_the_square_of_the_icon_of_the_app_in_every_size() =>
        Assert.All([16.0, 32, 48, 64], pixels => Assert.Equal(Frame("icon"), FaceArt.Icon(AikoFace.Tired, pixels).Frame));

    private static string Size(double pixels) => pixels <= List.GetProperty("smallUpTo").GetDouble() ? "small" : "large";

    private static FaceFrame Frame(string size)
    {
        var view = List.GetProperty("view").GetProperty(size);
        return new FaceFrame(view[0].GetDouble(), view[1].GetDouble(), view[2].GetDouble());
    }

    private static FaceShape Head(string size) => Shape(List.GetProperty("head").GetProperty(size));

    /// The features of the mood, and the sign over them.
    private static IEnumerable<FaceShape> Features(string mood, string? sign, string size)
    {
        IEnumerable<JsonElement> shapes = [
            .. List.GetProperty("moods").GetProperty(mood).GetProperty(size).EnumerateArray(),
            .. sign is null ? [] : List.GetProperty("signs").GetProperty(sign).EnumerateArray().ToArray(),
        ];
        return shapes.Select(Shape);
    }

    private static FaceShape Shape(JsonElement one) =>
        new(Text(one, "path")!, Text(one, "fill"), Text(one, "line"), one.TryGetProperty("wide", out var wide) ? wide.GetDouble() : 0);

    private static string? Text(JsonElement one, string name) => one.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static string Lower(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
