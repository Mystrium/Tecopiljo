// Lights a tile for a moment (the Firefly scouts the territory). The server only checks that the
// player may do it and tells THE OWNER about it: the enemy must not learn where the player looks.
// How long it shines and how far the light reaches is in AbilityDefs (the client uses it).
public class FlashAbility : Ability {
    public override string Use(AbilityContext ctx) {
        UseAbilityPayload req = ctx.request;
        NetUnit caster = ctx.caster;

        if (!ctx.world.InBounds(req.x, req.y))
            return $"Coords [{req.x}, {req.y}] out of bounds.";

        // The range of the targeted abilities of a unit is its attackRange (for now).
        int range = ctx.casterDef.attackRange;
        int distance = HexMath.Distance(caster.x, caster.y, req.x, req.y);
        if (distance > range)
            return $"Target out of range: {range}, dist: {distance}";

        ctx.outbox.SendTo(caster.playerIdx, NetMsg.Create(NetType.TileFlashed, new TileFlashedPayload {
            x = req.x,
            y = req.y,
        }));
        return null;
    }
}