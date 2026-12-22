// The common rules of hurting a unit: the usual attack and the area abilities use the same code.
public static class Combat {
    // A unit never hurts itself; friendly fire is the rule of the world.
    public static bool CanHurt(ServerWorld world, NetUnit attacker, NetUnit target) {
        if (attacker.unitId == target.unitId) return false;
        return world.allowFriendlyFire || attacker.playerIdx != target.playerIdx;
    }

    // Takes the hp; a dead unit is removed from the world. Returns the new hp (<= 0: dead).
    public static int Damage(ServerWorld world, NetUnit target, int damage) {
        target.curHealth -= damage;
        if (target.curHealth <= 0) world.RemoveUnit(target);
        return target.curHealth;
    }
}