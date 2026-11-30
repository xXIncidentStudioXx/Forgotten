// The pale slime's jelly: see-through, and lit the way the blocks and the torch are, so it stays in
// keeping with the world round it, by night as by day:
//  - the sky's light is plain grey, fading at night and dying away under cover (_Sky: how much sky
//    the slime sees, 0..1, set per slime by PaleSlime.cs - as the torch's is),
//  - matte: diffuse only, no shine, no reflections,
//  - the sun only reaches it where it can see the sky; torches (and its own fire) light it,
//  - fogged like everything else,
//  - drawn after the fog wall (Transparent+10), so what's behind it in the fog stays in the fog,
//  - and the faintest glow of its own (_Emission).
Shader "Forgotten/Slime Jelly"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint (alpha: how solid)", Color) = (1,1,1,0.58)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Bump Strength", Float) = 1
        _Sky ("Sky Light", Range(0,1)) = 1
        _Emission ("Own Glow", Color) = (0.012, 0.024, 0.008, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _BumpScale;
            half   _Sky;
            half4  _Emission;
        CBUFFER_END
        float _NightDim;          // set by BlockWorld (0 by day)
        float _DayVivid;
        float _SunShadowDarken;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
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
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half3 albedo = tex.rgb;
                float3 faceNormal = normalize(input.normalWS);
                float3 tangent = normalize(input.tangentWS.xyz);
                float3 bitangent = cross(faceNormal, tangent) * input.tangentWS.w;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 n = normalize(TransformTangentToWorld(normalTS, half3x3(tangent, bitangent, faceNormal)));

                // the sky's light, plain grey like the blocks', fading at night and under cover
                half3 sh = SampleSH(n);
                half3 ambient = dot(sh, half3(0.299, 0.587, 0.114)).xxx * _Sky * (1.0 - _NightDim);

                // the sun, only where it can see the sky
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS + faceNormal * 0.02);
                Light sun = GetMainLight(shadowCoord, input.positionWS, half4(1,1,1,1));
                half sunVisible = smoothstep(0.82, 0.95, _Sky);
                half sunReach = sun.shadowAttenuation * saturate(dot(n, sun.direction)) * sunVisible;
                half3 light = ambient + sun.color * sun.distanceAttenuation * sunReach;
                light *= 1.0 - _SunShadowDarken * (1.0 - saturate(sunReach * 2.5)) * (1.0 - _NightDim);

                // torches, its own fire, other lights
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint count = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                {
                    Light l = GetAdditionalLight(li, input.positionWS, half4(1,1,1,1));
                    light += l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction) * 0.5 + 0.5);
                }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));
                    // (light soaks through jelly a little: half lit even facing away)
                    light += l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction) * 0.5 + 0.5);
                LIGHT_LOOP_END
            #endif

                half3 color = albedo * light + _Emission.rgb;
                color = MixFog(color, input.fogFactor);
                half luma = dot(color, half3(0.299, 0.587, 0.114));
                color = max(lerp(luma.xxx, color, 1.0 + _DayVivid), 0.0);
                return half4(color, tex.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
