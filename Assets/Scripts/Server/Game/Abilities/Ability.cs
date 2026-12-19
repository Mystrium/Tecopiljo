// Everything an ability needs to do its job. Validation of the request itself
// (map exists, unit exists, it is yours, it has this ability) is already done by ServerLogic.
public class AbilityContext {
    public ServerWorld world;
    public IServerOutbox outbox;
    public NetUnit caster;
    public UnitDef casterDef;
    public UseAbilityPayload request;
}

// One ability = one class. Add it to the registry in ServerLogic.
public abstract class Ability {
    // Returns an error text (goes only to the sender) or null on success.
    // On success the ability puts the events for the clients into ctx.outbox.
    public abstract string Use(AbilityContext ctx);
}