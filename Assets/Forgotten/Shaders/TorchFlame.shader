// Forgotten/Torch Flame
//
// A torch's flame: a flip-book of pixel-art frames (a vertical strip, frame 0 at the bottom)
// shown on two crossed planes, stepping from frame to frame by itself. Each torch starts at its
// own frame (taken from where it is), so they don't all flicker together. Unlit and
// see-through: the flame's shape is cut from the frame, and the fire itself is only partly
// there - its hot middle more than its edges - seen from both sides.
// Each plane is cut across into three segments: the higher ones sway more (the lowest only a
// little), each torch swaying in its own time.
Shader "Forgotten/Torch Flame"
{
    Properties
    {
        _MainTex ("Flip-book (frames stacked upwards)", 2D) = "white" {}
        _Frames ("Frames", Float) = 16
        _Fps ("Frames a second", Float) = 12
        _Cutoff ("Cut-off", Range(0, 1)) = 0.5
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Opacity ("How solid the fire is", Range(0, 1)) = 0.7
        _Sway ("Sway (blocks, at the tip)", Range(0, 0.05)) = 0.014
        _SwaySpeed ("Sway Speed", Float) = 1
        _TipUp ("Tip Up (on a wall)", Range(0, 0.3)) = 0.16
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Frames, _Fps, _Cutoff, _Opacity, _Sway, _SwaySpeed, _TipUp;
                half4 _Tint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                // which frame: by the clock, from a start of this torch's own
                float3 at = TransformObjectToWorld(float3(0, 0, 0));
                float start = frac(sin(dot(floor(at.xz * 2.0) + floor(at.y * 2.0), float2(12.9898, 78.233))) * 43758.5453) * _Frames;
                // the sway: the tip moves most, the cut across the middle a little, the base not
                // at all; two slow waves of their own for each torch, so it wanders rather than ticks
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                float bend = pow(saturate(i.uv.y), 1.6);   // (each segment higher up moves more)
                float t = _Time.y * _SwaySpeed + start * 3.1;
                float2 sway = float2(sin(t * 1.7) + 0.5 * sin(t * 3.1 + 1.3), cos(t * 1.3) + 0.5 * sin(t * 2.3 + 0.7)) / 1.5;
                p.xz += sway * (_Sway * bend);
                // leaning out from a wall: the upper halves turn their tops back up a little
                // (the lean is read from the flame's own up; standing torches don't lean, so it's 0)
                float3 up = normalize(mul((float3x3)UNITY_MATRIX_M, float3(0, 1, 0)));
                p.xz -= up.xz * (_TipUp * pow(saturate(i.uv.y), 1.4));   // (all three segments, curving up from the head)
                o.positionCS = TransformWorldToHClip(p);
                float frame = floor(fmod(_Time.y * _Fps + start, _Frames));
                o.uv = float2(i.uv.x, (i.uv.y + frame) / _Frames);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(c.a - _Cutoff);
                half hot = dot(c.rgb, half3(0.299, 0.587, 0.114));   // the bright core is the most solid
                return half4(c.rgb * _Tint.rgb, _Opacity * lerp(0.55, 1.0, saturate(hot * 1.2)));
            }
            ENDHLSL
        }
    }
}
