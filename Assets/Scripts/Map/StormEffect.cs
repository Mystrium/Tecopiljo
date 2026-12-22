using UnityEngine;

// The visual of the Psi Storm: a quad over the storm with the shader Tecopiljo/PsiStorm. Destroys itself.
// The picture is made by the shader (no textures), it can be redrawn later.
public class StormEffect : MonoBehaviour {
    private static readonly int InvId = Shader.PropertyToID("_StormInv");
    private static readonly int OriginId = Shader.PropertyToID("_StormOrigin");
    private static readonly int ParamsId = Shader.PropertyToID("_StormParams");

    private Material material;
    private Sprite sprite;
    private Texture2D texture;
    private float duration;
    private float time;
    private Vector2Int center;
    private float radius;

    public static void Spawn(Material template, MapLattice lattice, int x, int y, float radius, float seconds) {
        // The quad covers the storm with some room: the hexagon is inside of the circle of this radius.
        Vector2 worldCenter = lattice.TileToWorld(x, y);
        float step = Mathf.Max(lattice.stepX.magnitude, Mathf.Max(lattice.stepY.magnitude, (lattice.stepX + lattice.stepY).magnitude));
        float half = (radius + 1f) * step;

        var go = new GameObject("PsiStorm");
        go.transform.position = new Vector3(worldCenter.x - half, worldCenter.y - half, 0f);
        go.transform.localScale = new Vector3(half * 2f, half * 2f, 1f);

        var effect = go.AddComponent<StormEffect>();
        effect.texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        effect.texture.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                                           new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
        effect.texture.Apply(false);
        effect.sprite = Sprite.Create(effect.texture, new Rect(0, 0, 2, 2), Vector2.zero, 2f);

        effect.material = new Material(template);
        float det = lattice.det;
        Vector2 sx = lattice.stepX, sy = lattice.stepY;
        effect.material.SetVector(InvId, new Vector4(sy.y / det, -sy.x / det, -sx.y / det, sx.x / det));
        effect.material.SetVector(OriginId, new Vector4(lattice.p0.x, lattice.p0.y, 0f, 0f));

        effect.duration = Mathf.Max(0.1f, seconds);
        effect.center = new Vector2Int(x, y);
        effect.radius = radius;
        effect.Refresh();

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = effect.sprite;
        sr.sharedMaterial = effect.material;
        // above the units, below the fog (so the storm in the dark is not seen)
        SortingLayer[] layers = SortingLayer.layers;
        if (layers.Length > 0) sr.sortingLayerID = layers[layers.Length - 1].id;
        sr.sortingOrder = 500;
    }

    private void Update() {
        time += Time.deltaTime;
        if (time >= duration) {
            Destroy(gameObject);
            return;
        }

        Refresh();
    }

    private void Refresh() {
        material.SetVector(ParamsId, new Vector4(radius, time / duration, center.x, center.y));
    }

    private void OnDestroy() {
        if (material != null) Destroy(material);
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
    }
}