using System.Collections.Generic;

// Wire id of an ability. Add a new one at the end, never renumber (it goes over the network).
public enum AbilityId : byte {
    None = 0,
    Move = 1,
    Attack = 2,
    SpawnFighter = 3,
    SpawnWorker = 4,
    SpawnArcher = 5,
    BuildBarracks = 6,
    SpawnFirefly = 7,
    Flash = 8,
    Fog = 9,
    PsiStorm = 10,
    SpawnPsion = 11,
}

// What the player has to pick for the ability (the UI uses it to choose the targeting mode).
public enum AbilityTarget : byte {
    Tile,
    Unit,
    Any
}

public class AbilityDef {
    public AbilityId id;
    public string name;          // button text
    public AbilityTarget target;
    public UnitType spawnType;   // != NULL -> the ability spawns this unit on a free tile next to the caster
    public float radius;   // Flash: how far the light reaches (tile steps)
    public float duration;
    public int damage;   // area abilities (Psi Storm)
    public char hotkey;
}

// Static table of all abilities. Used by the server (validation) and by the client (buttons).
// New spawn ability = one more row here + one row in UnitDefs.abilities of the unit that can use it.
public static class AbilityDefs {
    private static readonly Dictionary<AbilityId, AbilityDef> table = Build();

    private static Dictionary<AbilityId, AbilityDef> Build() {
        var list = new List<AbilityDef> {
            new AbilityDef { id = AbilityId.Move,         hotkey = 'M', name = "Move",          target = AbilityTarget.Tile },
            new AbilityDef { id = AbilityId.Attack,       hotkey = 'A', name = "Attack",        target = AbilityTarget.Unit },
            new AbilityDef { id = AbilityId.SpawnFighter, hotkey = 'Q', name = "Spawn Fighter", target = AbilityTarget.Tile, spawnType = UnitType.Fighter },
            new AbilityDef { id = AbilityId.SpawnWorker,  hotkey = 'W', name = "Spawn Worker",  target = AbilityTarget.Tile, spawnType = UnitType.Worker },
            new AbilityDef { id = AbilityId.SpawnArcher,  hotkey = 'E', name = "Spawn Archer",  target = AbilityTarget.Tile, spawnType = UnitType.Archer },
            new AbilityDef { id = AbilityId.SpawnFirefly, hotkey = 'R', name = "Spawn Firefly", target = AbilityTarget.Tile, spawnType = UnitType.Firefly },
            new AbilityDef { id = AbilityId.SpawnPsion,   hotkey = 'P', name = "Spawn Psion",   target = AbilityTarget.Tile, spawnType = UnitType.Psion },
            new AbilityDef { id = AbilityId.BuildBarracks,hotkey = 'B', name = "Build Barracks",target = AbilityTarget.Tile, spawnType = UnitType.Barracks },
            new AbilityDef { id = AbilityId.Flash,        hotkey = 'F', name = "Flash",         target = AbilityTarget.Any, radius = 1.3f, duration = 1f },
            new AbilityDef { id = AbilityId.Fog,          hotkey = 'G', name = "Fog",           target = AbilityTarget.Any, radius = 2.3f, duration = 8f },
            new AbilityDef { id = AbilityId.PsiStorm,     hotkey = 'S', name = "Psi Storm",     target = AbilityTarget.Any, radius = 1.3f, damage = 30 },
        };

        var result = new Dictionary<AbilityId, AbilityDef>();
        foreach (var def in list) result.Add(def.id, def);
        return result;
    }

    public static IEnumerable<AbilityDef> All {
        get { return table.Values; }
    }

    // null if the id is unknown
    public static AbilityDef Get(AbilityId id) {
        AbilityDef def;
        return table.TryGetValue(id, out def) ? def : null;
    }

    // The ability that spawns this unit type (None if there is no such ability).
    public static AbilityId SpawnAbilityFor(UnitType type) {
        foreach (var def in table.Values) {
            if (def.spawnType != UnitType.NULL && def.spawnType == type) return def.id;
        }
        return AbilityId.None;
    }
}