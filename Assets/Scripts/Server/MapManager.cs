using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;

// The scene object: holds the references set in the Inspector and connects the parts.
//   HexLayout       tile <-> Tilemap cell
//   UnitBoard       unit views by id and by tile
//   TapDetector     taps on the field
//   UnitSelection   selected unit, pending ability, intents
public class MapManager : MonoBehaviour {
    public Camera mainCamera;
    [Header("Tilemap / Tiles")]
    public TileBase[] tilePalette;
    public GameObject[] unitPrefs;
    public Tilemap tilemap;
    public Vector2Int offset = Vector2Int.zero;
    [Header("Fog of war")]
    public bool fogOfWar = true;
    [Tooltip("Material with the shader Tecopiljo/FogOfWar (Assets/Shaders/FogOfWar.shader)")]
    public Material fogMaterial;
    public Color fogColor = new Color(0.01f, 0.015f, 0.04f, 1f);
    [Range(0f, 1f)] public float fogDarkness = 0.97f;
    [Tooltip("Width of the soft edge of the light, in tiles")]
    public float fogSoftness = 0.8f;
    [Tooltip("How fast the lights follow the units and grow (1/second)")]
    public float fogSpeed = 12f;

    private readonly UnitBoard board = new UnitBoard();
    private readonly TapDetector tap = new TapDetector();
    private readonly UnitSelection selection = new UnitSelection();

    private LocalMap map;
    private FogOfWar fog;
    private int localPlayerId = -1;
    private bool fogDirty;
    private bool fogRepaint;

    // The lights of the fog (tile coordinates, they move and grow smoothly)
    private readonly LightTracker lights = new LightTracker();
    private readonly HashSet<int> litUnits = new HashSet<int>(); // units that have a light now
    private readonly List<VisionSource> sources = new List<VisionSource>();
    private int flashCounter;

    private HexLayout Layout { get { return new HexLayout(offset); } }

    // The UI and ClientLogic subscribe here; the events come from UnitSelection.
    public event System.Action<int, AbilityId, Vector2Int, int> OnAbilityIntent {
        add { selection.OnAbilityIntent += value; }
        remove { selection.OnAbilityIntent -= value; }
    }
    public event System.Action<NetUnit> OnSelectionChanged {
        add { selection.OnSelectionChanged += value; }
        remove { selection.OnSelectionChanged -= value; }
    }
    public event System.Action<AbilityId> OnAbilityModeChanged {
        add { selection.OnAbilityModeChanged += value; }
        remove { selection.OnAbilityModeChanged -= value; }
    }

    // Whose eyes the fog uses (the id from Welcome).
    public void SetLocalPlayer(int playerId) {
        localPlayerId = playerId;
        fogDirty = true;
    }

    // Called by the action panel.
    public void BeginAbility(AbilityId id) {
        selection.BeginAbility(id);
    }

    // Call when leaving the game (back to the menu): removes the map and all units.
    public void ResetWorld() {
        selection.Deselect();
        board.Clear();
        map = null;
        tilemap.ClearAllTiles();
        DisposeFog();

        lights.Clear();
        litUnits.Clear();
    }

    private void DisposeFog() {
        if (fog != null) {
            fog.Dispose();
            fog = null;
        }
    }

    public void RenderMap(MapPayload mapData) {
        selection.Deselect();

        map = mapData.map;
        board.Reset(map.w, map.h);

        tilemap.ClearAllTiles();

        HexLayout layout = Layout;
        for (int x = 0; x < map.w; x++) {
            for (int y = 0; y < map.h; y++) {
                int idx = (int)map.tileArr[x, y].landType;
                tilemap.SetTile(layout.ToCell(new Vector2Int(x, y)), tilePalette[idx]);
            }
        }

        tilemap.RefreshAllTiles();

        DisposeFog();
        lights.Clear();
        litUnits.Clear();

        if (fogOfWar) {
            if (fogMaterial != null)
                fog = new FogOfWar(fogMaterial, tilemap, Layout, map.w, map.h);
            else
                Debug.LogError("[Fog] Fog Material is not assigned in MapManager: enemies are hidden, but there is no dark layer.");
        }

        fogDirty = true;
        fogRepaint = true;
    }

    public void RenderUnit(NetUnit netUnit) {
        if (map == null || netUnit.x < 0 || netUnit.x >= map.w || netUnit.y < 0 || netUnit.y >= map.h) {
            Debug.LogError($"[MapManager] Cannot render unit {netUnit.unitId}: no map or bad position [{netUnit.x}, {netUnit.y}]");
            return;
        }

        GameObject prefab = null;
        foreach(var pref in unitPrefs) {
            if(pref.name == netUnit.type.ToString()) {
                prefab = pref;
                break;
            }
        }

        if (prefab == null) {
            Debug.LogError($"[MapManager] No prefab for {netUnit.type}");
            return;
        }

        // The same unit again (e.g. a snapshot after a reconnect): replace the old view.
        UnitView old = board.Get(netUnit.unitId);
        if (old != null) {
            selection.OnUnitGone(old);
            board.Remove(old);
            Destroy(old.gameObject);
        }

        Vector3 worldPos = tilemap.GetCellCenterWorld(Layout.ToCell(new Vector2Int(netUnit.x, netUnit.y)));

        GameObject obj = Instantiate(prefab, worldPos, Quaternion.identity);
        UnitView view = obj.GetComponent<UnitView>();
        view.Initialize(netUnit);

        board.Add(view);

        view.SetVisible(!fogOfWar || netUnit.playerIdx == localPlayerId); // an enemy waits for the light check
        fogDirty = true;

        Debug.Log($"[MapManager] Spawned {netUnit.type} on tile [{netUnit.x}, {netUnit.y}]");
    }

