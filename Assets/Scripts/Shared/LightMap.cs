using System;
using System.Collections.Generic;

// The merged light of all the fog lights and the merged clouds: two small one-byte-per-texel pictures
// in TILE space (255 = full, 0 = nothing). The shader reads them with one texture fetch each, so the cost
// of a frame does not depend on the number of lights. No UnityEngine here, so it is tested with `dotnet test`.
public class LightMap {
    public readonly int res;      // texels per tile (per axis)
    public readonly int pad;      // extra tiles around the map: the light may stick out over the border
    public readonly int tilesW, tilesH; // tiles with the padding
    public readonly int width, height;  // texels
    public readonly byte[] data;        // the light, row by row, y = 0 is the bottom (like Texture2D)
    public readonly byte[] cloudData;   // the clouds, the same layout

    // 1 = hexagonal lights (like the tiles), 0 = round
    public float hexiness = 1f;

    public LightMap(int mapW, int mapH, int res, int pad) {
        this.res = Math.Max(1, res);
        this.pad = Math.Max(0, pad);
        tilesW = mapW + 2 * this.pad;
        tilesH = mapH + 2 * this.pad;
        width = tilesW * this.res;
        height = tilesH * this.res;
        data = new byte[width * height];
        cloudData = new byte[width * height];
    }

    // Draws all the lights (merged by max). softness: the width of the soft edge in tile steps.
    public void Paint(IReadOnlyList<FogLight> lights, float softness) {
        Fill(data, lights, softness);
    }

    public void PaintClouds(IReadOnlyList<FogLight> clouds, float softness) {
        Fill(cloudData, clouds, softness);
    }

    // The value in the texel that contains the tile coordinate (for tests and debugging).
    public byte Sample(float tx, float ty) {
        return data[Index(tx, ty)];
    }

    public byte SampleCloud(float tx, float ty) {
        return cloudData[Index(tx, ty)];
    }

    private int Index(float tx, float ty) {
        int i = Math.Min(width - 1, Math.Max(0, (int)Math.Floor((tx + pad + 0.5f) * res)));
        int j = Math.Min(height - 1, Math.Max(0, (int)Math.Floor((ty + pad + 0.5f) * res)));
        return j * width + i;
    }

    private void Fill(byte[] target, IReadOnlyList<FogLight> lights, float softness) {
        Array.Clear(target, 0, target.Length);
        float half = Math.Max(0.01f, softness) * 0.5f;

        for (int i = 0; i < lights.Count; i++) {
            FogLight l = lights[i];
            if (l.radius > 0.001f) PaintOne(target, l.x, l.y, l.radius, half);
        }
    }

    private void PaintOne(byte[] target, float cx, float cy, float radius, float half) {
        // The hexagon and the circle are both inside of the circle of this radius.
        float outer = radius + half;
        float dyMax = outer / 0.8660254f;
        float dxMax = outer + dyMax * 0.5f;

        int i0 = Math.Max(0, (int)Math.Ceiling((cx - dxMax + pad + 0.5f) * res - 0.5f));
        int i1 = Math.Min(width - 1, (int)Math.Floor((cx + dxMax + pad + 0.5f) * res - 0.5f));
        int j0 = Math.Max(0, (int)Math.Ceiling((cy - dyMax + pad + 0.5f) * res - 0.5f));
        int j1 = Math.Min(height - 1, (int)Math.Floor((cy + dyMax + pad + 0.5f) * res - 0.5f));

        // a light that has just started to grow must not shine
        float start = Math.Min(1f, radius / half);
        float a = radius - half, b = radius + half;

        for (int j = j0; j <= j1; j++) {
            float dy = (j + 0.5f) / res - pad - 0.5f - cy;

            for (int i = i0; i <= i1; i++) {
                float dx = (i + 0.5f) / res - pad - 0.5f - cx;
                float d = Vision.Norm(dx, dy, hexiness);

                float t = Math.Min(1f, Math.Max(0f, (d - a) / (b - a)));
                float lit = (1f - t * t * (3f - 2f * t)) * start;

                byte v = (byte)(lit * 255f + 0.5f);
                int idx = j * width + i;
                if (v > target[idx]) target[idx] = v;
            }
        }
    }
}