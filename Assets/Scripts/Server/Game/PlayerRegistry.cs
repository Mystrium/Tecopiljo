using System.Collections.Generic;

// Who is who: links a connection key to a stable player id, so a player who came back
// is the same player (with the same units). The key is the IP address for now.
// Thread-safe: the accept thread and the receive threads both use it.
public class PlayerRegistry {
    private readonly object sync = new object();
    private readonly Dictionary<string, List<int>> idsByKey = new Dictionary<string, List<int>>();
    private readonly HashSet<int> online = new HashSet<int>();
    private int nextPlayerId = 0;

    // The player id for a new connection: the first free (offline) id of this key,
    // or a new id. Two connections with the same key at the same time are two players.
    // key == null (unknown address): always a new player that cannot be recognised later.
    public int Connect(string key, out bool returning) {
        lock (sync) {
            List<int> ids = null;

            if (key != null) {
                if (!idsByKey.TryGetValue(key, out ids)) {
                    ids = new List<int>();
                    idsByKey[key] = ids;
                }

                foreach (int id in ids) {
                    if (online.Add(id)) {
                        returning = true;
                        return id;
                    }
                }
            }

            int fresh = nextPlayerId++;
            if (ids != null) ids.Add(fresh);
            online.Add(fresh);
            returning = false;
            return fresh;
        }
    }

    // The player stays known: he can come back with the same id.
    public void Disconnect(int playerId) {
        lock (sync) {
            online.Remove(playerId);
        }
    }

    public bool IsOnline(int playerId) {
        lock (sync) {
            return online.Contains(playerId);
        }
    }
}