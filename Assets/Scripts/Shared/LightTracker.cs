using System;
using System.Collections.Generic;

// One light of the fog. Everything is in TILE coordinates (a float tile position), so the distance
// of the game logic and the shape of the light on the screen are the same thing.
public class FogLight {
    public int key;
    public float x, y, radius;                    // what is drawn now
    public float targetX, targetY, targetRadius;  // where it is going
    public float timeLeft = -1f;                  // < 0: shines until it is removed
    public bool removing;                         // shrinking, will disappear
}

// The lights of the fog and their smooth movement. No UnityEngine, so it is tested with plain `dotnet test`.
//   Set        a light of a unit (key = unit id): it follows the unit and grows from nothing
//   SetTimed   a light that goes out by itself (the Flash ability)
//   Remove     the light shrinks and disappears
public class LightTracker {
    private const float Done = 0.002f; // closer than this to the target = arrived

    private readonly Dictionary<int, FogLight> byKey = new Dictionary<int, FogLight>();
    private readonly List<FogLight> list = new List<FogLight>();
    private bool targetsChanged;

    // How fast the lights approach their targets (1 / second). 12 = about a fifth of a second.
    public float speed = 12f;

    public IReadOnlyList<FogLight> Lights { get { return list; } }

    public void Set(int key, float x, float y, float radius) {
        Put(key, x, y, radius);
    }

    public void SetTimed(int key, float x, float y, float radius, float seconds) {
        FogLight l = Put(key, x, y, radius);
        l.timeLeft = seconds;
    }

    public void Remove(int key) {
        FogLight l;
        if (byKey.TryGetValue(key, out l) && !l.removing) BeginRemove(l);
    }

    public void Clear() {
        byKey.Clear();
        list.Clear();
        targetsChanged = false;
    }

    // Moves the lights towards their targets. true -> something changed (the picture must be redrawn).
    public bool Update(float dt) {
        bool changed = false;
        float k = 1f - (float)Math.Exp(-speed * dt);

        for (int i = list.Count - 1; i >= 0; i--) {
            FogLight l = list[i];

            if (l.timeLeft >= 0f && !l.removing) {
                l.timeLeft -= dt;
                if (l.timeLeft <= 0f) BeginRemove(l);
            }

            changed |= Approach(ref l.x, l.targetX, k);
            changed |= Approach(ref l.y, l.targetY, k);
            changed |= Approach(ref l.radius, l.targetRadius, k);

            if (l.removing && l.radius <= Done) {
                list.RemoveAt(i);
                byKey.Remove(l.key);
                changed = true;
            }
        }

        return changed;
    }

    // true once after the lights that matter for the game logic changed (a new / removed light,
    // another tile or radius, a flash that went out). Not for the smooth movement.
    public bool ConsumeTargetsChanged() {
        bool result = targetsChanged;
        targetsChanged = false;
        return result;
    }

    // The lights as the game logic sees them: where they are going, not where they are drawn.
    // A light that is going out does not count.
    public void GetTargets(List<VisionSource> into) {
        into.Clear();

        foreach (FogLight l in list) {
            if (l.removing) continue;

            into.Add(new VisionSource {
                x = (int)Math.Round(l.targetX),
                y = (int)Math.Round(l.targetY),
                radius = l.targetRadius,
            });
        }
    }

    private FogLight Put(int key, float x, float y, float radius) {
        FogLight l;
        if (!byKey.TryGetValue(key, out l)) {
            l = new FogLight { key = key, x = x, y = y, radius = 0f };
            byKey[key] = l;
            list.Add(l);
            targetsChanged = true;
        } else if (l.removing || l.targetX != x || l.targetY != y || l.targetRadius != radius) {
            targetsChanged = true;
        }

        l.targetX = x;
        l.targetY = y;
        l.targetRadius = radius;
        l.removing = false;
        l.timeLeft = -1f;
        return l;
    }

    private void BeginRemove(FogLight l) {
        l.removing = true;
        l.targetRadius = 0f;
        l.timeLeft = -1f;
        targetsChanged = true;
    }

    private static bool Approach(ref float value, float target, float k) {
        if (value == target) return false;

        value += (target - value) * k;
        if (Math.Abs(target - value) < Done) value = target;
        return true;
    }
}