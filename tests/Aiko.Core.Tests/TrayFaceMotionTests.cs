namespace Aiko.Core.Tests;

public class TrayFaceMotionTests
{
    private static readonly FaceBlend Calm = FaceBlend.Whole(AikoFace.Fresh);

    [Fact]
    public void The_way_starts_at_what_is_there_and_ends_whole()
    {
        var start = Calm.Toward(AikoFace.Done);

        Assert.Equal(new FaceBlend(AikoFace.Fresh, AikoFace.Done, 0), TrayFaceMotion.At(start, 0));
        Assert.Equal(new FaceBlend(AikoFace.Fresh, AikoFace.Done, 1), TrayFaceMotion.At(start, 1));
    }

    [Fact]
    public void The_face_comes_without_a_spring()
    {
        var shares = TrayFaceMotion.Frames(Calm.Toward(AikoFace.Done)).Select(frame => frame.Share).ToList();

        Assert.Equal(TrayFaceMotion.Pictures, shares.Count);
        Assert.Equal(shares.Order(), shares);
        Assert.Equal(1, shares[^1]);
    }

    [Fact]
    public void A_face_that_is_there_already_is_one_picture()
    {
        Assert.Equal([Calm], TrayFaceMotion.Frames(Calm.Toward(AikoFace.Fresh)));
    }

    [Fact]
    public void Called_back_halfway_she_turns_around_from_where_she_is()
    {
        var back = new FaceBlend(AikoFace.Fresh, AikoFace.Done, 0.25).Toward(AikoFace.Fresh);

        Assert.Equal(new FaceBlend(AikoFace.Done, AikoFace.Fresh, 0.75), back);
    }

    [Theory]
    [InlineData(0.2, AikoFace.Fresh)]
    [InlineData(0.8, AikoFace.Done)]
    public void A_third_face_starts_from_the_one_that_is_seen_more(double share, AikoFace seen)
    {
        var next = new FaceBlend(AikoFace.Fresh, AikoFace.Done, share).Toward(AikoFace.Error);

        Assert.Equal(new FaceBlend(seen, AikoFace.Error, 0), next);
    }

    /// The same face asked for again on the way to it goes on.
    [Fact]
    public void The_face_on_its_way_asked_for_again_goes_on()
    {
        var halfway = new FaceBlend(AikoFace.Fresh, AikoFace.Done, 0.6);

        Assert.Equal(halfway, halfway.Toward(AikoFace.Done));
    }
}
