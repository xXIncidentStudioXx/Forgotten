// Forgotten/Square Sun Sky
//
// Skybox with a hard-edged square sun and a faint square glow around it.
// The sky fades from the zenith colour down to the horizon colour, which is
// set to the fog colour so thick fog blends seamlessly into the sky.
// _SunDir is set every frame by BlockWorld from the scene's directional light.
// At night (BlockWorld's day cycle) the sky darkens, pixel stars come out, and a square
// moon opposite the sun shows its phase: _MoonPhase 0 = new, 0.25 = first quarter,
// 0.5 = full, 0.75 = last quarter.
Shader "Forgotten/Square Sun Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.68, 0.74, 0.82, 1)
        _HorizonColor ("Horizon (fog)", Color) = (0.9, 0.91, 0.92, 1)
        _HorizonBlend ("Horizon Blend", Range(0.01, 1)) = 0.6
        _SunColor ("Sun", Color) = (1, 0.97, 0.88, 1)
        _SunSize ("Sun Size", Range(0.005, 0.3)) = 0.04
        _SunGlow ("Sun Glow", Range(0, 1)) = 0.3
        _SunDir ("Direction To Sun", Vector) = (0.3, 0.6, 0.4, 0)
        _MoonDir ("Direction To Moon", Vector) = (-0.3, -0.6, -0.4, 0)
        _MoonColor ("Moon", Color) = (0.82, 0.86, 0.92, 1)
        _MoonSize ("Moon Size", Range(0.005, 0.3)) = 0.035
        _MoonPhase ("Moon Phase (0 new, 0.5 full)", Range(0, 1)) = 0.5
        _Night ("Night (0 day, 1 night)", Range(0, 1)) = 0
        _StarAmount ("Stars", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _ZenithColor, _HorizonColor, _SunColor, _SunDir;
            float _HorizonBlend, _SunSize, _SunGlow;
            float4 _MoonDir, _MoonColor;
            float _MoonSize, _MoonPhase, _Night, _StarAmount;
            sampler2D _MoonTex;   // 32x32 moon picture (made by BlockWorld)
            float _HasMoonTex;

            float Hash3(float3 p)
            {
                p = frac(p * float3(443.897, 441.423, 437.195));
                p += dot(p, p.yzx + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            // Square on the sky facing direction s: x, y in its own plane, divided by how far along s.
            float2 SquarePos(float3 d, float3 s, out float facing)
            {
                float3 worldUp = abs(s.y) > 0.99 ? float3(1, 0, 0) : float3(0, 1, 0);
                float3 right = normalize(cross(worldUp, s));
                float3 up = cross(s, right);
                facing = dot(d, s);
                return float2(dot(d, right), dot(d, up)) / max(facing, 1e-4);
            }
            float _SkyDarkness; // global, set by BlockWorld: 0 at the surface, 1 deep underground

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);

                // Sky gradient: fog colour at and below the horizon, zenith colour overhead.
                float t = saturate(d.y / _HorizonBlend);
                t = t * t * (3 - 2 * t);
                float3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, t);

                // Square sun: project the view direction onto a plane facing the sun,
                // then use the larger of the two offsets (a square instead of a circle).
                float3 s = normalize(_SunDir.xyz);
                float3 worldUp = abs(s.y) > 0.99 ? float3(1, 0, 0) : float3(0, 1, 0);
                float3 right = normalize(cross(worldUp, s));
                float3 up = cross(s, right);

                float facing = dot(d, s);
                if (facing > 0)
                {
                    float2 p = float2(dot(d, right), dot(d, up)) / facing;
                    float m = max(abs(p.x), abs(p.y));

                    // Haze swallows the sun as it nears the horizon.
                    float visible = saturate((d.y + 0.03) / (_HorizonBlend * 0.5));

                    float glow = saturate(1 - m / (_SunSize * 5));
                    col += _SunColor.rgb * glow * glow * _SunGlow * visible;
                    if (m < _SunSize) col = lerp(col, _SunColor.rgb, visible);
                }

                // Night: stars (square pixels, fixed to the sky), then the moon.
                if (_Night > 0.001)
                {
                    float3 cell = floor(d * 140.0);
                    float h = Hash3(cell);
                    float star = step(1.0 - 0.012 * _StarAmount, h) * saturate(d.y * 4.0);
                    col += star * (0.15 + 0.35 * Hash3(cell + 7.0)) * _Night;   // faint

                    float mf;
                    float2 mp = SquarePos(d, normalize(_MoonDir.xyz), mf);
                    if (mf > 0)
                    {
                        float m = max(abs(mp.x), abs(mp.y));
                        float visible = saturate((d.y + 0.03) / (_HorizonBlend * 0.5)) * _Night;
                        // faint glow around the moon
                        float glow = saturate(1 - m / (_MoonSize * 4));
                        float lit = abs(_MoonPhase - 0.5) * -2 + 1; // 0 new .. 1 full
                        col += _MoonColor.rgb * glow * glow * 0.1 * lit * lit * visible; // brighter halo nearer full moon
                        if (m < _MoonSize)
                        {
                            // 32x32 pixel moon, like the block textures
                            float2 px = floor((mp / _MoonSize * 0.5 + 0.5) * 32.0);
                            px = clamp(px, 0.0, 31.0);
                            float u = (px.x + 0.5) / 16.0 - 1.0;           // -1 left .. 1 right
                            float crater = _HasMoonTex > 0.5
                                ? tex2Dlod(_MoonTex, float4((px + 0.5) / 32.0, 0, 0)).r / 0.82
                                : (Hash3(float3(px, 3.1)) < 0.22 ? 0.72 : 1.0);
                            // phase: waxing lights the right side, waning the left
                            float k = cos(_MoonPhase * 6.2832);
                            float shade = _MoonPhase < 0.5 ? step(k, u) : step(u, -k);
                            float3 moon = _MoonColor.rgb * 0.75 * crater * lerp(0.02, 1.0, shade); // dark side barely shows
                            col = lerp(col, moon, visible);
                        }
                    }
                }

                // The bottom half of the sky is fog at the surface (so from up high, whatever lies
                // past the fog is just more fog) and turns black as you go underground.
                col *= 1 - saturate(-d.y / 0.06) * saturate(_SkyDarkness * 3);
                // And the whole sky darkens as you go underground (same heights as the fog),
                // so it never shows through the fog in the caves.
                col *= 1 - _SkyDarkness;

                return float4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
