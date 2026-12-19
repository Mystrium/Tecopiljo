// Spawns a unit on a free tile next to the caster. One class for all spawn abilities:
// the unit type comes from AbilityDef.spawnType.
public class SpawnAbility : Ability {
    private readonly UnitType spawnType;

    public SpawnAbility(UnitType spawnType) {
        this.spawnType = spawnType;
    }

    public override string Use(AbilityContext ctx) {
        UseAbilityPayload req = ctx.request;
        NetUnit spawner = ctx.caster;

        string reason;
        if (!ctx.world.IsFreeLand(req.x, req.y, out reason)) {
            Log.Warn($"[Server] Spawn Error: {reason}");
            return reason;
        }

        int distance = HexMath.Distance(spawner.x, spawner.y, req.x, req.y);
        if (distance != 1) { // TODO: spawn range in AbilityDef
            Log.Warn($"[Server] Spawn Error: Long {distance} move.");
            return $"Long {distance} move.";
        }

        NetUnit unit = ctx.world.AddUnit(spawnType, spawner.playerIdx, req.x, req.y);
        ctx.outbox.Broadcast(NetMsg.Create(NetType.UnitSpawned, unit));
        return null;
    }
}