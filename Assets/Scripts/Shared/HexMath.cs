using System;

public static class HexMath {
    // Neighbours of (x, y): (+-1, 0), (0, +-1), (+1, +1), (-1, -1)
    public static int Distance(int x1, int y1, int x2, int y2) {
        int dx = x2 - x1;
        int dy = y2 - y1;
        return Math.Max(Math.Max(Math.Abs(dx), Math.Abs(dy)), Math.Abs(dx - dy));
    }
}