using UnityEngine;
using UnityEngine.Tilemaps;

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

    private readonly UnitBoard board = new UnitBoard();
    private readonly TapDetector tap = new TapDetector();
    private readonly UnitSelection selection = new UnitSelection();

    private LocalMap map;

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

        Debug.Log($"[MapManager] Spawned {netUnit.type} on tile [{netUnit.x}, {netUnit.y}]");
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
        selection.HandleTap(pos, board.At(pos.x, pos.y));
    }

    public void MoveUnitVisual(int unitId, int newX, int newY) {
        UnitView unit = board.Get(unitId);
        if (unit == null) return;

        board.Move(unit, newX, newY);
        unit.transform.position = tilemap.GetCellCenterWorld(Layout.ToCell(new Vector2Int(newX, newY)));
    }

    // The owner left the game: the unit disappears without a fight.
    public void RemoveUnit(int unitId) {
        UnitView view = board.Get(unitId);
        if (view == null) return;

        selection.OnUnitGone(view);
        board.Remove(view);
        view.Kill();
    }

    public void AttackUnit(int attackerId, int targetId, int hp) {
        // todo some attack animation for attackerId

        UnitView target = board.Get(targetId);
        if (target == null) return;

        if (hp <= 0) {
            selection.OnUnitGone(target);
            board.Remove(target);
            target.Kill();

            Debug.Log($"[Client] Unit {targetId} killed");
        } else {
            target.state.curHealth = hp;
            target.PlayHitSound();
            Debug.Log($"[Client] Unit {targetId} hp ramained: {hp}");
        }
    }
}