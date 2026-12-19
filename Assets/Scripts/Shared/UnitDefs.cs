using System.Collections.Generic;

public class UnitDef {
    public UnitType type;
    public int hp;
    public int mobility;
    public int attackDamage;
    public int attackRange;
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
                abilities = new[] { AbilityId.Move, AbilityId.Attack, AbilityId.SpawnFighter },
            },
            new UnitDef {
                type = UnitType.Fighter, hp = 120, mobility = 5, attackDamage = 25, attackRange = 1,
                abilities = new[] { AbilityId.Move, AbilityId.Attack, AbilityId.SpawnFighter },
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