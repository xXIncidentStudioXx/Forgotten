// The torch's stick and head, lit the way the blocks are, so a torch stays in keeping with the
// world around it:
//  - the sky's light is plain grey (no blue tint), fading at night and dying away under cover
//    (_Sky: how much sky the torch's cell sees, 0..1, set per torch by Torches.cs),
//  - matte: diffuse only, no shine, no reflections,
//  - the sun only reaches it where it can see the sky,
//  - and the parts nearest the flame glow faintly with its fire (vertex colour r, from the mesh).
// Dropped and held things use it too. _Metal (2026-11-17, user: "ok lets make the igot metalic" - the Wrought Iron Ingot) gives a
// thing a metal's look: less of its own diffuse colour, a tight highlight of the sun and of nearby lights tinted by its colour,
// and a dull sheen of the sky that grows at grazing angles. 0 (everything else) leaves it matte.
Shader "Forgotten/Torch Wood"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Bump Strength", Float) = 1
        _Sky ("Sky Light", Range(0,1)) = 1
        _GlowColor ("Fire Glow", Color) = (1, 0.55, 0.25, 1)
        _Glow ("Fire Glow Strength", Range(0,2)) = 0.6
        _OwnLight ("Own Light Position", Vector) = (0, -100000, 0, 0)
        _EmberMap ("Coals (spilling over the head's top edge)", 2D) = "black" {}
        _EmberOffset ("Coals Offset", Vector) = (0, 0, 0, 0)
        _EmberSpill ("Coals Spill (texels down the sides)", Range(0,3)) = 1.3
        _Metal ("Metal (a dropped thing's shine)", Range(0,1)) = 0
        _SelfLit ("Lit by Itself (hot metal's glow)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_EmberMap); SAMPLER(sampler_EmberMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _BumpScale;
            half   _Sky;
            half4  _GlowColor;
            half   _Glow;
            float4 _OwnLight;     // where this torch's own light is (xyz, world); its glow stands in for it
            float4 _EmberOffset;  // the coals' flip-book offset (moved along with the top's, by TorchModel.Animate)
            half   _EmberSpill;
            half   _Metal;        // (a metal's shine - 2026-11-17)
            half   _SelfLit;      // (hot metal glowing: at least this much of its own colour, light or dark - 2026-11-21)
        CBUFFER_END
        float _NightDim;          // set by BlockWorld (0 by day)
        // Ghost sight (2026-10-27, user: "lets make ghost mode let u see in the dark instead of doing cave out lines"):
        // 0 normally, 1 in creative's ghost mode (set by GhostSight.cs). Everything is lit at least this much, a soft
        // flat light with a little shading by which way a face turns, so caves and night are plain to see.
        float _GhostSight;
        half GhostLight(float3 n) { return _GhostSight * 0.8 * (0.7 + 0.3 * dot(n, float3(0.3511, 0.8022, 0.4825))); }
        float _DayVivid;
        float _SunShadowDarken;
        // The sky's light dies away with depth, as the blocks' does (2026-11-23 20:19, user: "droped items also stick out in darkness": down a
        // ravine under open sky, a dropped thing saw the whole sky while the rock round it, past these heights, was black). The same heights
        // as the blocks' (_MistDarken, set by FogWall.cs: x where it starts, y where it's fully dark).
        float4 _MistDarken;
        half SkyDepthLight(float y)
        {
            half t = saturate((y - _MistDarken.x) / min(_MistDarken.y - _MistDarken.x, -0.01));
            return 1.0 - t * t * (3 - 2 * t);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;      // r = how near the fire this part is; g = height up a side of
                                                // the head (0..1); b = that side's height in blocks (0: no coals)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                half   glow       : TEXCOORD5;
                half2  side       : TEXCOORD6;  // (height up the head's side 0..1, side height in blocks)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS  = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                o.uv         = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor  = ComputeFogFactor(pos.positionCS.z);
                o.glow       = input.color.r;
                o.side       = input.color.gb;
                return o;
            }

            // The torch's own light sits inside its flame, right against the
            // wood, so it would light the wood through itself (its shadow can't catch something
            // that close); that light is left out and the fire glow lights the wood instead.
            // Told from the light itself: a light shining from exactly where the torch's own
            // light is, close by.
            bool FromOwnLight(Light l, float3 positionWS)
            {
                float3 toOwn = _OwnLight.xyz - positionWS;
                float d = length(toOwn);
                return d < 0.6 && dot(l.direction, toOwn / max(d, 1e-4)) > 0.995;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 albedo = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor).rgb;
                float3 faceNormal = normalize(input.normalWS);
                float3 tangent = normalize(input.tangentWS.xyz);
                float3 bitangent = cross(faceNormal, tangent) * input.tangentWS.w;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 n = normalize(TransformTangentToWorld(normalTS, half3x3(tangent, bitangent, faceNormal)));

                // the sky's light, taken as plain grey like the blocks', fading at night and under cover
                half3 sh = SampleSH(n);
                half skyHere = _Sky * SkyDepthLight(input.positionWS.y);   // (none deep down, as the blocks)
                half3 ambient = dot(sh, half3(0.299, 0.587, 0.114)).xxx * skyHere * (1.0 - _NightDim);

                // the sun, only where the torch can see the sky
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS + faceNormal * 0.02);
                Light sun = GetMainLight(shadowCoord, input.positionWS, half4(1,1,1,1));
                half sunVisible = smoothstep(0.82, 0.95, skyHere);
                half sunReach = sun.shadowAttenuation * saturate(dot(n, sun.direction)) * sunVisible;
                half3 light = ambient + sun.color * sun.distanceAttenuation * sunReach;
                // shade deepens by day where the sun doesn't reach (as the blocks do)
                light *= 1.0 - _SunShadowDarken * (1.0 - saturate(sunReach * 2.5)) * (1.0 - _NightDim);

                // a metal's shine (2026-11-17): the view, and its colour's hue to tint the highlights (half towards white)
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 metalTint = lerp(half3(1, 1, 1), albedo / max(0.001, max(albedo.r, max(albedo.g, albedo.b))), 0.5);
                half3 metalSpec = 0;
                if (_Metal > 0)
                {
                    half ndh = saturate(dot(n, normalize(sun.direction + V)));
                    metalSpec += sun.color * sun.distanceAttenuation * sunReach * (pow(ndh, 40.0) * 1.1 + pow(ndh, 6.0) * 0.12);
                }
                // torches and other lights
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint count = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light l = GetAdditionalLight(li, input.positionWS, half4(1,1,1,1));
                    light += l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction));
                }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));
                    if (!FromOwnLight(l, input.positionWS))
                    {
                        light += l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction));
                        if (_Metal > 0)   // (a metal catches nearby lights too: its strength capped at 1, so a torch close by can't blow it out)
                        {
                            half3 lc = l.color / max(1.0, max(l.color.r, max(l.color.g, l.color.b)));
                            metalSpec += lc * saturate(l.distanceAttenuation) * l.shadowAttenuation * saturate(dot(n, l.direction) * 4.0)
                                       * pow(saturate(dot(n, normalize(l.direction + V))), 40.0) * 0.8;
                        }
                    }
                LIGHT_LOOP_END
            #endif

                half3 color = albedo * light;
                if (_Metal > 0)   // (a metal: less of its diffuse colour, its highlights, and a dull sheen of the sky)
                {
                    half fres = pow(1.0 - saturate(dot(n, V)), 3.0);
                    color = color * (1.0 - 0.3 * _Metal) + metalTint * (metalSpec + ambient * (0.18 + 0.5 * fres)) * _Metal;
                }
                // its own fire, warming the wrap and the top of the stick from just above
                color += albedo * _GlowColor.rgb * (_Glow * input.glow);
                // the coals on top spill over its edge a little: down the top texel or two of the
                // head's sides, ragged, each column's spill shifting as the coals' flip-book turns
                if (input.side.y > 0.001)
                {
                    half below = (1.0 - input.side.x) * input.side.y * 32.0;   // texels down from the top edge
                    float column = floor(input.uv.x * 32.0);
                    float frame = floor(_Time.y * 3.0);
                    half rnd = frac(sin(column * 12.9898 + frame * 78.233) * 43758.5453);
                    half spill = _EmberSpill * (0.35 + rnd);                    // this column's reach
                    if (floor(below) < floor(spill))
                    {
                        half3 coals = SAMPLE_TEXTURE2D(_EmberMap, sampler_EmberMap, input.uv + _EmberOffset.xy).rgb;
                        color = coals * (floor(below) < 0.5 ? 1.0 : 0.7);      // (dimmer further down)
                    }
                }
                color = max(color, albedo * _SelfLit);   // (hot metal: lit by its own glow, seen in the dark - 2026-11-21)
                color = max(color, albedo * GhostLight(faceNormal));   // (ghost sight: seen in the dark)
                color = MixFog(color, input.fogFactor);
                half luma = dot(color, half3(0.299, 0.587, 0.114));
                color = max(lerp(luma.xxx, color, 1.0 + _DayVivid), 0.0);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 nrm = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - p);
            #else
                float3 dir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(p, nrm, dir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }
            half4 frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes input) { UNITY_SETUP_INSTANCE_ID(input); Varyings o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 frag(Varyings input) : SV_Target { return half4(NormalizeNormalPerPixel(input.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
