using UnityEngine;
using UnityEngine.EventSystems;

// Tells when the player tapped / clicked the game field (not the UI, not a camera drag).
public class TapDetector {
    private bool pressedOnField;
    private Vector3 pressPos;

    // Distance (in pixels) a pointer may move between press and release to still count as a tap.
    private static float SlopPixels {
        get { return Screen.dpi > 0f ? Mathf.Max(6f, Screen.dpi * 0.05f) : 12f; }
    }

    private static bool IsPointerOverUI() {
        if (EventSystem.current == null) return false;
        if (Input.touchCount > 0)
            return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        return EventSystem.current.IsPointerOverGameObject();
    }

    // Call every frame. true -> there was a tap, screenPos is where.
    public bool TryGetTap(out Vector3 screenPos) {
        screenPos = Vector3.zero;

        // A pinch is not a tap: the second finger cancels the press.
        if (Input.touchCount > 1) pressedOnField = false;

        if (Input.GetMouseButtonDown(0)) {
            pressedOnField = !IsPointerOverUI();
            pressPos = Input.mousePosition;
        }

        if (Input.GetMouseButtonUp(0)) {
            bool wasPressedOnField = pressedOnField;
            pressedOnField = false;

            if (wasPressedOnField && !IsPointerOverUI() && (Input.mousePosition - pressPos).magnitude < SlopPixels) {
                screenPos = Input.mousePosition;
                return true;
            }
        }

        return false;
    }
}