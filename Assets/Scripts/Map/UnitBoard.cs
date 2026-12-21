using System.Collections.Generic;
using UnityEngine;

// All unit views on the map: by id and by tile. Nothing else (no input, no selection).
public class UnitBoard {
    private readonly Dictionary<int, UnitView> byId = new Dictionary<int, UnitView>();
    private UnitView[,] grid;

    // New empty board for a map of this size.
    public void Reset(int w, int h) {
        DestroyAll();
        grid = new UnitView[w, h];
    }

    // Removes the views and forgets the map.
    public void Clear() {
        DestroyAll();
        grid = null;
    }

    public IEnumerable<UnitView> All { get { return byId.Values; } }

    public UnitView Get(int unitId) {
        UnitView view;
        return byId.TryGetValue(unitId, out view) ? view : null;
    }

    public UnitView At(int x, int y) {
        if (grid == null || x < 0 || x >= grid.GetLength(0) || y < 0 || y >= grid.GetLength(1)) return null;
        return grid[x, y];
    }

    public void Add(UnitView view) {
        byId[view.state.unitId] = view;
        grid[view.state.x, view.state.y] = view;
    }

    public void Move(UnitView view, int x, int y) {
        if (grid[view.state.x, view.state.y] == view) grid[view.state.x, view.state.y] = null;

        view.state.x = x;
        view.state.y = y;
        grid[x, y] = view;
    }

    // Only forgets the view (the caller plays the death animation / destroys it).
    public void Remove(UnitView view) {
        byId.Remove(view.state.unitId);
        if (grid != null && grid[view.state.x, view.state.y] == view) grid[view.state.x, view.state.y] = null;
    }

    private void DestroyAll() {
        foreach (var view in byId.Values) {
            if (view != null) Object.Destroy(view.gameObject);
        }
        byId.Clear();
    }
}