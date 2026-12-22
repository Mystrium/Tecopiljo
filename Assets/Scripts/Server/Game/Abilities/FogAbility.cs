// Throws a fog cloud on a tile for a while: nobody sees anything inside of it (the light does not
// shine through it). The cloud is a part of the world, so every player is told about it.
// The size and the duration are in AbilityDefs.
public class FogAbility : Ability {
    public override string Use(AbilityContext ctx) {
        UseAbilityPayload req = ctx.request;
        NetUnit caster = ctx.caster;

        if (!ctx.world.InBounds(req.x, req.y))
            return $"Coords [{req.x}, {req.y}] out of bounds.";

        int range = ctx.casterDef.attackRange;
        int distance = HexMath.Distance(caster.x, caster.y, req.x, req.y);
        if (distance > range)
            return $"Target out of range: {range}, dist: {distance}";

        AbilityDef def = AbilityDefs.Get(AbilityId.Fog);
        Cloud cloud = ctx.world.Clouds.Add(caster.playerIdx, req.x, req.y, def.radius, def.duration);

        ctx.outbox.Broadcast(NetMsg.Create(NetType.CloudCreated, new CloudCreatedPayload {
            id = cloud.id,
            x = cloud.x,
            y = cloud.y,
            radius = cloud.radius,
        }));
        return null;
    }
}