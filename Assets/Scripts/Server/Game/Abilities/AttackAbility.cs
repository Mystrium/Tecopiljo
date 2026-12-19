public class AttackAbility : Ability {
    public override string Use(AbilityContext ctx) {
        UseAbilityPayload req = ctx.request;
        NetUnit attacker = ctx.caster;
        ServerWorld world = ctx.world;

        NetUnit target = world.UnitAt(req.x, req.y);
        if (target == null)
            return $"No unit at [{req.x}, {req.y}].";

        if (attacker.unitId == target.unitId)
            return "A unit cannot attack itself.";

        if (!world.allowFriendlyFire && attacker.playerIdx == target.playerIdx)
            return "Friendly fire is not allowed.";

        int distance = HexMath.Distance(attacker.x, attacker.y, target.x, target.y);
        int attackRange = ctx.casterDef.attackRange;
        if (distance > attackRange)
            return $"Targer out of range: {attackRange}, dist: {distance}";

        target.curHealth -= ctx.casterDef.attackDamage;

        if (target.curHealth <= 0)
            world.RemoveUnit(target);

        ctx.outbox.Broadcast(NetMsg.Create(NetType.UnitAttacked, new AttackResultPayload {
            attackerId = attacker.unitId,
            targetId = target.unitId,
            newHp = target.curHealth,
        }));
        return null;
    }
}