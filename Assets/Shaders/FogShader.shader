Shader "Tecopiljo/FogOfWar"
{
    // The dark layer over the map for the URP 2D Renderer.
    // It does not know the lights: it reads the merged textures made by FogOfWar.cs / LightMap.cs.
    //   _FogMap    the light (255 = lit)
    //   _CloudMap  the fog clouds (255 = full cloud). A cloud is above everything: the light does not shine through it.
    Properties { }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "Fog"

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FogMap);
            SAMPLER(sampler_FogMap);
            TEXTURE2D(_CloudMap);
            SAMPLER(sampler_CloudMap);

            float4 _FogMapParams; // xy: 1 / tiles of the texture; z: offset (tiles) from the tile coordinate to the texture
            float4 _FogInv;       // world offset -> tile offset
            float4 _FogOrigin;    // xy: world position of the tile (0, 0)
            float4 _FogParams;    // x: darkness 0..1
            float4 _FogColor;
            float4 _CloudColor;
            float4 _CloudParams;  // x: density 0..1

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
                // the pixel in tile coordinates
                float2 q = i.worldXY - _FogOrigin.xy;
                float2 tile = float2(_FogInv.x * q.x + _FogInv.y * q.y,
                                     _FogInv.z * q.x + _FogInv.w * q.y);

                float2 uv = (tile + _FogMapParams.z) * _FogMapParams.xy;
                float light = SAMPLE_TEXTURE2D(_FogMap, sampler_FogMap, uv).r;
                float cloud = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, uv).r;

                // the darkness: the light does not shine through a cloud
                float a1 = _FogParams.x * (1.0 - light * (1.0 - cloud));

                // the cloud over it, a little alive
                float wave = sin(tile.x * 1.7 + _Time.y * 0.6) * sin(tile.y * 1.3 - _Time.y * 0.4);
                float cc = saturate(cloud * _CloudParams.x * (0.93 + 0.07 * wave));

                float a = cc + a1 * (1.0 - cc);
                float3 color = (_CloudColor.rgb * cc + _FogColor.rgb * a1 * (1.0 - cc)) / max(a, 0.0001);

                return float4(color, a);
            }
            ENDHLSL
        }
    }
}