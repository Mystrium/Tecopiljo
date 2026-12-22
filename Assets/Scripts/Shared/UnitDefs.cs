using System.Collections.Generic;

public class UnitDef {
    public UnitType type;
    public int hp;
    public int mobility;
    public int attackDamage;
    public int attackRange;
    public float visionRadius = 0.7f; // how far the unit lights the map (tile steps from its center)
    public AbilityId[] abilities; // the order is the order of the buttons

    public bool Has(AbilityId id) {
        for (int i = 0; i < abilities.Length; i++)
            if (abilities[i] == id) return true;
        return false;
    }
}

// Static table of unit stats. New unit = one more enum value in UnitType + one row here
// (+ a prefab named like the enum value on the client).
public static class UnitDefs {
    private static readonly Dictionary<UnitType, UnitDef> table = Build();

    private static Dictionary<UnitType, UnitDef> Build() {
        var list = new List<UnitDef> {
            new UnitDef {
                type = UnitType.Worker, hp = 100, mobility = 3, attackDamage = 25, attackRange = 1,
                abilities = new[] { AbilityId.Move, AbilityId.Attack, AbilityId.BuildBarracks },
            },
            new UnitDef {
                type = UnitType.Fighter, hp = 120, mobility = 5, attackDamage = 25, attackRange = 1,
                abilities = new[] { AbilityId.Move, AbilityId.Attack },
            },
            new UnitDef {
                type = UnitType.Archer, hp = 70, mobility = 4, attackDamage = 20, attackRange = 3,
                abilities = new[] { AbilityId.Move, AbilityId.Attack },
            },
            // The light carrier: weak, does not fight, but lights a big area around itself.
            new UnitDef {
                type = UnitType.Firefly, hp = 40, mobility = 5, attackDamage = 0, attackRange = 3, visionRadius = 2f,
                abilities = new[] { AbilityId.Move, AbilityId.Flash, AbilityId.Fog, AbilityId.SpawnPsion },
            },
            // A building: does not move and does not attack, only produces units.
            new UnitDef {
                type = UnitType.Barracks, hp = 200, mobility = 0, attackDamage = 0, attackRange = 0,
                abilities = new[] { AbilityId.SpawnWorker, AbilityId.SpawnFighter, AbilityId.SpawnArcher, AbilityId.SpawnFirefly },
            },
            // The caster of the area ability: weak, hits a whole hexagon from a distance.
            new UnitDef {
                type = UnitType.Psion, hp = 60, mobility = 4, attackDamage = 0, attackRange = 4,
                abilities = new[] { AbilityId.Move, AbilityId.PsiStorm },
            },
        };

        var result = new Dictionary<UnitType, UnitDef>();
        foreach (var def in list) result.Add(def.type, def);
        return result;
    }

    // null if the type is unknown
    public static UnitDef Get(UnitType type) {
        UnitDef def;
        return table.TryGetValue(type, out def) ? def : null;
    }
}