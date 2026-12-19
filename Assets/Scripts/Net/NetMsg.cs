using System.IO;

public struct NetMsgHeader {
    // uint size (4) + int type (4). Do not use Marshal.SizeOf for this.
    public const int Size = 8;
    public const uint MaxPayloadSize = 16 * 1024 * 1024;

    public uint size;
    public NetType type;

    public static byte[] Pack(NetMsgHeader head) {
        using (MemoryStream ms = new MemoryStream())
        using (BinaryWriter writer = new BinaryWriter(ms)) {
            writer.Write(head.size);
            writer.Write((int)head.type);
            return ms.ToArray();
        }
    }

    // false -> the header is invalid (too big payload), the connection should be closed.
    public static bool TryUnpack(byte[] data, out NetMsgHeader head) {
        using (MemoryStream ms = new MemoryStream(data))
        using (BinaryReader reader = new BinaryReader(ms)) {
            head = new NetMsgHeader {
                size = reader.ReadUInt32(),
                type = (NetType)reader.ReadInt32()
            };
        }
        return head.size <= MaxPayloadSize;
    }
}

// Every message body implements this: it describes its own binary layout, once.
public interface INetPayload {
    void Write(BinaryWriter w);
    void Read(BinaryReader r);
}

public static class NetPayload {
    public static byte[] Pack<T>(T payload) where T : INetPayload {
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms)) {
            payload.Write(w);
            w.Flush();
            return ms.ToArray();
        }
    }

    public static T Unpack<T>(byte[] data) where T : INetPayload, new() {
        var result = new T();
        using (var ms = new MemoryStream(data))
        using (var r = new BinaryReader(ms)) {
            result.Read(r);
        }
        return result;
    }
}

public struct NetMsg {
    public NetMsgHeader header;
    public byte[] payload;

    // message without a body
    public static NetMsg Create(NetType type) {
        return FromBytes(type, new byte[0]);
    }

    public static NetMsg Create<T>(NetType type, T payload) where T : INetPayload {
        return FromBytes(type, NetPayload.Pack(payload));
    }

    private static NetMsg FromBytes(NetType type, byte[] data) {
        return new NetMsg {
            header = new NetMsgHeader { type = type, size = (uint)data.Length },
            payload = data,
        };
    }

    public T Read<T>() where T : INetPayload, new() {
        return NetPayload.Unpack<T>(payload);
    }

    // header + payload in one buffer (one write to the socket)
    public static byte[] Pack(NetMsg msg) {
        byte[] data = msg.payload ?? new byte[0];
        msg.header.size = (uint)data.Length;

    using (MemoryStream ms = new MemoryStream())
        using (BinaryWriter writer = new BinaryWriter(ms)) {
            writer.Write(NetMsgHeader.Pack(msg.header));
            writer.Write(data);
            return ms.ToArray();
        }
    }
}
