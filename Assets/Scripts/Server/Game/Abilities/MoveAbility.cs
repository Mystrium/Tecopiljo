public class MoveAbility : Ability {
    public const int Range = 1; // TODO: use UnitDef.mobility (path finding)

    public override string Use(AbilityContext ctx) {
        UseAbilityPayload req = ctx.request;
        NetUnit unit = ctx.caster;

        string reason;
        if (!ctx.world.IsFreeLand(req.x, req.y, out reason)) {
            Log.Warn($"[Server] Move Error: {reason}");
            return reason;
        }

        int distance = HexMath.Distance(unit.x, unit.y, req.x, req.y);
        if (distance != Range) {
            Log.Warn($"[Server] Move Error: Long {distance} move.");
            return $"Long {distance} move.";
        }

        ctx.world.MoveUnit(unit, req.x, req.y);
        Log.Info($"[Server] Unit {unit.unitId} moved to [{unit.x}, {unit.y}].");

        ctx.outbox.Broadcast(NetMsg.Create(NetType.UnitMoved, new MoveUnitPayload {
            unitId = unit.unitId,
            x = unit.x,
            y = unit.y,
        }));
        return null;
    }
}