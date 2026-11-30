// Forgotten/Wall Impostor
//
// A stand-in for the far boundary wall (built by WallImpostor.cs): the wall's inside faces and
// its flat top as a few huge grey quads, so the wall can be seen over the fog from anywhere
// without keeping hundreds of chunks of stone loaded. Close to you, where the real wall's
// chunks are loaded, it cuts itself away (it sits just behind the real face, so the two
// never fight). Drawn with the real stone's own texture and bumps (one to a block, each face
// turned like the real blocks' are) and lit the way the block shader lights them - grey sky
// light, the sun and its shadows, deeper shade by day, darker at night, the same ground mist -
// so where the stand-in meets the real wall the two look the same.
// It casts the sun's shadow too (the ShadowCaster pass, 2026-10-27), cut away near you like the rest.
Shader "Forgotten/Wall Impostor"
{
    Properties
    {
        _Color ("Stone Colour (tint over the texture, or the colour without one)", Color) = (1, 1, 1, 1)
        _Speckle ("Per-Block Speckle (without a texture)", Range(0, 0.3)) = 0.08
        _BaseMap ("Stone Texture", 2D) = "white" {}
        [Normal] _BumpMap ("Stone Normal Map", 2D) = "bump" {}
        _BumpScale ("Bump Strength", Float) = 1
        _HasTex ("Has Texture", Float) = 0
        _Turn ("Turn Each Face At Random (0 = keep upright, e.g. grass sides)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half  _Speckle;
            float4 _BaseMap_ST;
            half  _BumpScale;
            half  _HasTex;
            half  _Turn;   // (the far land's grass sides stay upright, 2026-10-27)
        CBUFFER_END

        float _WallImpostorClear;   // square distance around the camera where the real wall is loaded
        float3 _WallImpostorViewer; // the point the world loads around (the player)

        // Cut away where the real wall's chunks are loaded.
        void ClipNearViewer(float3 p)
        {
            float2 d = abs(p.xz - _WallImpostorViewer.xz);
            clip(max(d.x, d.y) - _WallImpostorClear);
        }
        ENDHLSL

        Pass
        {
            Name "Impostor"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _DayVivid, _SunShadowDarken;   // (set by BlockWorld, as for the blocks)
            // The season (2026-10-29, set by BlockWorld from the Calendar): green things turn towards _SeasonColor.rgb, as far as .a -
            // yellowed in summer, orange-brown in autumn, dead grey-brown in winter. Only green texels turn (grass, leaves, plants), each
            // keeping its own brightness.
            float4 _SeasonColor;
            float _SnowCover;   // (snow lying on open ground - set by BlockWorld, 2026-10-29 17:03)
            half3 SeasonShift(half3 c)
            {
                half w = saturate((c.g - max(c.r, c.b)) * 8.0) * _SeasonColor.a;
                if (w <= 0.001) return c;
                half l = dot(c, half3(0.299, 0.587, 0.114));
                half tl = max(dot(_SeasonColor.rgb, half3(0.299, 0.587, 0.114)), 0.01);
                return lerp(c, _SeasonColor.rgb * (l / tl), w);
            }

            // Ground mist (the same as the block shader's; set every frame by FogWall.cs).
            float4 _FogWallCenter, _FogWallMist, _MistSurfaceColor, _MistDeepColor, _MistDarken;
            float  _NightDim;
            float4 _FogRockWall;   // (the boundary wall: x, z = centre, y = distance to its face; set by FogWall.cs)

            half DepthDarkness(float y)
            {
                half t = saturate((y - _MistDarken.x) / min(_MistDarken.y - _MistDarken.x, -0.01));
                return t * t * (3 - 2 * t);
            }
            // No mist where the boundary wall stands between this spot and the fog wall (2026-10-27, user: "lighting
            // bug" - "the line of light at the bottom of the wall"): there the fog wall lies inside the rock, so there's
            // no fog behind to fade into, and the mist only made a pale glow along the wall's foot and its face.
            // gap = blocks out to the wall's face, fogAhead = blocks out to the fog wall; the mist fades over 3 blocks.
            half NotBehindRock(float3 p, float squareDist)
            {
                if (_FogRockWall.y <= 0) return 1;
                float2 rr = abs(p.xz - (_FogRockWall.xz - 0.5)) - 0.5;
                float gap = _FogRockWall.y - max(rr.x, rr.y);
                float fogAhead = _FogWallCenter.w - squareDist;
                return saturate((gap - fogAhead) / 3.0 + 1.0);
            }
            half WallMistAt(float3 p)
            {
                if (_FogWallMist.y <= 0) return 0;
                float2 d = abs(p.xz - _FogWallCenter.xz);
                half m = saturate((max(d.x, d.y) - (_FogWallCenter.w - _FogWallMist.x)) / max(_FogWallMist.x, 0.01));
                m = m * m * (3 - 2 * m);
                m *= lerp(0.55, 1.0, saturate(1 - (p.y - (_FogWallCenter.y + _FogWallMist.z)) / 16));
                m *= lerp(1.0, 0.6, saturate((p.y - (_FogWallCenter.y + _FogWallMist.z)) / 14));
                m *= 1.0 - DepthDarkness(p.y);
                m *= NotBehindRock(p, max(d.x, d.y));   // (none where the boundary wall comes before the fog)
                return saturate(m * _FogWallMist.y);
            }

            float Hash3(float3 p)
            {
                p = frac(p * float3(443.897, 441.423, 437.195));
                p += dot(p, p.yzx + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                ClipNearViewer(i.positionWS);
                half3 n = normalize(i.normalWS);
                float3 cell = floor(i.positionWS - n * 0.5);
                half3 albedo;
                half3 nrm = n;
                if (_HasTex > 0.5)
                {
                    // the face's own block of texture, laid out like a real block face
                    float3 p = i.positionWS;
                    float2 uv; float3 tU, tV;
                    if (abs(n.x) > 0.5)      { uv = float2(p.z * -sign(n.x), p.y); tU = float3(0, 0, -sign(n.x)); tV = float3(0, 1, 0); }
                    else if (abs(n.z) > 0.5) { uv = float2(p.x * sign(n.z), p.y);  tU = float3(sign(n.z), 0, 0);  tV = float3(0, 1, 0); }
                    else                     { uv = float2(p.x, p.z);               tU = float3(1, 0, 0);          tV = float3(0, 0, 1); }
                    // turned a quarter turn at random per face, as the real stone's faces are
                    float turn = _Turn > 0.5 ? floor(Hash3(cell + n * 7.31) * 4.0) : 0.0;
                    float2 f = frac(uv) - 0.5;
                    float2 dx = ddx(uv), dy = ddy(uv);
                    float2 r = f; float2 rdx = dx, rdy = dy;
                    if (turn == 1) { r = float2(-f.y, f.x); rdx = float2(-dx.y, dx.x); rdy = float2(-dy.y, dy.x); }
                    else if (turn == 2) { r = -f; rdx = -dx; rdy = -dy; }
                    else if (turn == 3) { r = float2(f.y, -f.x); rdx = float2(dx.y, -dx.x); rdy = float2(dy.y, -dy.x); }
                    float2 tuv = r + 0.5;
                    // (sampled with the slopes of the unbroken uv, so no lines where blocks meet)
                    albedo = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, tuv, rdx, rdy).rgb * _Color.rgb;
                    half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, tuv, rdx, rdy), _BumpScale);
                    // the bumps turn with the texture
                    if (turn == 1) nt.xy = half2(nt.y, -nt.x);
                    else if (turn == 2) nt.xy = -nt.xy;
                    else if (turn == 3) nt.xy = half2(-nt.y, nt.x);
                    nrm = normalize(tU * nt.x + tV * nt.y + n * nt.z);
                }
                else
                {
                    // no texture: one speckle per block, like the stone blurred by distance
                    albedo = _Color.rgb * (1.0 + (Hash3(cell) - 0.5) * 2.0 * _Speckle);
                }

                albedo = SeasonShift(albedo);   // (the season's turn of green things, as the blocks have it - 2026-10-29)
                // snow on the far land's tops too (not on water: its blue)
                if (_SnowCover > 0.001 && n.y > 0.5 && !(albedo.b > albedo.r + 0.08 && albedo.b >= albedo.g))
                    albedo = lerp(albedo, half3(0.86, 0.89, 0.94), saturate(_SnowCover * 1.1 - 0.05));

                // lit as the block shader lights open stone: plain grey sky light, the sun (and its
                // shadows, where the shadow map reaches), deeper shade by day where the sun isn't
                half3 sh = SampleSH(nrm);
                half depthLight = 1.0 - DepthDarkness(i.positionWS.y);   // (deep down, light dies away, as for the blocks)
                half3 light = dot(sh, half3(0.299, 0.587, 0.114)).xxx * (1.0 - _NightDim) * depthLight;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS + n * 0.06 + _MainLightPosition.xyz * (0.18 + 0.0025 * distance(i.positionWS, GetCameraPositionWS()))));
                half sunReach = sun.shadowAttenuation * saturate(dot(n, sun.direction)) * depthLight;
                light += sun.color * sun.distanceAttenuation * sun.shadowAttenuation * saturate(dot(nrm, sun.direction)) * depthLight;
                half3 col = albedo * light;
                col *= 1.0 - _SunShadowDarken * (1.0 - saturate(sunReach * 2.5)) * (1.0 - _NightDim);
                half luma = dot(col, half3(0.299, 0.587, 0.114));
                col = max(lerp(luma.xxx, col, 1.0 + _DayVivid), 0.0);

                // the same mist the real blocks sink into
                half3 mist = lerp(_MistSurfaceColor.rgb, _MistDeepColor.rgb, DepthDarkness(i.positionWS.y));
                col = lerp(col, mist, WallMistAt(cell + 0.5));
                return half4(col, 1);
            }
            ENDHLSL
        }

        // Its shadow (2026-10-27, user: "can we make the fake wall block light?"): the far wall casts into the sun's
        // shadow map like the real stone, so a low sun behind or along it no longer shines through where the real
        // wall isn't loaded. Cut away near you the same way, so it never shades over the real wall's own shadow.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 toLight = normalize(_LightPosition - o.positionWS);
            #else
                float3 toLight = _LightDirection;
            #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS, normalWS, toLight));
            #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return o;
            }
            half4 frag(Varyings i) : SV_Target { ClipNearViewer(i.positionWS); return 0; }
            ENDHLSL
        }

        // Depth (for effects that read the depth texture), cut away the same way.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half frag(Varyings i) : SV_Target { ClipNearViewer(i.positionWS); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                ClipNearViewer(i.positionWS);
                return half4(NormalizeNormalPerPixel(i.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
