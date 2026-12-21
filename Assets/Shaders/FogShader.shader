Shader "Tecopiljo/FogOfWar"
{
    Properties { }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Name "Fog"
            // Tags { "LightMode" = "Universal2D" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_LIGHTS 48 // the same number as FogOfWar.MaxLights

            float4 _FogLights[MAX_LIGHTS]; // x, y: tile position; z: radius; w: strength
            float4 _FogInv;                // world offset -> tile offset
            float4 _FogOrigin;             // xy: world position of the tile (0, 0)
            float4 _FogParams;             // x: darkness 0..1, y: width of the soft edge (tile steps)
            float4 _FogColor;
            float  _FogCount;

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
                float2 q = i.worldXY - _FogOrigin.xy;
                float tx = _FogInv.x * q.x + _FogInv.y * q.y;
                float ty = _FogInv.z * q.x + _FogInv.w * q.y;

                float soft = max(_FogParams.y, 0.01);
                int count = (int)_FogCount;
                float lit = 0.0;

                [loop]
                for (int k = 0; k < MAX_LIGHTS; k++)
                {
                    if (k >= count) break;

                    float4 L = _FogLights[k];

                    float dx = tx - L.x;
                    float dy = ty - L.y;
                    float px = dx - dy * 0.5;      // the same formula as Vision.Distance
                    float py = dy * 0.8660254;
                    float d = sqrt(px * px + py * py);

                    float l = 1.0 - smoothstep(L.z - soft * 0.5, L.z + soft * 0.5, d);
                    l *= saturate(L.z / (soft * 0.5)); // a light that is just starting to grow must not shine

                    lit = max(lit, l * L.w);
                }

                return float4(_FogColor.rgb, _FogParams.x * (1.0 - lit));
            }
            ENDHLSL
        }
    }
}