using System.Collections.Generic;
using Xunit;

public class VisionTests {
    private static List<VisionSource> One(int x, int y, float radius) {
        return new List<VisionSource> { new VisionSource { x = x, y = y, radius = radius } };
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(-1, -1)]
    public void AllSixNeighbours_AreOneStepAway(int dx, int dy) {
        Assert.Equal(1f, Vision.Distance(5, 5, 5 + dx, 5 + dy), 4);
    }

    [Fact]
    public void Distance_IsSymmetric_AndZeroToItself() {
        Assert.Equal(0f, Vision.Distance(3, 4, 3, 4));
        Assert.Equal(Vision.Distance(1, 2, 6, 3), Vision.Distance(6, 3, 1, 2), 4);
    }

    [Fact]
    public void NotNeighbour_ThatLooksLikeOne_IsFarther() {
        // (1, -1) is NOT a neighbour on this grid
        Assert.Equal(1.7320508f, Vision.Distance(0, 0, 1, -1), 4);
    }

    [Fact]
    public void NormalUnit_SeesItsTileAndTheSixNeighbours_Only() {
        var sources = One(5, 5, 1.3f);

        Assert.True(Vision.IsVisible(5, 5, sources));
        Assert.True(Vision.IsVisible(6, 5, sources));
        Assert.True(Vision.IsVisible(5, 6, sources));
        Assert.True(Vision.IsVisible(6, 6, sources));
        Assert.True(Vision.IsVisible(4, 4, sources));
        Assert.False(Vision.IsVisible(7, 5, sources));   // 2 steps
        Assert.False(Vision.IsVisible(6, 4, sources));   // not a neighbour: 1.73
    }

    [Fact]
    public void Firefly_SeesThreeSteps_AndNotFour() {
        var sources = One(10, 10, 3f);

        Assert.True(Vision.IsVisible(13, 10, sources));
        Assert.True(Vision.IsVisible(10, 13, sources));
        Assert.True(Vision.IsVisible(12, 12, sources));  // 2 diagonal steps of the grid
        Assert.False(Vision.IsVisible(14, 10, sources));
    }

    [Fact]
    public void SeveralLights_AreUnited() {
        var sources = new List<VisionSource> {
            new VisionSource { x = 0, y = 0, radius = 1.3f },
            new VisionSource { x = 10, y = 10, radius = 1.3f },
        };

        Assert.True(Vision.IsVisible(1, 0, sources));
        Assert.True(Vision.IsVisible(10, 11, sources));
        Assert.False(Vision.IsVisible(5, 5, sources));
    }

    [Fact]
    public void NoLights_NothingIsVisible() {
        Assert.False(Vision.IsVisible(0, 0, new List<VisionSource>()));
    }
}