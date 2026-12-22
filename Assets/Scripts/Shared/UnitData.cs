using System.IO;

public enum UnitType : byte {
    NULL = 0,
    Worker = 1,
    Fighter = 2,
    Barracks = 3,
    Archer = 4,
    Firefly = 5,
    Psion = 6,
}

public class NetUnit : INetPayload {
    public int unitId;
    public UnitType type;
    public int playerIdx;

    public int x;
    public int y;

    public int curHealth;
    public int curMobility;

    public NetUnit(int id, UnitType type, int player, int x, int y, int maxHealth, int maxMobility) {
        this.unitId = id;
        this.type = type;
        this.playerIdx = player;
        this.x = x;
        this.y = y;
        this.curHealth = maxHealth;
        this.curMobility = maxMobility;
    }

    public NetUnit() {}

    public void Write(BinaryWriter w) {
        w.Write((byte)type);
        w.Write(unitId);
        w.Write(playerIdx);
        w.Write(x);
        w.Write(y);
        w.Write(curHealth);
        w.Write(curMobility);
    }

    public void Read(BinaryReader r) {
        type = (UnitType)r.ReadByte();
        unitId = r.ReadInt32();
        playerIdx = r.ReadInt32();
        x = r.ReadInt32();
        y = r.ReadInt32();
        curHealth = r.ReadInt32();
        curMobility = r.ReadInt32();
    }
}