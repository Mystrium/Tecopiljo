
using System.IO;

// MapInitRequest
public struct MapInitPayload : INetPayload {
    public int w;
    public int h;

    public void Write(BinaryWriter writer) {
        writer.Write(w);
        writer.Write(h);
    }

    public void Read(BinaryReader reader) {
        w = reader.ReadInt32();
        h = reader.ReadInt32();
    }
}

// MapCreated
public struct MapPayload : INetPayload {
    public LocalMap map;

    public void Write(BinaryWriter writer) {
        LocalMap.Pack(writer, map);
    }

    public void Read(BinaryReader reader) {
        map = LocalMap.Unpack(reader);
    }
}