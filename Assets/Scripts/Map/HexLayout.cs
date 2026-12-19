using UnityEngine;

// Map tile (x, y) <-> Tilemap cell. The only place that knows how the hex grid lies on the Tilemap.
public readonly struct HexLayout {
    private readonly Vector2Int offset;

    public HexLayout(Vector2Int offset) {
        this.offset = offset;
    }

    public Vector3Int ToCell(Vector2Int p) {
        return new Vector3Int(p.y + offset.y - p.x / 2, p.x + offset.x, 0);
    }

    public Vector2Int FromCell(Vector3Int cell) {
        int x = cell.y - offset.x;
        int y = cell.x - offset.y + (x / 2);

        return new Vector2Int(x, y);
    }
}