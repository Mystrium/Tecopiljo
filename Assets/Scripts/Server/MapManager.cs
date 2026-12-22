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
    [Tooltip("1 = hexagonal lights (like the tiles), 0 = round")]
    [Range(0f, 1f)] public float fogHexiness = 1f;
    [Header("Fog clouds (the Fog ability)")]
    public Color cloudColor = new Color(0.62f, 0.67f, 0.74f, 1f);
    [Range(0f, 1f)] public float cloudDensity = 0.94f;
    [Tooltip("How fast the clouds grow and fade (1/second)")]
    public float cloudSpeed = 3f;
    [Header("Psi Storm")]
    [Tooltip("Material with the shader Tecopiljo/PsiStorm")]
    public Material stormMaterial;
    public float stormSeconds = 1.2f;
    [Header("Camera")]
    [Tooltip("How far (in tiles) the camera center may go over the border of the map")]
    public float cameraMargin = 2f;
    [Tooltip("Empty = the CameraControls on the Main Camera")]
    public CameraControls cameraControls;

    private readonly UnitBoard board = new UnitBoard();
    private readonly TapDetector tap = new TapDetector();
    private readonly UnitSelection selection = new UnitSelection();

    private LocalMap map;
    private FogOfWar fog;
    private int localPlayerId = -1;
    private bool fogDirty;
    private bool fogRepaint;
    private bool needCenter = true; // the camera has not been moved to the first own unit of this world yet

    // The lights of the fog (tile coordinates, they move and grow smoothly)
    private readonly LightTracker lights = new LightTracker();
    private readonly LightTracker clouds = new LightTracker();
    private readonly HashSet<int> litUnits = new HashSet<int>(); // units that have a light now
    private readonly List<VisionSource> sources = new List<VisionSource>();
    private readonly List<VisionSource> cloudSources = new List<VisionSource>();
    private MapLattice lattice;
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
        needCenter = true;
        board.Clear();
        map = null;
        tilemap.ClearAllTiles();
        DisposeFog();

        lights.Clear();
        clouds.Clear();
        cloudSources.Clear();
        litUnits.Clear();
        lattice = null;
        if (cameraControls != null) cameraControls.ClearBounds();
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
        clouds.Clear();
        cloudSources.Clear();
        litUnits.Clear();

        lattice = new MapLattice(tilemap, Layout, map.w, map.h);
        if (cameraControls == null && mainCamera != null) cameraControls = mainCamera.GetComponent<CameraControls>();
        if (cameraControls != null) cameraControls.SetBounds(lattice, cameraMargin);

        if (fogOfWar) {
            if (fogMaterial != null)
                fog = new FogOfWar(fogMaterial, lattice, map.w, map.h);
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

        // The first own unit of this world (a new game or a snapshot after a reconnect): show it.
        if (needCenter && netUnit.playerIdx == localPlayerId) {
            needCenter = false;
            CenterCamera(worldPos);
        }

        Debug.Log($"[MapManager] Spawned {netUnit.type} on tile [{netUnit.x}, {netUnit.y}]");
    }

    private void CenterCamera(Vector3 worldPos) {
        if (mainCamera == null) return;

        Vector3 p = mainCamera.transform.position;
        mainCamera.transform.position = new Vector3(worldPos.x, worldPos.y, p.z);
    }

    // A one-time light on a tile (the Flash ability): scouting for a short time.
    // The enemies inside of it are visible (and can be tapped) until it goes out.
    public void FlashTile(int x, int y, float radius, float seconds) {
        if (map == null) return;

        lights.SetTimed(--flashCounter, x, y, radius, seconds); // flash keys are negative, units have positive ids
    }

    // A fog cloud (the Fog ability): nothing is visible inside of it for anybody.
    public void AddCloud(int id, int x, int y, float radius) {
        if (map == null) return;
        clouds.Set(id, x, y, radius);
    }

    public void RemoveCloud(int id) {
        clouds.Remove(id);
    }

    // The visual of a Psi Storm. Under the fog: in the dark it is not seen.
    public void PlayStorm(int x, int y, float radius) {
        if (map == null || lattice == null) return;

        if (stormMaterial == null) {
            Debug.LogWarning("[Storm] Storm Material is not assigned in MapManager.");
            return;
        }

        StormEffect.Spawn(stormMaterial, lattice, x, y, radius, stormSeconds);
    }

    // Once per frame, after all the events of the frame.
    private void LateUpdate() {
        if (map == null) return;

        lights.speed = fogSpeed;
        clouds.speed = cloudSpeed;

        bool refreshEnemies = false;
        if (fogDirty) {
            fogDirty = false;
            SyncUnitLights();
            refreshEnemies = true; // an enemy could have moved in / out of the light
        }

        bool animated = lights.Update(Time.deltaTime);
        if (clouds.Update(Time.deltaTime)) animated = true;

        // A light or a cloud was added / removed / moved to another tile / a flash ended.
        if (lights.ConsumeTargetsChanged()) refreshEnemies = true;
        if (clouds.ConsumeTargetsChanged()) refreshEnemies = true;

        if (refreshEnemies) RefreshEnemyVisibility();

        if (fog != null && (animated || fogRepaint)) {
            fogRepaint = false;
            fog.Apply(lights, clouds, new FogStyle {
                darkness = fogDarkness,
                softness = fogSoftness,
                hexiness = fogHexiness,
                color = fogColor,
                cloudColor = cloudColor,
                cloudDensity = cloudDensity,
            });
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
        clouds.GetTargets(cloudSources);

        foreach (UnitView view in board.All) {
            bool mine = view.state.playerIdx == localPlayerId;
            bool seen = Vision.IsVisible(view.state.x, view.state.y, sources)
                     && !Vision.IsVisible(view.state.x, view.state.y, cloudSources); // a cloud is above any light
            view.SetVisible(!fogOfWar || mine || seen);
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

        // A tile we cannot see (in the dark or in a cloud) can still be a target: a blind attack.
        bool blind = fogOfWar && (!Vision.IsVisible(pos.x, pos.y, sources) || Vision.IsVisible(pos.x, pos.y, cloudSources));
        selection.HandleTap(pos, tapped, blind);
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