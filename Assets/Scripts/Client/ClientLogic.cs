using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Mathematics;
using UnityEngine;
using System;

public class ClientLogic : IDisposable {
    private readonly ClientConnection connection;
    private readonly MapManager mapRenderer;
    private readonly Dictionary<NetType, Action<NetMsg>> handlers;

    private int localPlayerId = -1;
    private bool autoSpawnInitialWorker = true;

    public int LocalPlayerId => localPlayerId;
    public bool IsConnected => connection.IsConnected;

    public event Action OnConnected;
    public event Action OnDisconnected;
    public event Action<string> OnServerError;

    public ClientLogic(MapManager mapper, ClientConnection existingConnection = null) {
        mapRenderer = mapper ?? throw new ArgumentNullException(nameof(mapper));
        connection = existingConnection ?? new ClientConnection();

        handlers = new Dictionary<NetType, Action<NetMsg>> {
            { NetType.Welcome,            RecvWelcome },
            { NetType.PlayerJoined,       RecvPlayerJoined },
            { NetType.PlayerDisconnected, RecvPlayerDisconnected },
            { NetType.MapCreated,         RecvMapCreated },
            { NetType.UnitSpawned,        RecvUnitSpawned },
            { NetType.UnitMoved,          RecvUnitMoved },
            { NetType.UnitAttacked,       RecvUnitAttacked },
            { NetType.UnitRemoved,        RecvUnitRemoved },
            { NetType.TileFlashed,        RecvTileFlashed },
            { NetType.CloudCreated,       RecvCloudCreated },
            { NetType.CloudRemoved,       RecvCloudRemoved },
            { NetType.AreaAttacked,       RecvAreaAttacked },
            { NetType.Error,              RecvError },
        };

        connection.OnConnected += HandleConnected;
        connection.OnDisconnected += HandleDisconnected;
        connection.OnMessageReceived += HandleServerMessage;

        mapRenderer.OnAbilityIntent += RequestAbility;
    }

    public Task<bool> ConnectAsync(string host, int port, int connectTimeoutMs = 8000) {
        return connection.ConnectAsync(host, port, connectTimeoutMs);
    }

    public void Disconnect() {
        connection.Disconnect();
    }

    public void RequestMap(int w, int h) {
        Send(NetType.MapInitRequest, new MapInitPayload { w = w, h = h });
    }

    // Intent from the UI (only for the units of the local player).
    public void RequestAbility(int unitId, AbilityId ability, Vector2Int tile, int player) {
        if (localPlayerId == -1 || player != localPlayerId) return;

        UseAbility(unitId, ability, tile);
    }

    public void UseAbility(int unitId, AbilityId ability, Vector2Int tile) {
        Send(NetType.UseAbilityRequest, new UseAbilityPayload {
            unitId = unitId,
            ability = ability,
            x = tile.x,
            y = tile.y
        });
    }

    private void Send<T>(NetType type, T payload) where T : INetPayload {
        connection.Send(NetMsg.Create(type, payload));
    }

    private void HandleConnected() {
        OnConnected?.Invoke();
    }

    private void HandleDisconnected() {
        localPlayerId = -1;
        OnDisconnected?.Invoke();
    }

    private void HandleServerMessage(NetMsg msg) {
        if (!handlers.TryGetValue(msg.header.type, out Action<NetMsg> handler)) {
            Debug.LogWarning($"[ClientGame] Unknown server message type: {msg.header.type}");
            return;
        }

        try {
            handler(msg);
        }
        catch (Exception ex) {
            Debug.LogError($"[ClientGame] Error processing {msg.header.type}: {ex.Message}");
        }
    }

    // ---- server events ----

    private void RecvWelcome(NetMsg msg) {
        localPlayerId = msg.Read<PlayerPayload>().playerId;
        Debug.Log($"[ClientGame] Welcome, my player id = {localPlayerId}");
        mapRenderer.SetLocalPlayer(localPlayerId); // the fog shows the map through the eyes of this player
    }

    private void RecvPlayerJoined(NetMsg msg) {
        Debug.Log($"[ClientGame] Player {msg.Read<PlayerPayload>().playerId} joined");
    }

