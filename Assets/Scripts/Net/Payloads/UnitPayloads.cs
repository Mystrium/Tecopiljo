
using System.IO;

// StartUnitRequest. The tile is only a hint, the server may choose the nearest free land.
public struct StartUnitPayload : INetPayload {
    public int x;
    public int y;

    public void Write(BinaryWriter w) {
        w.Write(x);
        w.Write(y);
    }

    public void Read(BinaryReader r) {
        x = r.ReadInt32();
        y = r.ReadInt32();
    }
}

// does not need are ignored. Always: who (unitId), what (ability), where (x, y).
// Move: the tile to go to. Attack: the tile with the target. Spawn: the tile for the new unit.
public struct UseAbilityPayload : INetPayload {
    public int unitId;

    public AbilityId ability;
    public int x;
    public int y;

    public void Write(BinaryWriter w) {
        w.Write(unitId);
        w.Write((byte)ability);
        w.Write(x);
        w.Write(y);
    }

    public void Read(BinaryReader r) {
        unitId = r.ReadInt32();
        ability = (AbilityId)r.ReadByte();
        x = r.ReadInt32();
        y = r.ReadInt32();
    }
}

// UnitMoved
public struct MoveUnitPayload : INetPayload {
    public int unitId;
    public int x;
    public int y;
    public void Write(BinaryWriter w) {
        w.Write(unitId);
        w.Write(x);
        w.Write(y);
    }

    public void Read(BinaryReader r) {
        unitId = r.ReadInt32();
        x = r.ReadInt32();
        y = r.ReadInt32();
    }
}

// UnitAttacked
public struct AttackResultPayload : INetPayload {
    public int attackerId;
    public int targetId;
    public int newHp;

    public void Write(BinaryWriter w) {
        w.Write(attackerId);
        w.Write(targetId);
        w.Write(newHp);
    }

    public void Read(BinaryReader r) {
        attackerId = r.ReadInt32();
        targetId = r.ReadInt32();
        newHp = r.ReadInt32();
    }
}

// UnitRemoved
public struct UnitRemovedPayload : INetPayload {
    public int unitId;

    public void Write(BinaryWriter w) {
        w.Write(unitId);
    }

    public void Read(BinaryReader r) {
        unitId = r.ReadInt32();
    }
}

public class TileFlashedPayload : INetPayload {
    public int x, y;

    public void Write(BinaryWriter w) {
        w.Write(x);
        w.Write(y);
    }

    public void Read(BinaryReader r) {
        x = r.ReadInt32();
        y = r.ReadInt32();
    }
}

public struct CloudCreatedPayload : INetPayload {
    public int id, x, y;
    public float radius;

    public void Write(BinaryWriter w) {
        w.Write(id);
        w.Write(x);
        w.Write(y);
        w.Write(radius);
    }

    public void Read(BinaryReader r) {
        id = r.ReadInt32();
        x = r.ReadInt32();
        y = r.ReadInt32();
        radius = r.ReadSingle();
    }
}

public struct CloudRemovedPayload : INetPayload {
    public int id;

    public void Write(BinaryWriter w) {
        w.Write(id);
    }

    public void Read(BinaryReader r) {
        id = r.ReadInt32();
    }
}

public struct HitResult {
    public int targetId;
    public int newHp; // <= 0: the unit is dead
}

// An area ability: the effect center / radius and every unit that was hit.
public struct AreaAttackedPayload : INetPayload {
    public int attackerId, x, y;
    public float radius;
    public HitResult[] hits;

    public void Write(BinaryWriter w) {
        w.Write(attackerId);
        w.Write(x);
        w.Write(y);
        w.Write(radius);

        int n = hits == null ? 0 : hits.Length;
        w.Write(n);
        for (int i = 0; i < n; i++) {
            w.Write(hits[i].targetId);
            w.Write(hits[i].newHp);
        }
    }

    public void Read(BinaryReader r) {
        attackerId = r.ReadInt32();
        x = r.ReadInt32();
        y = r.ReadInt32();
        radius = r.ReadSingle();

        int n = r.ReadInt32();
        if (n < 0 || n > 4096) n = 0; // a broken message must not allocate gigabytes
        hits = new HitResult[n];
        for (int i = 0; i < n; i++) {
            hits[i].targetId = r.ReadInt32();
            hits[i].newHp = r.ReadInt32();
        }
    }
}