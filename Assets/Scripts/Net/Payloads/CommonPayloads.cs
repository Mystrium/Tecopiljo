using System.IO;

public struct ErrorPayload : INetPayload {
    public string message;

    public void Write(BinaryWriter w) {
        w.Write(message ?? "Unknown Error");
    }

    public void Read(BinaryReader r) {
        message = r.ReadString();
    }
}

// Welcome (to the new client only), PlayerJoined, PlayerDisconnected
public struct PlayerPayload : INetPayload {
    public int playerId;

    public void Write(BinaryWriter w) {
        w.Write(playerId);
    }

    public void Read(BinaryReader r) {
        playerId = r.ReadInt32();
    }
}