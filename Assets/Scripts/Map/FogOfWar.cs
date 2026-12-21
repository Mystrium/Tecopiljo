using UnityEngine;
using UnityEngine.Tilemaps;

// The dark layer over the map. One quad over the whole map with the shader Tecopiljo/FogOfWar:
// the shader gets the lights (tile position + radius) and darkens everything else.
// Nothing is painted on the CPU: a frame costs one array upload.
public class FogOfWar {
    public const int MaxLights = 48; // the same number as MAX_LIGHTS in the shader

    private static readonly int LightsId = Shader.PropertyToID("_FogLights");
    private static readonly int CountId = Shader.PropertyToID("_FogCount");
    private static readonly int InvId = Shader.PropertyToID("_FogInv");
    private static readonly int OriginId = Shader.PropertyToID("_FogOrigin");
    private static readonly int ParamsId = Shader.PropertyToID("_FogParams");
    private static readonly int ColorId = Shader.PropertyToID("_FogColor");

    private readonly GameObject go;
    private readonly Material material;
    private readonly Sprite sprite;
    private readonly Texture2D texture;
    private readonly Vector4[] lightData = new Vector4[MaxLights];
    private bool warnedTooMany;

    public FogOfWar(Material template, Tilemap tilemap, HexLayout layout, int mapW, int mapH) {
        Vector2 TileCenter(int x, int y) {
            Vector3 w = tilemap.GetCellCenterWorld(layout.ToCell(new Vector2Int(x, y)));
            return new Vector2(w.x, w.y);
        }

        // The hex grid is a linear lattice: world = p0 + x * stepX + y * stepY.
        // The steps are measured far from the borders and over 2 tiles, so odd / even rows do not matter.
        Vector2 p = TileCenter(4, 4);
        Vector2 stepX = (TileCenter(6, 4) - p) * 0.5f;
        Vector2 stepY = (TileCenter(4, 6) - p) * 0.5f;
        Vector2 p0 = p - 4f * stepX - 4f * stepY;

        float det = stepX.x * stepY.y - stepY.x * stepX.y;
        if (Mathf.Abs(det) < 1e-6f)
            Debug.LogError("[Fog] The tile grid is degenerate, the fog will not work.");
        else if (((TileCenter(5, 4) - p) - stepX).magnitude > 0.01f)
            Debug.LogWarning("[Fog] The tile grid is not a regular lattice, the fog may not match the tiles.");

        // The area of the map in the world, a little bigger than the border tiles.
        Vector2 a = TileCenter(0, 0), b = TileCenter(mapW - 1, 0);
        Vector2 c = TileCenter(0, mapH - 1), d = TileCenter(mapW - 1, mapH - 1);
        Vector2 min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
        Vector2 max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));

        float pad = (stepX.magnitude + stepY.magnitude) * 1.5f;
        min -= new Vector2(pad, pad);
        max += new Vector2(pad, pad);

        // a 1 x 1 unit white sprite, scaled over the map
        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                                    new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
        texture.Apply(false);
        sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero, 2f);

        material = new Material(template);
        material.SetVector(InvId, new Vector4(stepY.y / det, -stepY.x / det, -stepX.y / det, stepX.x / det));
        material.SetVector(OriginId, new Vector4(p0.x, p0.y, 0f, 0f));

        go = new GameObject("FogOfWar");
        go.transform.position = new Vector3(min.x, min.y, 0f);
        go.transform.localScale = new Vector3(max.x - min.x, max.y - min.y, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = material;
        // above everything: the top sorting layer
        SortingLayer[] layers = SortingLayer.layers;
        if (layers.Length > 0) sr.sortingLayerID = layers[layers.Length - 1].id;
        sr.sortingOrder = 1000;
    }

    // darkness: 0..1, how dark it is far from the lights. softness: the width of the soft edge (tile steps).
    public void Apply(LightTracker tracker, float darkness, float softness, Color color) {
        int n = 0;

        foreach (FogLight l in tracker.Lights) {
            if (l.radius <= 0.001f) continue;

            if (n >= MaxLights) {
                if (!warnedTooMany) {
                    warnedTooMany = true;
                    Debug.LogWarning($"[Fog] More than {MaxLights} lights: the rest are ignored.");
                }
                break;
            }

            lightData[n++] = new Vector4(l.x, l.y, l.radius, 1f);
        }

        material.SetVectorArray(LightsId, lightData);
        material.SetFloat(CountId, n);
        material.SetVector(ParamsId, new Vector4(darkness, Mathf.Max(0.01f, softness), 0f, 0f));
        material.SetColor(ColorId, color);
    }

    public void Dispose() {
        if (go != null) Object.Destroy(go);
        if (material != null) Object.Destroy(material);
        if (sprite != null) Object.Destroy(sprite);
        if (texture != null) Object.Destroy(texture);
    }
}