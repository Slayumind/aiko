namespace Aiko.Core.Tests;

public class TrayFaceMotionTests
{
    [Fact]
    public void The_way_starts_at_what_is_there_and_ends_whole()
    {
        Assert.Equal(IconFrame.Rings, TrayFaceMotion.At(IconFrame.Rings, IconFrame.WholeFace, 0));
        Assert.Equal(IconFrame.WholeFace, TrayFaceMotion.At(IconFrame.Rings, IconFrame.WholeFace, 1));
        Assert.Equal(new IconFrame(0.4), TrayFaceMotion.At(new IconFrame(0.4), IconFrame.Rings, 0));
        Assert.Equal(IconFrame.Rings, TrayFaceMotion.At(new IconFrame(0.4), IconFrame.Rings, 1));
    }

    [Fact]
    public void The_face_comes_without_a_spring()
    {
        var shares = TrayFaceMotion.Frames(IconFrame.Rings, IconFrame.WholeFace).Select(frame => frame.Face).ToList();

        Assert.Equal(TrayFaceMotion.Pictures, shares.Count);
        Assert.Equal(shares.Order(), shares);
        Assert.Equal(1, shares[^1]);
    }

    [Fact]
    public void No_picture_on_the_way_is_empty()
    {
        foreach (var frame in TrayFaceMotion.Frames(IconFrame.WholeFace, IconFrame.Rings))
        {
            Assert.Equal(1, frame.RingOpacity + frame.Face, 6);
        }
    }

    [Fact]
    public void A_new_face_over_a_face_takes_its_place_at_once()
    {
        Assert.Equal([IconFrame.WholeFace], TrayFaceMotion.Frames(IconFrame.WholeFace, IconFrame.WholeFace));
    }
}
