using System.Collections.Generic;

// Which key triggers which ability on the action panel (letters A..Z).
// AbilityDef.hotkey wins; the others take the first free letter of their name.
public static class Hotkeys {
    public static Dictionary<AbilityId, char> Assign(IEnumerable<AbilityId> abilities) {
        var defs = new List<AbilityDef>();
        foreach (AbilityId id in abilities) {
            AbilityDef def = AbilityDefs.Get(id);
            if (def != null) defs.Add(def);
        }

        var result = new Dictionary<AbilityId, char>();
        var used = new HashSet<char>();

        // 1. the keys that are set explicitly
        foreach (AbilityDef def in defs) {
            char key = Normalize(def.hotkey);
            if (key != '\0' && used.Add(key)) result[def.id] = key;
        }

        // 2. the others: the first free letter of the name
        foreach (AbilityDef def in defs) {
            if (result.ContainsKey(def.id) || def.name == null) continue;

            foreach (char c in def.name) {
                char key = Normalize(c);
                if (key != '\0' && used.Add(key)) {
                    result[def.id] = key;
                    break;
                }
            }
        }

        return result;
    }

    // 'a' -> 'A'; anything that is not a latin letter -> '\0'
    private static char Normalize(char c) {
        char upper = char.ToUpperInvariant(c);
        return upper >= 'A' && upper <= 'Z' ? upper : '\0';
    }
}