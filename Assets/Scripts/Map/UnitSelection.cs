using System;
using UnityEngine;

// Which unit is selected and which ability waits for a tile. Turns taps into ability intents.
public class UnitSelection {
    // (unitId, ability, tile, playerId): the player wants this unit to use the ability on the tile
    public event Action<int, AbilityId, Vector2Int, int> OnAbilityIntent;
    // the selected unit (null = nothing selected)
    public event Action<NetUnit> OnSelectionChanged;
    // the ability that waits for a tile (None = default mode: tap a free tile = move)
    public event Action<AbilityId> OnAbilityModeChanged;

    private UnitView selected;
    private AbilityDef pending; // null = default mode

    // pos: the tapped tile. tapped: the unit on it (or null).
    // blind: the tile is inside of a fog cloud, a unit there cannot be seen but still can be a target.
    public void HandleTap(Vector2Int pos, UnitView tapped, bool blind = false) {
        // The selected unit can be gone (killed / map reset) while we wait for a target.
        if (pending != null && selected == null) {
            CancelAbility();
            return;
        }

        if (pending != null) {
            // AbilityTarget is only a hint for the UI, the server validates the request anyway.
            bool tileFits = blind || pending.target == AbilityTarget.Any
                || (pending.target == AbilityTarget.Unit ? tapped != null : tapped == null);

            if (tileFits) {
                Debug.Log($"[Input] {pending.name}! {selected.name} -> [{pos.x}, {pos.y}]");
                OnAbilityIntent?.Invoke(selected.state.unitId, pending.id, pos, selected.state.playerIdx);
                Deselect();
            } else {
                Debug.Log($"[Input] {pending.name} canceled.");
                CancelAbility();
            }
            return;
        }

        if (tapped != null) {
            Deselect();
            Select(tapped);
        } else if (selected != null) {
            // default mode: a tap on a free tile is a move (if this unit can move: a building cannot)
            UnitDef def = UnitDefs.Get(selected.state.type);
            if (def != null && def.Has(AbilityId.Move))
                OnAbilityIntent?.Invoke(selected.state.unitId, AbilityId.Move, pos, selected.state.playerIdx);
            Deselect();
        }
    }

    // Called by the action panel: the next tap on a tile uses this ability.
    // The same button again cancels it.
    public void BeginAbility(AbilityId id) {
        if (selected == null) return;

        if (pending != null && pending.id == id) {
            CancelAbility();
            return;
        }

        AbilityDef def = AbilityDefs.Get(id);
        if (def == null) return;

        pending = def;
        Debug.Log($"[UI] {def.name}: wait for a tile, unit {selected.state.unitId}");
        OnAbilityModeChanged?.Invoke(id);
    }

    public void Select(UnitView unit) {
        Debug.Log($"[Input] Unit: {unit.name}");
        selected = unit;
        selected.Select();
        OnSelectionChanged?.Invoke(unit.state);
    }

    public void Deselect() {
        if (selected != null) {
            selected.Deselect();
            selected = null;
            OnSelectionChanged?.Invoke(null);
        }

        // Without a selected unit there is nobody to use the ability.
        CancelAbility();
    }

    // The unit is going away (killed / removed): drop the selection only if it was this unit.
    // Events about other units do not touch what the player has selected.
    public void OnUnitGone(UnitView unit) {
        if (selected == unit) Deselect();
    }

    private void CancelAbility() {
        if (pending != null) {
            pending = null;
            Debug.Log("[UI] targeting canseled.");
            OnAbilityModeChanged?.Invoke(AbilityId.None);
        }
    }
}