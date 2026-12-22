using UnityEngine;
using UnityEngine.Tilemaps;

// The hex grid as a linear lattice: world = p0 + x * stepX + y * stepY (x, y: tile coordinates, may be fractional).
// The fog and the camera limits use it. The map is a parallelogram in the world.
public class MapLattice {
    public readonly int mapW, mapH;
    public readonly Vector2 p0, stepX, stepY;
    public readonly float det;

    public MapLattice(Tilemap tilemap, HexLayout layout, int mapW, int mapH) {
        this.mapW = mapW;
        this.mapH = mapH;

        Vector2 TileCenter(int x, int y) {
            Vector3 w = tilemap.GetCellCenterWorld(layout.ToCell(new Vector2Int(x, y)));
            return new Vector2(w.x, w.y);
        }

        // Measured far from the borders and over 2 tiles, so odd / even rows do not matter.
        Vector2 p = TileCenter(4, 4);
        stepX = (TileCenter(6, 4) - p) * 0.5f;
        stepY = (TileCenter(4, 6) - p) * 0.5f;
        p0 = p - 4f * stepX - 4f * stepY;
        det = stepX.x * stepY.y - stepY.x * stepX.y;

        if (Mathf.Abs(det) < 1e-6f)
            Debug.LogError("[Lattice] The tile grid is degenerate, the fog and the camera limits will not work.");
        else if (((TileCenter(5, 4) - p) - stepX).magnitude > 0.01f)
            Debug.LogWarning("[Lattice] The tile grid is not a regular lattice, the fog may not match the tiles.");
    }

    public Vector2 TileToWorld(float x, float y) {
        return p0 + x * stepX + y * stepY;
    }

    public Vector2 WorldToTile(Vector2 world) {
        Vector2 q = world - p0;
        return new Vector2((stepY.y * q.x - stepY.x * q.y) / det, (-stepX.y * q.x + stepX.x * q.y) / det);
    }

    // The nearest point of the map (plus `marginTiles` around it) to the world point.
    public Vector2 Clamp(Vector2 world, float marginTiles) {
        Vector2 t = WorldToTile(world);
        t.x = Mathf.Clamp(t.x, -0.5f - marginTiles, mapW - 0.5f + marginTiles);
        t.y = Mathf.Clamp(t.y, -0.5f - marginTiles, mapH - 0.5f + marginTiles);
        return TileToWorld(t.x, t.y);
    }
}