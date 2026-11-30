// Forgotten/Clouds
//
// Blocky, piled-up clouds (built by Clouds.cs): tops bright, sides a little darker and
// darkening towards the bottom of the cloud, undersides darkest. Unlit, slightly see-through, and fading into the horizon colour
// with distance so the edge of the cloud layer is never seen.
Shader "Forgotten/Clouds"
{
    Properties
    {
        _Color ("Colour", Color) = (0.8, 0.81, 0.83, 1)
        _HorizonColor ("Horizon Colour", Color) = (0.8, 0.8, 0.8, 1)
        _Alpha ("Opacity", Range(0, 1)) = 0.85
        _FadeStart ("Fade Starts (blocks away)", Float) = 120
        _FadeEnd ("Gone At (blocks away)", Float) = 260
        _CloudHeight ("Tallest Cloud (blocks)", Float) = 15
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Clouds"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _HorizonColor;
                half  _Alpha;
                float _FadeStart;
                float _FadeEnd;
                float _CloudHeight;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float height : TEXCOORD2; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.height = input.positionOS.y;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = input.normalWS;
                half shade = n.y > 0.5 ? 1.0 : n.y < -0.5 ? 0.62 : (abs(n.x) > 0.5 ? 0.86 : 0.78);
                // lower down the cloud is in its own shade; higher up catches the light
                half up = saturate(input.height / max(_CloudHeight, 0.5));
                if (n.y > -0.5) shade *= lerp(0.8, 1.04, up);
                half3 col = _Color.rgb * shade;
                float dist = length(input.positionWS.xz - _WorldSpaceCameraPos.xz);
                half f = saturate((dist - _FadeStart) / max(_FadeEnd - _FadeStart, 1.0));
                col = lerp(col, _HorizonColor.rgb, f * 0.8);
                return half4(col, _Alpha * (1.0 - f * f));
            }
            ENDHLSL
        }
    }
}
