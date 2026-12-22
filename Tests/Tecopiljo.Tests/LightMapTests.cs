using System.Collections.Generic;
using System.Linq;
using Xunit;

public class LightMapTests {
    private static FogLight Light(float x, float y, float radius) {
        return new FogLight { x = x, y = y, radius = radius };
    }

    private static LightMap Paint(float softness, params FogLight[] lights) {
        var map = new LightMap(20, 20, 4, 4);
        map.Paint(lights.ToList(), softness);
        return map;
    }

    [Fact]
    public void Center_IsFullyLit_FarAway_IsDark() {
        LightMap map = Paint(0.8f, Light(10, 10, 3f));

        Assert.Equal(255, map.Sample(10, 10));
        Assert.Equal(0, map.Sample(10, 16));
        Assert.Equal(0, map.Sample(0, 0));
    }

    [Fact]
    public void Edge_IsSoft_AndGetsDarkerOutwards() {
        LightMap map = Paint(0.8f, Light(10, 10, 3f));

        byte inside = map.Sample(12, 10);   // 2 tiles from the center
        byte edge = map.Sample(13, 10);     // at the radius
        byte outside = map.Sample(14, 10);  // a tile outside

        Assert.True(inside > edge);
        Assert.True(edge > outside);
        Assert.InRange(edge, 80, 175);      // the edge is centered on the radius: about a half
    }

    [Fact]
    public void ShapeFollowsVisionDistance() {
        // all the 6 neighbours are at the same distance 1 from the center
        LightMap map = Paint(0.8f, Light(10, 10, 1.3f));

        int[][] neighbours = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 }, new[] { 1, 1 }, new[] { -1, -1 } };
        foreach (int[] n in neighbours)
            Assert.True(map.Sample(10 + n[0], 10 + n[1]) > 200, $"neighbour {n[0]},{n[1]} must be lit");

        // the not-neighbours (1, -1) and (-1, 1) are at distance ~1.73
        Assert.True(map.Sample(11, 9) < 30);
        Assert.True(map.Sample(9, 11) < 30);
    }

    [Fact]
    public void Lights_AreMerged_ByMax() {
        LightMap one = Paint(0.8f, Light(5, 10, 2f));
        LightMap two = Paint(0.8f, Light(8, 10, 2f));
        LightMap both = Paint(0.8f, Light(5, 10, 2f), Light(8, 10, 2f));

        foreach (int x in new[] { 3, 5, 6, 7, 8, 10 })
            Assert.Equal(System.Math.Max(one.Sample(x, 10), two.Sample(x, 10)), both.Sample(x, 10));
    }

    [Fact]
    public void ALightThatJustStarts_DoesNotShine() {
        LightMap map = Paint(0.8f, Light(10, 10, 0.05f));
        Assert.True(map.Sample(10, 10) < 40);

        LightMap none = Paint(0.8f, Light(10, 10, 0f));
        Assert.Equal(0, none.data.Max());
    }

    [Fact]
    public void LightAtTheBorder_AndOutsideOfTheMap_Works() {
        var map = new LightMap(20, 20, 4, 4);

        map.Paint(new List<FogLight> { Light(0, 0, 3f), Light(19, 19, 3f), Light(-3, -3, 3f), Light(30, 30, 3f) }, 0.8f);

        Assert.Equal(255, map.Sample(0, 0));
        Assert.Equal(255, map.Sample(19, 19));
    }

    [Fact]
    public void ManyLights_AreNotLimited() {
        var map = new LightMap(60, 60, 4, 4);
        var lights = new List<FogLight>();
        for (int i = 0; i < 300; i++) lights.Add(Light(i % 60, i / 60 * 10, 3f)); // 300 lights

        map.Paint(lights, 0.8f);

        Assert.Equal(255, map.Sample(59, 0));
        Assert.Equal(255, map.Sample(0, 40));
    }

    [Fact]
    public void Paint_ClearsThePreviousPicture() {
        var map = new LightMap(20, 20, 4, 4);

        map.Paint(new List<FogLight> { Light(10, 10, 3f) }, 0.8f);
        Assert.Equal(255, map.Sample(10, 10));

        map.Paint(new List<FogLight>(), 0.8f);
        Assert.Equal(0, map.data.Max());
    }

    [Fact]
    public void TextureSize_FollowsTheMap() {
        var map = new LightMap(30, 20, 4, 4);

        Assert.Equal((30 + 8) * 4, map.width);
        Assert.Equal((20 + 8) * 4, map.height);
        Assert.Equal(map.width * map.height, map.data.Length);
    }
}