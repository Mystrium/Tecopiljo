using UnityEngine;
using UnityEngine.EventSystems;

// Drag = pan. Mouse wheel / two-finger pinch = zoom (towards the pointer / the fingers).
public class CameraControls : MonoBehaviour {
    [Header("Zoom: 1 = as set in the scene, 2 = things look twice bigger")]
    public float minZoom = 0.5f;
    public float maxZoom = 2f;
    [Tooltip("Zoom factor of one mouse wheel notch")]
    public float wheelFactor = 1.15f;

    private Camera cam;
    private float baseSize;
    private float zoom = 1f;

    private Vector3 dragOrigin;
    private MapLattice lattice; // null: no limits
    private float margin;
    private bool pinching;
    private Vector2 lastPinchCenter;
    private float lastPinchDistance;

    public float Zoom { get { return zoom; } }

    void Awake() {
        cam = Camera.main;
        baseSize = cam.orthographicSize;
        if (!cam.orthographic) Debug.LogWarning("[Camera] The zoom needs an orthographic camera.");
    }

    void Update() {
        if (Input.touchCount >= 2) {
            Pinch();
            return;
        }

        if (pinching) {
            // one finger stays on the screen after the pinch: continue the pan from here, without a jump
            pinching = false;
            if (Input.GetMouseButton(0)) dragOrigin = cam.ScreenToWorldPoint(Input.mousePosition);
            return;
        }

        float wheel = Input.mouseScrollDelta.y;
        if (wheel != 0f && !IsPointerOverUI()) {
            Vector2 mouse = Input.mousePosition;
            ZoomAt(zoom * Mathf.Pow(wheelFactor, wheel), mouse, mouse);
        }

        if (Input.GetMouseButtonDown(0))
            dragOrigin = cam.ScreenToWorldPoint(Input.mousePosition);

        if (Input.GetMouseButton(0)) {
            Vector3 difference = dragOrigin - cam.ScreenToWorldPoint(Input.mousePosition);
            cam.transform.position += difference;
        }
    }

    private void Pinch() {
        Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
        float distance = Vector2.Distance(a.position, b.position);
        Vector2 center = (a.position + b.position) * 0.5f;

        if (pinching && lastPinchDistance > 1f && distance > 1f)
            ZoomAt(zoom * distance / lastPinchDistance, lastPinchCenter, center);

        pinching = true;
        lastPinchDistance = distance;
        lastPinchCenter = center;
    }

    // Changes the zoom so that the world point that was under `from` is under `to` afterwards
    // (the zoom keeps the point under the fingers, and moving the fingers pans the map).
    private void ZoomAt(float newZoom, Vector2 from, Vector2 to) {
        if (!cam.orthographic) return;

        Vector3 anchor = cam.ScreenToWorldPoint(from);

        zoom = Mathf.Clamp(newZoom, minZoom, maxZoom);
        cam.orthographicSize = baseSize / zoom;

        cam.transform.position += anchor - cam.ScreenToWorldPoint(to);
    }

    private static bool IsPointerOverUI() {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    public void SetBounds(MapLattice lattice, float marginTiles) {
        this.lattice = lattice;
        margin = marginTiles;
        ClampToMap();
    }

    public void ClearBounds() {
        lattice = null;
    }

    // After the drag / zoom of this frame: the center of the camera stays inside of the map (a parallelogram).
    void LateUpdate() {
        ClampToMap();
    }

    private void ClampToMap() {
        if (lattice == null) return;

        Vector3 pos = cam.transform.position;
        Vector2 clamped = lattice.Clamp(pos, margin);
        if ((clamped - (Vector2)pos).sqrMagnitude < 1e-8f) return;

        cam.transform.position = new Vector3(clamped.x, clamped.y, pos.z);

        // keep dragging from where the finger is now: no lag after the camera hit the border
        if (Input.touchCount < 2 && Input.GetMouseButton(0))
            dragOrigin = cam.ScreenToWorldPoint(Input.mousePosition);
    }
}