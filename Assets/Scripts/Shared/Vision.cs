using System;
using System.Collections.Generic;

// One light: where it is and how far it shines (in tile steps, from the center of the tile).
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

    // Distance between the centers of two tiles measured in tile steps (all 6 neighbours are 1).
    // The grid neighbours are (+-1, 0), (0, +-1), (+1, +1), (-1, -1): so the axes are 60/120 degrees apart.
    public static float Distance(int x1, int y1, int x2, int y2) {
        float dx = x2 - x1;
        float dy = y2 - y1;

        float px = dx - dy * 0.5f;
        float py = dy * 0.8660254f; // sqrt(3) / 2

        return (float)Math.Sqrt(px * px + py * py);
    }

    public static bool IsVisible(int x, int y, IEnumerable<VisionSource> sources) {
        foreach (VisionSource s in sources) {
            if (Distance(s.x, s.y, x, y) <= s.radius + Epsilon) return true;
        }
        return false;
    }
}