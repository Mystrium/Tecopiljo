Shader "Tecopiljo/PsiStorm"
{
    // A one-shot effect over a hexagon of tiles: a purple swirl with rings that spread out. All procedural.
    // _StormParams: x radius (tile steps), y progress 0..1, zw center tile.
    Properties { }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "Storm"

            Blend SrcAlpha One   // glows over the map
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _StormInv;     // world offset -> tile offset
            float4 _StormOrigin;  // xy: world position of the tile (0, 0)
            float4 _StormParams;

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 worldXY : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 worldPos = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(worldPos);
                o.worldXY = worldPos.xy;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 q = i.worldXY - _StormOrigin.xy;
                float2 tile = float2(_StormInv.x * q.x + _StormInv.y * q.y,
                                     _StormInv.z * q.x + _StormInv.w * q.y);

                float dx = tile.x - _StormParams.z;
                float dy = tile.y - _StormParams.w;
                float px = dx - dy * 0.5;
                float py = dy * 0.8660254;

                // the same hexagon as Vision.Norm
                float a = abs(px * 0.8660254 + py * 0.5);
                float b = abs(py);
                float c = abs(-px * 0.8660254 + py * 0.5);
                float d = max(a, max(b, c)) / 0.8660254 / max(_StormParams.x, 0.01); // 0 center .. 1 edge

                float p = _StormParams.y;
                float mask = 1.0 - smoothstep(0.85, 1.0, d);

                float angle = atan2(py, px);
                float rings = 0.5 + 0.5 * sin(d * 16.0 - p * 18.0 + angle * 3.0);
                float core = saturate(1.0 - d);
                float life = sin(p * 3.14159265);  // fades in and out

                float alpha = mask * life * (0.2 + 0.55 * rings * core + 0.45 * core * core);
                float3 color = lerp(float3(0.35, 0.05, 0.8), float3(1.0, 0.55, 1.0), rings * core + 0.2);

                return float4(color, saturate(alpha));
            }
            ENDHLSL
        }
    }
}