    private void RecvPlayerDisconnected(NetMsg msg) {
        Debug.Log($"[ClientGame] Player {msg.Read<PlayerPayload>().playerId} disconnected");
    }

    private void RecvMapCreated(NetMsg msg) {
        var mapIn = msg.Read<MapPayload>();
        mapRenderer.RenderMap(mapIn);

        if (autoSpawnInitialWorker) {
            autoSpawnInitialWorker = false; // the server accepts only one start unit per player
            SpawnInitialWorkerInSector(mapIn.map);
        }
    }

    private void RecvUnitSpawned(NetMsg msg) {
        mapRenderer.RenderUnit(msg.Read<NetUnit>());
    }

    private void RecvUnitMoved(NetMsg msg) {
        var moveData = msg.Read<MoveUnitPayload>();
        mapRenderer.MoveUnitVisual(moveData.unitId, moveData.x, moveData.y);
    }

    private void RecvUnitAttacked(NetMsg msg) {
        var attackRes = msg.Read<AttackResultPayload>();
        mapRenderer.AttackUnit(attackRes.attackerId, attackRes.targetId, attackRes.newHp);
    }

    private void RecvTileFlashed(NetMsg msg) {
        TileFlashedPayload f = msg.Read<TileFlashedPayload>();
        AbilityDef def = AbilityDefs.Get(AbilityId.Flash);
        mapRenderer.FlashTile(f.x, f.y, def.radius, def.duration);
    }

    private void RecvCloudCreated(NetMsg msg) {
        CloudCreatedPayload c = msg.Read<CloudCreatedPayload>();
        mapRenderer.AddCloud(c.id, c.x, c.y, c.radius);
    }

    private void RecvCloudRemoved(NetMsg msg) {
        mapRenderer.RemoveCloud(msg.Read<CloudRemovedPayload>().id);
    }

    private void RecvAreaAttacked(NetMsg msg) {
        AreaAttackedPayload a = msg.Read<AreaAttackedPayload>();

        mapRenderer.PlayStorm(a.x, a.y, a.radius);
        foreach (HitResult h in a.hits)
            mapRenderer.AttackUnit(a.attackerId, h.targetId, h.newHp); // the same path as an ordinary hit
    }

    private void RecvUnitRemoved(NetMsg msg) {
        mapRenderer.RemoveUnit(msg.Read<UnitRemovedPayload>().unitId);
    }

    private void RecvError(NetMsg msg) {
        var errData = msg.Read<ErrorPayload>();
        Debug.LogWarning($"[Server Error] {errData.message}");
        OnServerError?.Invoke(errData.message);
    }

    private void SpawnInitialWorkerInSector(LocalMap map) {
        if (map == null || localPlayerId == -1) return;

        int2 sec = GetMapSector(localPlayerId);
        int sectorWidth = Mathf.Max(1, map.w / 3);
        int sectorHeight = Mathf.Max(1, map.h / 3);

        int minX = Mathf.Clamp(sec.x * sectorWidth, 0, map.w - 1);
        int maxX = Mathf.Clamp((sec.x + 1) * sectorWidth, minX + 1, map.w);

        int minY = Mathf.Clamp(sec.y * sectorHeight, 0, map.h - 1);
        int maxY = Mathf.Clamp((sec.y + 1) * sectorHeight, minY + 1, map.h);

        var pos = new Vector2Int(
            UnityEngine.Random.Range(minX, maxX),
            UnityEngine.Random.Range(minY, maxY)
        );

        Send(NetType.StartUnitRequest, new StartUnitPayload { x = pos.x, y = pos.y });
    }

    private static int2 GetMapSector(int playerId) {
        return playerId switch {
            0 => new int2(0, 0),
            1 => new int2(2, 2),
            2 => new int2(0, 2),
            3 => new int2(2, 0),
            4 => new int2(0, 1),
            5 => new int2(2, 1),
            6 => new int2(1, 0),
            7 => new int2(1, 2),
            _ => new int2(1, 1)
        };
    }

    public void Dispose() {
        mapRenderer.OnAbilityIntent -= RequestAbility;

        connection.OnConnected -= HandleConnected;
        connection.OnDisconnected -= HandleDisconnected;
        connection.OnMessageReceived -= HandleServerMessage;

        connection.Dispose();
    }
}