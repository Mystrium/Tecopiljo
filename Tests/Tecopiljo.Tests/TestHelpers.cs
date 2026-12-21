using System;
using System.Collections.Generic;
using System.Linq;

// Collects what the server logic wants to send.
public class FakeOutbox : IServerOutbox {
    public readonly List<NetMsg> broadcasts = new List<NetMsg>();
    public readonly List<KeyValuePair<int, NetMsg>> direct = new List<KeyValuePair<int, NetMsg>>();

    public void Broadcast(NetMsg msg) { broadcasts.Add(msg); }
    public void SendTo(int connId, NetMsg msg) { direct.Add(new KeyValuePair<int, NetMsg>(connId, msg)); }

    public List<NetMsg> Broadcasts(NetType type) {
        return broadcasts.Where(m => m.header.type == type).ToList();
    }

    // the last error that was sent to this connection (null if none)
    public string LastError(int connId) {
        var errors = direct.Where(d => d.Key == connId && d.Value.header.type == NetType.Error).ToList();
        return errors.Count == 0 ? null : errors.Last().Value.Read<ErrorPayload>().message;
    }

    public int ErrorCount() {
        return direct.Count(d => d.Value.header.type == NetType.Error);
    }
}

// A match on a flat hill map. Players are connection ids (0, 1, ...).
public class Game {
    public readonly ServerLogic logic = new ServerLogic(new Random(1));
    public readonly FakeOutbox outbox = new FakeOutbox();
    public ServerWorld World { get { return logic.world; } }

    public Game(int w = 8, int h = 8) {
        var map = new LocalMap(w, h);
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                map.tileArr[x, y].landType = TileLandType.HILL;
        logic.world.SetMap(map);
    }

    public void Send<T>(int sender, NetType type, T payload) where T : INetPayload {
        logic.ProcessRequest(sender, NetMsg.Create(type, payload), outbox);
    }

    public NetUnit Start(int player, int x, int y) {
        Send(player, NetType.StartUnitRequest, new StartUnitPayload { x = x, y = y });
        return World.Units.LastOrDefault(u => u.playerIdx == player);
    }

    public NetUnit Place(UnitType type, int player, int x, int y) {
        return World.AddUnit(type, player, x, y);
    }

    // attack = use the ability on the tile where the target stands
    public void Attack(int sender, NetUnit attacker, NetUnit target) {
        Use(sender, attacker.unitId, AbilityId.Attack, target.x, target.y);
    }

    public void Use(int sender, int unitId, AbilityId ability, int x = 0, int y = 0) {
        Send(sender, NetType.UseAbilityRequest, new UseAbilityPayload {
            unitId = unitId, ability = ability, x = x, y = y
        });
    }
}