    // A one-time light on a tile (the Flash ability): scouting for a short time.
    // The enemies inside of it are visible (and can be tapped) until it goes out.
    public void FlashTile(int x, int y, float radius, float seconds) {
        if (map == null) return;

        lights.SetTimed(--flashCounter, x, y, radius, seconds); // flash keys are negative, units have positive ids
    }

    // Once per frame, after all the events of the frame.
    private void LateUpdate() {
        if (map == null) return;

        lights.speed = fogSpeed;

        bool refreshEnemies = false;
        if (fogDirty) {
            fogDirty = false;
            SyncUnitLights();
            refreshEnemies = true; // an enemy could have moved in / out of the light
        }

        bool animated = lights.Update(Time.deltaTime);

        // A light was added / removed / moved to another tile / a flash ended.
        if (lights.ConsumeTargetsChanged()) refreshEnemies = true;

        if (refreshEnemies) RefreshEnemyVisibility();

        if (fog != null && (animated || fogRepaint)) {
            fogRepaint = false;
            fog.Apply(lights, fogDarkness, fogSoftness, fogColor);
        }
    }

    // Every unit of the local player is a light. The lights of the units that are gone shrink and disappear.
    private void SyncUnitLights() {
        var alive = new HashSet<int>();
        foreach (UnitView view in board.All) {
            if (view.state.playerIdx != localPlayerId) continue;

            UnitDef def = UnitDefs.Get(view.state.type);
            lights.Set(view.state.unitId, view.state.x, view.state.y, def != null ? def.visionRadius : 1.3f);
            alive.Add(view.state.unitId);
        }

        foreach (int key in litUnits) {
            if (!alive.Contains(key)) lights.Remove(key);
        }

        litUnits.Clear();
        litUnits.UnionWith(alive);
    }

    // Enemies are drawn only inside the light. The check uses where the lights are going,
    // not where they are drawn right now (the logic does not wait for the animation).
    private void RefreshEnemyVisibility() {
        lights.GetTargets(sources);

        foreach (UnitView view in board.All) {
            bool mine = view.state.playerIdx == localPlayerId;
            view.SetVisible(!fogOfWar || mine || Vision.IsVisible(view.state.x, view.state.y, sources));
        }
    }

    // Call every frame (NetworkUIController.Update does).
    public void GetClickedTile() {
        if (map == null) return;

        Vector3 screenPos;
        if (!tap.TryGetTap(out screenPos)) return;

        Vector3 worldPos = mainCamera.ScreenToWorldPoint(screenPos);
        Vector2Int pos = Layout.FromCell(tilemap.WorldToCell(worldPos));

        if (pos.x < 0 || pos.x >= map.w || pos.y < 0 || pos.y >= map.h) return;

        Debug.Log($"[Input] Tap: tile [{pos.x}, {pos.y}]");

        // A unit in the fog cannot be selected or attacked: for the player the tile is empty.
        UnitView tapped = board.At(pos.x, pos.y);
        if (tapped != null && !tapped.IsVisible) tapped = null;

        selection.HandleTap(pos, tapped);
    }

    public void MoveUnitVisual(int unitId, int newX, int newY) {
        UnitView unit = board.Get(unitId);
        if (unit == null) return;

        board.Move(unit, newX, newY);
        fogDirty = true;
        unit.transform.position = tilemap.GetCellCenterWorld(Layout.ToCell(new Vector2Int(newX, newY)));
    }

    // The owner left the game: the unit disappears without a fight.
    public void RemoveUnit(int unitId) {
        UnitView view = board.Get(unitId);
        if (view == null) return;

        selection.OnUnitGone(view);
        board.Remove(view);
        view.Kill();
        fogDirty = true;
    }

    public void AttackUnit(int attackerId, int targetId, int hp) {
        // todo some attack animation for attackerId

        UnitView target = board.Get(targetId);
        if (target == null) return;

        if (hp <= 0) {
            selection.OnUnitGone(target);
            board.Remove(target);
            target.Kill();

            fogDirty = true;

            Debug.Log($"[Client] Unit {targetId} killed");
        } else {
            target.state.curHealth = hp;
            target.PlayHitSound();
            Debug.Log($"[Client] Unit {targetId} hp ramained: {hp}");
        }
    }
}