// Forgotten/Fog Wall
//
// One layer of the fog wall around the player: an unlit, see-through cylinder of
// slowly drifting, pixelated mist in the fog colour. Several layers are stacked
// (faint inside, solid outside) by FogWall.cs. The whole wall pulses slowly in and
// out (FogWall.cs moves it and sets _FogPulse); fades out at the top into the sky.
Shader "Forgotten/Fog Wall"
{
    Properties
    {
        _Color ("Colour", Color) = (0.9, 0.91, 0.92, 1)
        _Alpha ("Opacity", Range(0, 1)) = 0.3
        [NoScaleOffset] _NoiseTex ("Mist Noise", 2D) = "white" {}
        _NoiseAmount ("Wispiness", Range(0, 1)) = 0.7
        _Tiling ("Tiling (xy) / Offset (zw)", Vector) = (6, 3, 0, 0)
        _Scroll ("Drift Speed", Vector) = (0.005, 0.006, 0, 0)
        _FadeTop ("Top Fade Starts (0-1 of height)", Range(0, 1)) = 0.85
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0

    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "FogWall"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4  _Color;
                half   _Alpha;
                half   _NoiseAmount;
                float4 _Tiling;
                float4 _Scroll;
                half   _FadeTop;
            CBUFFER_END

            half _FogPulse; // -1..1, set globally by FogWall.cs
            // Set globally by FogWall.cs: where solid rock is that the fog can only be seen
            // through a tunnel or hole. x, z = centre of the boundary wall, y = distance to its
            // inner face (0 = no wall), w = its top. _FogUnderY: below this height is underground.
            float4 _FogRockWall;
            float  _FogUnderY;
            float  _FogOuterRadius; // outside of the fog wall's layers, from its centre (FogWall.cs)
            // The ground mist (same as the block shader's, set by FogWall.cs): fog seen down a
            // tunnel from out on the land is covered by as much mist as the cliff around the mouth.
            float4 _FogWallCenter, _FogWallMist, _MistSurfaceColor, _MistDeepColor, _MistDarken;

            half DepthDarkness(float y)
            {
                half t = saturate((y - _MistDarken.x) / min(_MistDarken.y - _MistDarken.x, -0.01));
                return t * t * (3 - 2 * t);
            }
            half WallMistAt(float3 p)
            {
                float2 d = abs(p.xz - _FogWallCenter.xz);
                half m = saturate((max(d.x, d.y) - (_FogWallCenter.w - _FogWallMist.x)) / max(_FogWallMist.x, 0.01));
                m = m * m * (3 - 2 * m);
                m *= lerp(0.55, 1.0, saturate(1 - (p.y - (_FogWallCenter.y + _FogWallMist.z)) / 16));
                m *= lerp(1.0, 0.6, saturate((p.y - (_FogWallCenter.y + _FogWallMist.z)) / 14));
                m *= 1.0 - DepthDarkness(p.y);
                return saturate(m * max(_FogWallMist.y, 0));
            }
            // where the line from the camera to p first goes into the wall's rock
            float3 RockEntry(float3 p)
            {
                float2 c = _FogRockWall.xz - 0.5;
                float2 q = abs(p.xz - c), qc = abs(_WorldSpaceCameraPos.xz - c);
                float face = _FogRockWall.y + 0.5;
                float pa = q.x > q.y ? q.x : q.y;
                float ca = q.x > q.y ? qc.x : qc.y;
                float t = saturate((face - ca) / max(pa - ca, 0.001));
                return lerp(_WorldSpaceCameraPos, p, t);
            }

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            // color: the plate's own colour (FogWall.UpdatePlates) - rgb, and a = how much it takes over (0: the fog's)
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv * _Tiling.xy + _Tiling.zw + _Scroll.xy * _Time.y;
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv).r;
                // second, slower drift at a different scale so the wisps change shape
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * 0.5 + float2(0.31, 0.17) - _Scroll.yx * _Time.y * 0.7).r;
                half wisps = lerp(1.0, (n * 0.6 + n2 * 0.6) * 1.6 - 0.25, _NoiseAmount);
                half top = 1.0 - saturate((input.uv.y - _FadeTop) / max(1.0 - _FadeTop, 0.001));
                // the wispy layers thicken as the wall swells in; the solid outer layer (no wisps)
                // always stays fully solid, so the sky behind it never shows through
                half a = saturate(_Alpha * wisps * (1.0 + 0.25 * _FogPulse * _NoiseAmount)) * top;
                // Fog that lies inside solid rock (the boundary wall, or underground) can only be
                // seen down a tunnel or hole. Looking deeper in, it's dark, like the depths of the
                // passage, not glowing like daylight at the end of it. Looking back out towards the
                // land it keeps its daylight colour, so the way out fades into pale fog as usual.
                // (from 2 blocks behind the wall's face: the face itself is worn into hollows near
                // the top, and fog showing in those must stay pale like the rest)
                float3 p = input.positionWS;
                float2 d = abs(p.xz - (_FogRockWall.xz - 0.5)) - 0.5;
                float2 dc = abs(_WorldSpaceCameraPos.xz - (_FogRockWall.xz - 0.5)) - 0.5;
                float into = max(d.x, d.y), camInto = max(dc.x, dc.y);
                half dark = 0;
                float mouthY = p.y;
                half mouthMist = 0;
                // (only within the fog wall itself: the lid stretches far beyond, out past where any
                // rock is loaded, and with no rock there to look through it must stay plain fog)
                float2 fromFog = abs(p.xz - _FogWallCenter.xz);
                bool nearby = max(fromFog.x, fromFog.y) <= _FogOuterRadius;
                if (nearby && _FogRockWall.y > 0 && into >= _FogRockWall.y + 2 && p.y <= _FogRockWall.w - 1)
                {
                    dark = saturate((into - camInto) / 6.0 + 1.0); // pale only heading back out towards the land
                    // seen from out on the land: misted over like the cliff around the tunnel mouth
                    if (camInto < _FogRockWall.y)
                    {
                        float3 e = RockEntry(p);
                        mouthMist = WallMistAt(e);
                        mouthY = e.y;
                    }
                }
                // ...but the deeper you go into the wall, the darker even the way out gets, bit by
                // bit: from 8 blocks past the face, fully black by 64 blocks in. (Applies to all
                // the fog you can see, so there's no jump when the ring passes the wall's face.)
                if (_FogRockWall.y > 0 && _WorldSpaceCameraPos.y <= _FogRockWall.w)
                {
                    half sinking = smoothstep(8.0, 64.0, camInto - _FogRockWall.y);
                    dark = max(dark, sinking);
                }
                if (p.y < _FogUnderY) dark = 1;
                half3 col = _Color.rgb * (1 - dark);
                half3 mistCol = lerp(_MistSurfaceColor.rgb, _MistDeepColor.rgb, DepthDarkness(mouthY));
                col = lerp(col, mistCol, mouthMist);
                // the plate's own colour, where it has one (in rock: dark; under the sea: its murk)
                col = lerp(col, input.color.rgb, saturate(input.color.a));
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
