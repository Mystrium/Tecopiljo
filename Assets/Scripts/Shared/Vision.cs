using System;
using System.Collections.Generic;

// A light / vision source: where it is (tile) and how far it reaches (tile steps from the center).
public struct VisionSource {
    public int x;
    public int y;
    public float radius;
}

// Who sees what. No UnityEngine: today the client uses it to hide enemy units,
// later the server can use the same code to decide what to send to whom.
public static class Vision {
    // A little more than the radius, so a unit exactly on the edge is still seen.
    public const float Epsilon = 0.05f;

    private const float Sqrt3Half = 0.8660254f; // sqrt(3) / 2

    // The distance for an offset (dx, dy) in tile coordinates, measured in tile steps.
    // The grid neighbours are (+-1, 0), (0, +-1), (+1, +1), (-1, -1): so the axes are 60/120 degrees apart.
    //   hexiness = 1: a hexagon (the same ball as HexMath.Distance: all 6 neighbours are 1, (1, -1) is 2)
    //   hexiness = 0: a circle (for soft round lights)
    public static float Norm(float dx, float dy, float hexiness) {
        float px = dx - dy * 0.5f;
        float py = dy * Sqrt3Half;

        // The hexagon has its corners towards the neighbours, so its sides are perpendicular to 30 / 90 / 150 degrees.
        float a = Math.Abs(px * Sqrt3Half + py * 0.5f);
        float b = Math.Abs(py);
        float c = Math.Abs(-px * Sqrt3Half + py * 0.5f);
        float hex = Math.Max(a, Math.Max(b, c)) / Sqrt3Half;

        if (hexiness >= 1f) return hex;

        float round = (float)Math.Sqrt(px * px + py * py);
        return round + (hex - round) * Math.Max(0f, hexiness);
    }

    // Distance between the centers of two tiles in tile steps (hexagonal).
    public static float Distance(int x1, int y1, int x2, int y2) {
        return Norm(x2 - x1, y2 - y1, 1f);
    }

    public static bool IsVisible(int x, int y, IEnumerable<VisionSource> sources) {
        foreach (VisionSource s in sources) {
            if (Distance(s.x, s.y, x, y) <= s.radius + Epsilon) return true;
        }
        return false;
    }
}