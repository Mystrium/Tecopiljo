using System;
using System.Collections.Generic;

// Game rules on the server. Takes a request and answers through the outbox.
// No sockets and no UnityEngine, so it is tested with plain `dotnet test`.
public class ServerLogic {
    public readonly ServerWorld world = new ServerWorld();

    private readonly Random rng;

    // returns an error text (goes only to the sender) or null if everything is fine
    private delegate string RequestHandler(int senderId, NetMsg msg, IServerOutbox outbox);

    private readonly Dictionary<NetType, RequestHandler> handlers;
    private readonly Dictionary<AbilityId, Ability> abilities;

    public ServerLogic() : this(new Random()) {}

    public ServerLogic(Random rng) {
        this.rng = rng;

        // One line per request type.
        handlers = new Dictionary<NetType, RequestHandler> {
            { NetType.MapInitRequest,   HandleMapInit },
            { NetType.StartUnitRequest, HandleStartUnit },
            { NetType.UseAbilityRequest, HandleUseAbility },
        };

        // One line per ability kind.
        abilities = new Dictionary<AbilityId, Ability> {
            { AbilityId.Move,   new MoveAbility() },
            { AbilityId.Attack, new AttackAbility() },
            { AbilityId.Flash,  new FlashAbility() },
            { AbilityId.Fog,    new FogAbility() },
            { AbilityId.PsiStorm, new PsiStormAbility() },
        };

        // Every spawn ability from the table works with the same class.
        foreach (AbilityDef def in AbilityDefs.All) {
            if (def.spawnType != UnitType.NULL)
                abilities[def.id] = new SpawnAbility(def.spawnType);
        }
    }

    private readonly List<Cloud> expiredClouds = new List<Cloud>();

    // The clock of the server world: the host calls it every frame.
    public void Tick(float dt, IServerOutbox outbox) {
        if (!world.HasMap) return;

        world.Clouds.Tick(dt, expiredClouds);
        foreach (Cloud c in expiredClouds)
            outbox.Broadcast(NetMsg.Create(NetType.CloudRemoved, new CloudRemovedPayload { id = c.id }));
    }

    public void ProcessRequest(int senderId, NetMsg msg, IServerOutbox outbox) {
        NetType type = msg.header.type;
        string error;

        RequestHandler handler;
        if (!handlers.TryGetValue(type, out handler)) {
            Log.Warn($"[Server] Unknown message type: {type}");
            error = $"Unknown message type: {type}";
        } else {
            try {
                error = handler(senderId, msg, outbox);
            } catch (Exception ex) {
                Log.Error($"[Server] Помилка обробки: {ex.Message}");
                error = "Server failed to process the request.";
            }
        }

        if (error != null)
            outbox.SendTo(senderId, NetMsg.Create(NetType.Error, new ErrorPayload { message = error }));
    }

    // A new client connected. If the match is already running, he gets the map and all
    // living units (only him), so he can join at any moment.
    public void OnPlayerConnected(int playerId, IServerOutbox outbox) {
        if (!world.HasMap) return;

        outbox.SendTo(playerId, NetMsg.Create(NetType.MapCreated, new MapPayload { map = world.Map }));

        var units = new List<NetUnit>(world.Units);
        units.Sort((a, b) => a.unitId.CompareTo(b.unitId));
        foreach (NetUnit unit in units) {
            outbox.SendTo(playerId, NetMsg.Create(NetType.UnitSpawned, unit));
        }

        // the clouds that are in the air now
        foreach (Cloud c in world.Clouds.All) {
            outbox.SendTo(playerId, NetMsg.Create(NetType.CloudCreated, new CloudCreatedPayload {
                id = c.id, x = c.x, y = c.y, radius = c.radius,
            }));
        }
    }

    private string HandleMapInit(int senderId, NetMsg msg, IServerOutbox outbox) {
        var mapInit = msg.Read<MapInitPayload>();
        world.Clouds.Clear();

        if (world.HasMap)
            return "Map is already created.";

        if (mapInit.w < ServerWorld.MinMapSize || mapInit.w > ServerWorld.MaxMapSize ||
            mapInit.h < ServerWorld.MinMapSize || mapInit.h > ServerWorld.MaxMapSize)
            return $"Map size must be {ServerWorld.MinMapSize}..{ServerWorld.MaxMapSize}.";

        Log.Info("[Server] Generating map: (" + mapInit.w + ":" + mapInit.h + ")");
        LocalMap map = world.CreateMap(mapInit.w, mapInit.h, rng);

        outbox.Broadcast(NetMsg.Create(NetType.MapCreated, new MapPayload { map = map }));
        return null;
    }

    // player render map -> player wonts start unit -> send pos by sector -> server spawns the unit, broadcast unit data -> all players render unit
    // One worker per player. The tile from the client is only a hint,
    // if it is water / occupied the nearest free land tile is used.
    private string HandleStartUnit(int senderId, NetMsg msg, IServerOutbox outbox) {
        if (!world.HasMap)
            return "Map is not created yet.";

        var req = msg.Read<StartUnitPayload>();

        // A returning player already has his units (the snapshot gave them back): nothing to do.
        if (!world.TryReserveStartUnit(senderId)) {
            Log.Info($"[Server] Player {senderId} already has a start unit, request ignored.");
            return null;
        }

        int spawnX = req.x;
        int spawnY = req.y;

        string reason;
        if (!world.IsFreeLand(spawnX, spawnY, out reason)) {
            int freeX, freeY;
            if (!world.FindNearestFreeLand(spawnX, spawnY, out freeX, out freeY)) {
                world.ReleaseStartUnit(senderId);
                return "No free land tile for the start unit.";
            }

            spawnX = freeX;
            spawnY = freeY;
        }

        NetUnit unit = world.AddUnit(UnitType.Worker, senderId, spawnX, spawnY);
        outbox.Broadcast(NetMsg.Create(NetType.UnitSpawned, unit));
        return null;
    }

    // Move, Attack, Spawn... All of them come here; the ability class does the rest.
    private string HandleUseAbility(int senderId, NetMsg msg, IServerOutbox outbox) {
        if (!world.HasMap)
            return "Map is not created yet.";

        var req = msg.Read<UseAbilityPayload>();

        NetUnit caster = world.GetUnit(req.unitId);
        if (caster == null)
            return $"Unit {req.unitId} not found.";

        // the owner is the sender, nothing from the client is trusted
        if (caster.playerIdx != senderId)
            return "It is not your unit.";

        UnitDef casterDef = UnitDefs.Get(caster.type);
        if (casterDef == null || !casterDef.Has(req.ability))
            return "This unit cannot use this ability.";

        Ability ability;
        if (!abilities.TryGetValue(req.ability, out ability))
            return $"Ability {req.ability} is not implemented.";

        return ability.Use(new AbilityContext {
            world = world,
            outbox = outbox,
            caster = caster,
            casterDef = casterDef,
            request = req,
        });
    }
}