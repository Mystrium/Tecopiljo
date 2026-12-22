using UnityEngine;

// How the fog looks (set in the Inspector of MapManager).
public struct FogStyle {
    public float darkness;     // 0..1, how dark it is far from the lights
    public float softness;     // the width of the soft edge of the light (tile steps)
    public float hexiness;     // 1 = hexagonal lights, 0 = round
    public Color color;        // the color of the darkness
    public Color cloudColor;   // the color of a fog cloud
    public float cloudDensity; // 0..1, how much a cloud hides
}

// The dark layer over the map. One quad over the whole map with the shader Tecopiljo/FogOfWar.
// The lights and the clouds are merged on the CPU into small textures in tile space (LightMap),
// the shader only reads them: the number of lights is not limited and does not cost GPU time.
public class FogOfWar {
    private const int Pad = 4;            // tiles around the map in the textures
    private const int MaxTextureSide = 2048;

    private static readonly int MapId = Shader.PropertyToID("_FogMap");
    private static readonly int CloudMapId = Shader.PropertyToID("_CloudMap");
    private static readonly int MapParamsId = Shader.PropertyToID("_FogMapParams");
    private static readonly int InvId = Shader.PropertyToID("_FogInv");
    private static readonly int OriginId = Shader.PropertyToID("_FogOrigin");
    private static readonly int ParamsId = Shader.PropertyToID("_FogParams");
    private static readonly int ColorId = Shader.PropertyToID("_FogColor");
    private static readonly int CloudColorId = Shader.PropertyToID("_CloudColor");
    private static readonly int CloudParamsId = Shader.PropertyToID("_CloudParams");

    private readonly GameObject go;
    private readonly Material material;
    private readonly Sprite sprite;
    private readonly Texture2D whiteTexture;
    private readonly Texture2D lightTexture;
    private readonly Texture2D cloudTexture;
    private readonly LightMap lightMap;
    private bool cloudsAreEmpty;

    public FogOfWar(Material template, MapLattice lattice, int mapW, int mapH) {
        // The area of the map in the world, a little bigger than the border tiles.
        Vector2 a = lattice.TileToWorld(0, 0), b = lattice.TileToWorld(mapW - 1, 0);
        Vector2 c = lattice.TileToWorld(0, mapH - 1), d = lattice.TileToWorld(mapW - 1, mapH - 1);
        Vector2 min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
        Vector2 max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));

        float pad = (lattice.stepX.magnitude + lattice.stepY.magnitude) * 1.5f;
        min -= new Vector2(pad, pad);
        max += new Vector2(pad, pad);

        // The textures: 4 texels per tile, less on a huge map (the texture side is limited).
        int side = Mathf.Max(mapW, mapH) + 2 * Pad;
        int res = Mathf.Clamp(MaxTextureSide / side, 1, 4);
        lightMap = new LightMap(mapW, mapH, res, Pad);

        lightTexture = NewMapTexture();
        cloudTexture = NewMapTexture();

        // a white sprite, scaled over the map (only the shader matters, it ignores the sprite texture)
        whiteTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        whiteTexture.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                                        new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
        whiteTexture.Apply(false);
        sprite = Sprite.Create(whiteTexture, new Rect(0, 0, 2, 2), Vector2.zero, 2f);

        float det = lattice.det;
        Vector2 sx = lattice.stepX, sy = lattice.stepY;

        material = new Material(template);
        material.SetVector(InvId, new Vector4(sy.y / det, -sy.x / det, -sx.y / det, sx.x / det));
        material.SetVector(OriginId, new Vector4(lattice.p0.x, lattice.p0.y, 0f, 0f));
        material.SetTexture(MapId, lightTexture);
        material.SetTexture(CloudMapId, cloudTexture);
        // uv = (tile + z) * xy
        material.SetVector(MapParamsId, new Vector4(1f / lightMap.tilesW, 1f / lightMap.tilesH, Pad + 0.5f, 0f));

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

    private Texture2D NewMapTexture() {
        var t = new Texture2D(lightMap.width, lightMap.height, TextureFormat.R8, false);
        t.filterMode = FilterMode.Bilinear; // smooth between the texels
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    public void Apply(LightTracker lights, LightTracker clouds, FogStyle style) {
        lightMap.hexiness = style.hexiness;

        lightMap.Paint(lights.Lights, style.softness);
        lightTexture.SetPixelData(lightMap.data, 0);
        lightTexture.Apply(false);

        // No clouds and nothing to erase: the cloud texture is not touched.
        bool noClouds = clouds.Lights.Count == 0;
        if (!noClouds || !cloudsAreEmpty) {
            lightMap.PaintClouds(clouds.Lights, style.softness);
            cloudTexture.SetPixelData(lightMap.cloudData, 0);
            cloudTexture.Apply(false);
            cloudsAreEmpty = noClouds;
        }

        material.SetVector(ParamsId, new Vector4(style.darkness, 0f, 0f, 0f));
        material.SetColor(ColorId, style.color);
        material.SetColor(CloudColorId, style.cloudColor);
        material.SetVector(CloudParamsId, new Vector4(style.cloudDensity, 0f, 0f, 0f));
    }

    public void Dispose() {
        if (go != null) Object.Destroy(go);
        if (material != null) Object.Destroy(material);
        if (sprite != null) Object.Destroy(sprite);
        if (whiteTexture != null) Object.Destroy(whiteTexture);
        if (lightTexture != null) Object.Destroy(lightTexture);
        if (cloudTexture != null) Object.Destroy(cloudTexture);
    }
}