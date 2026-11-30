// A beast's eye that shines (2026-11-07, user: "Lets make the eyes very refective" - the spider's): lit the way the beasts' skins are
// (Torch Wood: grey sky light fading at night and under cover, the sun only where it sees the sky, torches), but glossy -
//  - a hard bright glint of every light on it (Blinn-Phong, _Shine tight, _Gloss strong), the sun's only where it reaches,
//  - eyeshine: light thrown straight back the way it came, as a spider's eyes catch a torch - strongest when the light is behind you,
//    looking at it (the light's direction close to the view's), tinted _ShineColor, _EyeShine strong, _ShineTight how close,
//  - a faint gleam at a slant (fresnel, of the sky's light) so it reads as wet and glassy even out of the glare,
//  - no shine at all where no light reaches: in the dark it's black, till your torch finds it.
// Dark in the dark (2026-11-10, user: "there eye are just white in the dark witch is wierd"): its eyes are flat square faces, so a glint
// lit a whole face at once - near white. Now the shine is a dull red-brown, much weaker, scaled by the eye's own dark colour and held
// to a little over what the light on it gives (ShineCap), so in a cave they stay black-red: a dull wet glint as your torch passes, no
// white squares.
// Same _BaseMap / _BaseColor / _Sky as the skins' so OwnMaterials copies, tints (a hurt flash) and sets sky light on it alike.
Shader "Forgotten/Beast Eye"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Sky ("Sky Light", Range(0,1)) = 1
        _Shine ("Glint Tightness", Range(8,1024)) = 400
        _Gloss ("Glint Strength", Range(0,8)) = 0.6
        _ShineColor ("Eyeshine Tint", Color) = (0.55, 0.12, 0.06, 1)
        _EyeShine ("Eyeshine Strength", Range(0,8)) = 0.5
        _ShineTight ("Eyeshine Tightness", Range(1,256)) = 48
        _Gleam ("Slant Gleam", Range(0,2)) = 0.15
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _Sky;
            half   _Shine;
            half   _Gloss;
            half4  _ShineColor;
            half   _EyeShine;
            half   _ShineTight;
            half   _Gleam;
        CBUFFER_END
        float _NightDim;          // set by BlockWorld (0 by day)
        float _GhostSight;        // (GhostSight.cs: creative's ghost sees in the dark)
        float _DayVivid;
        float _SunShadowDarken;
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
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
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
                o.uv         = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor  = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // one light on it: its share of plain diffuse, its glint, and the eyeshine it throws back toward v
            void Shine(half3 lightColor, half reach, float3 l, float3 n, float3 v, inout half3 diffuse, inout half3 shine)
            {
                half nl = saturate(dot(n, l));
                diffuse += lightColor * reach * nl;
                float3 h = normalize(l + v);
                shine += lightColor * reach * (_Gloss * pow(saturate(dot(n, h)), _Shine) * step(0.0, dot(n, l)));
                // (eyeshine: back the way it came - the light lined up with your view - from the front of the eye only)
                shine += lightColor * reach * _ShineColor.rgb * (_EyeShine * pow(saturate(dot(l, v)), _ShineTight) * saturate(dot(n, v) * 2.0));
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 albedo = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor).rgb;
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));

                // the sky's light, plain grey, fading at night and under cover
                half3 sh = SampleSH(n);
                half skyLum = dot(sh, half3(0.299, 0.587, 0.114)) * _Sky * (1.0 - _NightDim);
                half3 diffuse = skyLum.xxx;
                half3 shine = 0;

                // the sun, only where it can see the sky
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS + n * 0.02);
                Light sun = GetMainLight(shadowCoord, input.positionWS, half4(1,1,1,1));
                half sunVisible = smoothstep(0.82, 0.95, _Sky);
                Shine(sun.color, sun.distanceAttenuation * sun.shadowAttenuation * sunVisible, sun.direction, n, v, diffuse, shine);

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
                    Shine(l.color, l.distanceAttenuation * l.shadowAttenuation, l.direction, n, v, diffuse, shine);
                }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));
                    Shine(l.color, l.distanceAttenuation * l.shadowAttenuation, l.direction, n, v, diffuse, shine);
                LIGHT_LOOP_END
            #endif

                // a faint gleam at a slant, of whatever light is about (it's wet and glassy)
                half fres = pow(1.0 - saturate(dot(n, v)), 4.0);
                half lum = dot(diffuse, half3(0.299, 0.587, 0.114));
                shine += lum.xxx * (_Gleam * fres);

                // (held down: never more than a little over the plain lit eye, and tinted by its own dark colour - no white faces)
                half lit = dot(albedo * diffuse, half3(0.299, 0.587, 0.114));
                shine *= 0.35 + albedo * 1.5;
                shine = min(shine, (lit * 1.5 + 0.04).xxx);
                half3 color = albedo * diffuse + shine;
                color = max(color, albedo * _GhostSight * 0.8);   // (ghost sight: seen in the dark)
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
