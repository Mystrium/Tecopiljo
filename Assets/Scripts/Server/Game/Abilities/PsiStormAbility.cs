using System.Collections.Generic;
using System.Linq;

// Hits every unit in a hexagon around the target tile (all with the same damage, friends too if the
// world allows friendly fire). One event for the whole storm: the clients play one effect and apply the hits.
// The size and the damage are in AbilityDefs.
public class PsiStormAbility : Ability {
    public override string Use(AbilityContext ctx) {
        UseAbilityPayload req = ctx.request;
        NetUnit caster = ctx.caster;
        ServerWorld world = ctx.world;

        if (!world.InBounds(req.x, req.y))
            return $"Coords [{req.x}, {req.y}] out of bounds.";

        int range = ctx.casterDef.attackRange;
        int distance = HexMath.Distance(caster.x, caster.y, req.x, req.y);
        if (distance > range)
            return $"Target out of range: {range}, dist: {distance}";

        AbilityDef def = AbilityDefs.Get(AbilityId.PsiStorm);
        var hits = new List<HitResult>();

        // a copy: the dead units are removed from the world while we go through them
        foreach (NetUnit target in world.Units.ToList()) {
            if (Vision.Distance(req.x, req.y, target.x, target.y) > def.radius + Vision.Epsilon) continue;
            // if (!Combat.CanHurt(world, caster, target)) continue; // Storm deal damage to caster

            int hp = Combat.Damage(world, target, def.damage);
            hits.Add(new HitResult { targetId = target.unitId, newHp = hp });
        }

        ctx.outbox.Broadcast(NetMsg.Create(NetType.AreaAttacked, new AreaAttackedPayload {
            attackerId = caster.unitId,
            x = req.x,
            y = req.y,
            radius = def.radius,
            hits = hits.ToArray(),
        }));
        return null;
    }
}