// Forgotten/Wall Text
//
// The menu's writing on the tunnel walls (TextMesh text, see MenuBackdrop). Like Unity's own
// text shader, but it's hidden behind anything in front of it, so the writing round a corner
// or on the far side of a wall can't be seen through the rock. Unlit; the colour comes from
// the text itself, the shape from the font.
Shader "Forgotten/Wall Text"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a; // the font's glyphs
                // crisp edges: the soft edge of each glyph narrowed to about a pixel on screen
                half w = clamp(fwidth(a) * 0.75, 0.02, 0.5);
                a = smoothstep(0.5 - w, 0.5 + w, a);
                return half4(i.color.rgb, i.color.a * a);
            }
            ENDHLSL
        }
    }
}
