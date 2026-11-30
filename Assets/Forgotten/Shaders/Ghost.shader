// A see-through stand-in for something about to be put down (a torch, a pale slime): its own
// texture, faint, lit only roughly - brighter where the sky reaches (_Sky), dimmer at night - and
// fogged like everything else, so it reads as "this will go here" without looking real.
// (Blocks about to be put down use their own block shader, made see-through: see BlockInteractor.)
Shader "Forgotten/Ghost"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint (alpha: how faint)", Color) = (1,1,1,0.45)
        _Sky ("Sky Light", Range(0,1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "IgnoreProjector"="True" }
        Pass
        {
            Name "Ghost"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _Sky;
                half   _Cull;
            CBUFFER_END
            float _NightDim;   // set by BlockWorld (0 by day)

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fogFactor : TEXCOORD1; half shade : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                o.shade = n.y > 0.5 ? 1.0 : n.y < -0.5 ? 0.6 : (abs(n.x) > 0.5 ? 0.85 : 0.75);   // (faces shaded a little, like blocks)
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half light = lerp(0.3, 1.0, _Sky) * (1.0 - _NightDim * 0.7) * input.shade;
                half3 color = MixFog(tex.rgb * light, input.fogFactor);
                return half4(color, tex.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
