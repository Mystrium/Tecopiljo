using System;
using System.Collections.Generic;

// The state of the match on the server: map, units, who got the start unit.
// No networking and no UnityEngine here, so it can be tested with plain .NET.
public class ServerWorld {
    public const int MinMapSize = 2;
    public const int MaxMapSize = 128;

    // Set to false when there is more than one player / a bot to fight with.
    public bool allowFriendlyFire = true;

    public readonly int[] landTypeCoef = new int[(int)TileLandType.MAX]{// TODO: This probably should be in MapInitPayload
        1, // Water
        5, // Hill
        2, // Desert
    };

    private LocalMap map;
    private NetUnit[,] grid; // unit by tile, for O(1) lookups
    private readonly Dictionary<int, NetUnit> units = new Dictionary<int, NetUnit>();
    // players (connection ids) that already got their start unit on the current map
    private readonly HashSet<int> playersWithStartUnit = new HashSet<int>();
    private int nextUnitId = 1;

    public bool HasMap { get { return map != null; } }
    public LocalMap Map { get { return map; } }
    public IEnumerable<NetUnit> Units { get { return units.Values; } }

    public LocalMap CreateMap(int w, int h, Random rng) {
        var newMap = new LocalMap(w, h);
        MapGenerator.Generate(newMap, landTypeCoef, rng);
        SetMap(newMap);
        return newMap;
    }

    // Also used by tests to build a map by hand. Resets all units.
    public void SetMap(LocalMap newMap) {
        map = newMap;
        grid = new NetUnit[map.w, map.h];
        units.Clear();
        playersWithStartUnit.Clear();
        nextUnitId = 1;
    }

    public NetUnit GetUnit(int id) {
        NetUnit u;
        return units.TryGetValue(id, out u) ? u : null;
    }

    public bool InBounds(int x, int y) {
        return map != null && x >= 0 && x < map.w && y >= 0 && y < map.h;
    }

    public NetUnit UnitAt(int x, int y) {
        return InBounds(x, y) ? grid[x, y] : null;
    }

    // in bounds, not water, nobody stands there
    public bool IsFreeLand(int x, int y, out string reason) {
        if (!InBounds(x, y)) {
            reason = $"Coords [{x}, {y}] out of bounds.";
            return false;
        }

        if (map.tileArr[x, y].landType == TileLandType.WATER) {
            reason = "Its water tile.";
            return false;
        }

        NetUnit occupant = grid[x, y];
        if (occupant != null) {
            reason = $"Tile [{x}, {y}] ocupied {occupant.unitId}.";
            return false;
        }

        reason = null;
        return true;
    }

    public bool FindNearestFreeLand(int x, int y, out int foundX, out int foundY) {
        int best = int.MaxValue;
        foundX = -1;
        foundY = -1;

        for (int i = 0; i < map.w; i++) {
            for (int j = 0; j < map.h; j++) {
                string reason;
                if (!IsFreeLand(i, j, out reason)) continue;

                int d = HexMath.Distance(x, y, i, j);
                if (d < best) {
                    best = d;
                    foundX = i;
                    foundY = j;
                }
            }
        }

        return best != int.MaxValue;
    }

    // false -> the player already has (or had) the start unit on this map
    public bool TryReserveStartUnit(int playerId) {
        return playersWithStartUnit.Add(playerId);
    }

    public void ReleaseStartUnit(int playerId) {
        playersWithStartUnit.Remove(playerId);
    }

    // The caller has already checked that the tile is free land.
    public NetUnit AddUnit(UnitType type, int owner, int x, int y) {
        UnitDef def = UnitDefs.Get(type);
        if (def == null) throw new ArgumentException("Unknown unit type: " + type);

        var unit = new NetUnit(nextUnitId++, type, owner, x, y, def.hp, def.mobility);
        units.Add(unit.unitId, unit);
        grid[x, y] = unit;
        return unit;
    }

    public void MoveUnit(NetUnit unit, int x, int y) {
        grid[unit.x, unit.y] = null;
        unit.x = x;
        unit.y = y;
        grid[x, y] = unit;
    }

    public void RemoveUnit(NetUnit unit) {
        units.Remove(unit.unitId);
        if (grid != null && grid[unit.x, unit.y] == unit) grid[unit.x, unit.y] = null;
    }

    // Returns the removed units (to tell the clients).
    public List<NetUnit> RemoveUnitsOf(int playerId) {
        var removed = new List<NetUnit>();
        foreach (var u in units.Values) {
            if (u.playerIdx == playerId) removed.Add(u);
        }

        foreach (var u in removed) RemoveUnit(u);
        return removed;
    }
}