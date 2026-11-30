// Forgotten/Pixel Lit Block
//
// URP lit shader for blocks where lighting and shadows are calculated once per
// texture pixel instead of once per screen pixel. Every world position used for
// lighting is snapped to the centre of the texel it falls in (32 texels per block
// by default), so light falloff and shadow edges step in the same 32x32 grid as
// the textures. An optional 32x32 normal map adds surface relief, also one
// value per texel. Lighting is matte (no shine or reflections - except blocks given _Shine,
// obsidian) and uses URP's own
// light loop, so the sun, point/spot lights,
// shadows, Forward+, SSAO and fog all work as normal.
Shader "Forgotten/Pixel Lit Block"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor]   _BaseColor ("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 3)) = 1
        [HideInInspector] _BreakProxy ("Is Break Proxy", Float) = 0
        _Emission ("Glow (lava)", Range(0, 1)) = 0
        _Frames ("Animation Frames (stacked bottom to top)", Float) = 1
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 0
        [HideInInspector] _ZWriteMode ("ZWrite", Float) = 1
        _FrameRate ("Animation Frames Per Second", Float) = 6
        _Smoothness ("Smoothness", Range(0,1)) = 0.05
        _Shine ("Shine (glassy blocks: obsidian)", Range(0,1)) = 0
        _TexelDensity ("Texels Per Block", Float) = 32
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("See-through Gaps (leaves)", Float) = 0
        _Cutoff ("Gap Cutoff", Range(0, 1)) = 0.5
        [ToggleUI] _TexAlpha ("See-through by the Texture's Alpha (glass)", Float) = 0
        _Wind ("Wind Sway (leaves, grass)", Range(0, 0.3)) = 0
        [ToggleUI] _WindBend ("Wind Bends From the Foot (grass)", Float) = 0
        [ToggleUI] _CastShadows ("Casts Shadows", Float) = 1
        _LightThrough ("Sunlight Glowing Through Leaves", Range(0, 1)) = 0.5
        // Grass sides: the dirt under the grass band is drawn from this texture, turned per block
        // like every other block (the mesher packs the turn into the texture coordinates).
        [ToggleUI] _HasUnder ("Rotated Under Texture", Float) = 0
        [NoScaleOffset] _UnderTex ("Under Texture (dirt)", 2D) = "white" {}
        [NoScaleOffset] _UnderBump ("Under Normal Map", 2D) = "bump" {}
        [NoScaleOffset] _UnderMask ("Keep Mask (white = this texture, black = under)", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _Smoothness;
            float  _TexelDensity;
            half   _BumpScale;
            half   _BreakProxy;
            half   _Cutoff;
            half   _TexAlpha;
            half   _Emission;
            float  _Frames;
            float  _FrameRate;
            half   _HasUnder;
            half   _LightThrough;
            half   _CastShadows;
            half   _Shine;
            half   _Wind;
            half   _WindBend;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // Wind (2026-11-27 23:58, user: "ok lets add wavy ness to grass and leafs like the wind is blowing them"): blocks given _Wind sway, each
        // corner by where it is in the world - so neighbouring leaves move together and no cracks open between them - in slow gusts that roll
        // across the land along the wind, with a quicker flutter over them. Leaves (_WindBend 0) sway whole, a little; standing grass and rope
        // grass (_WindBend 1) bend from the foot, their tops swaying most and their feet held still (a corner's height in its cell: the foot is on
        // the block line). Only where the block is drawn moves: its lighting and texel look are worked out where it stands.
        float3 WindOffset(float3 positionWS)
        {
            if (_Wind <= 0.0) return 0;
            float t = _Time.y;
            const float2 dir = float2(0.86, 0.51);                  // (the way the wind blows, across x and z)
            float along = dot(positionWS.xz, dir);
            float gust = 0.55 + 0.45 * sin(t * 0.37 - along * 0.045) * sin(t * 0.23 + along * 0.021 + 1.3);   // (gusts rolling across, 0.1 - 1)
            float sway = sin(t * 1.9 - along * 0.35 + positionWS.y * 0.2) * 0.7
                       + sin(t * 3.3 + positionWS.x * 0.9 - positionWS.z * 0.7) * 0.3;     // (the swaying, and a flutter)
            float lean = 0.35;                                       // (pushed over a little the way it blows, swaying about that)
            float w = 1.0;
            if (_WindBend > 0.5) { float h = frac(positionWS.y + 0.02) - 0.02; w = saturate(h) * saturate(h) * 1.3; }   // (bends from its foot)
            float a = _Wind * w * gust * (lean + sway);
            float3 o = float3(dir.x * a, 0.0, dir.y * a);
            if (_WindBend < 0.5) o.y = _Wind * gust * 0.25 * sin(t * 2.6 + positionWS.x * 1.3 + positionWS.z * 0.8);   // (leaves lift a little too)
            return o;
        }


        // Animated textures (lava): the frames are stacked in one tall texture, bottom to top;
        // pick the current one.
        float2 AnimatedUV(float2 uv)
        {
            if (_Frames <= 1) return uv;
            // the whole number part of uv.y picks a starting frame: still pictures with several
            // looks (standing grass, frame rate 0) use it to choose which one each block shows
            float frame = fmod(floor(_Time.y * _FrameRate) + floor(uv.y), _Frames);
            return float2(uv.x, (frac(uv.y) + frame) / _Frames);
        }

        // Leaves and other see-through blocks: drop pixels whose alpha is below the cutoff.
        void ClipGaps(float2 uv)
        {
        #if defined(_ALPHATEST_ON)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, AnimatedUV(uv)).a * _BaseColor.a - _Cutoff);
        #endif
        }

        // Set globally by the player while mining: xyz = cell of the block, w > 0 while mining.
        float4 _BreakCell;

        // A chunk fading in or out (2026-10-26, Chunk.cs: set on its renderer only while it fades; 0 = all there, 1 = all gone):
        // its pixels dropped in a 4 x 4 ordered dither, two screen pixels to a cell, so it comes and goes a few pixels at a time.
        float _ChunkHide;
        void ClipChunkFade(float4 positionCS)
        {
            if (_ChunkHide <= 0) return;
            static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            uint2 p = (uint2)(positionCS.xy * 0.5) & 3;
            clip((bayer[p.y * 4 + p.x] + 0.5) / 16.0 - _ChunkHide);
        }

        // Mist in front of the fog wall, set every frame by FogWall.cs.
        // _FogWallCenter: xyz = centre of the square wall, w = distance to its inner side.
        // _FogWallMist:   x = how far in front of the wall the mist builds, y = strength (0 = off),
        //                 z = height above the wall's centre where the fog wall starts fading into sky.
        float4 _FogWallCenter;
        float4 _FogWallMist;
        float4 _FogWallColor;
        float4 _MistSurfaceColor, _MistDeepColor; // set by FogWall.cs
        float4 _MistDarken;
        float  _DayVivid;
        // The season (2026-10-29, set by BlockWorld from the Calendar): green things turn towards _SeasonColor.rgb, as far as .a -
        // yellowed in summer, orange-brown in autumn, dead grey-brown in winter. Only green texels turn (grass, leaves, plants), each
        // keeping its own brightness.
        float4 _SeasonColor;
        // Snow lying on open ground (2026-10-29 17:03, set by BlockWorld from Snow.Cover): 0 none, 1 a whole cover. The tops of
        // blocks out under the open sky go white in patches - clumps of four texels, then single texels - thickening to all of it.
        float _SnowCover;
        half SnowHash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }
        half3 SeasonShift(half3 c)
        {
            half w = saturate((c.g - max(c.r, c.b)) * 8.0) * _SeasonColor.a;
            if (w <= 0.001) return c;
            half l = dot(c, half3(0.299, 0.587, 0.114));
            half tl = max(dot(_SeasonColor.rgb, half3(0.299, 0.587, 0.114)), 0.01);
            return lerp(c, _SeasonColor.rgb * (l / tl), w);
        }
        // A water world's sea (set by BlockWorld): _SeaLevel = the sea's top block; _WaterMurk.rgb = the
        // colour deep water fades things to, .a = how deep (blocks) till they're lost in it (0 = no sea).
        float  _SeaLevel;
        float4 _WaterMurk;
        float  _SunShadowDarken;                  // how much darker sun shadows are by day (set by BlockWorld)                         // extra colour richness by day (set by BlockWorld)
        float  _NightDim;                         // 0 by day, up to 1 at night (set by BlockWorld)                       // x = height it starts darkening, y = height it's fully dark
        // Ghost sight (2026-10-27, user: "lets make ghost mode let u see in the dark instead of doing cave out lines"):
        // 0 normally, 1 in creative's ghost mode (set by GhostSight.cs). Everything is lit at least this much, a soft
        // flat light with a little shading by which way a face turns, so caves and night are plain to see.
        float  _GhostSight;
        half GhostLight(float3 n) { return _GhostSight * 0.8 * (0.7 + 0.3 * dot(n, float3(0.3511, 0.8022, 0.4825))); }

        // 0 above the height where things start getting dark, 1 at the height where it's fully dark.
        half DepthDarkness(float y)
        {
            half t = saturate((y - _MistDarken.x) / min(_MistDarken.y - _MistDarken.x, -0.01));
            return t * t * (3 - 2 * t);
        }

        // Mist colour at a height: pale at the surface, fading to the deep colour underground.
        half3 MistColor(float y)
        {
            return lerp(_MistSurfaceColor.rgb, _MistDeepColor.rgb, DepthDarkness(y));
        }

        // Where solid rock is (set by FogWall.cs, see the fog wall shader): inside the boundary
        // wall or underground, the mist doesn't reach - so tunnel walls don't glow pale far in.
        float4 _FogRockWall;
        float  _FogUnderY;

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

        // Mist strength at a point out on the land, 0..1.
        half WallMistAt(float3 p)
        {
            float2 d = abs(p.xz - _FogWallCenter.xz);
            float squareDist = max(d.x, d.y);                       // square, like the wall
            half m = saturate((squareDist - (_FogWallCenter.w - _FogWallMist.x)) / max(_FogWallMist.x, 0.01));
            m = m * m * (3 - 2 * m);
            // full strength up to the fog lid, thinning on ground higher than that
            half low = saturate(1 - (p.y - (_FogWallCenter.y + _FogWallMist.z)) / 16);
            m *= lerp(0.55, 1.0, low);
            // above the fog lid, distant things show through as pale shapes
            half above = saturate((p.y - (_FogWallCenter.y + _FogWallMist.z)) / 14);
            m *= lerp(1.0, 0.6, above);
            // no mist down in the depths
            m *= 1.0 - DepthDarkness(p.y);
            m *= NotBehindRock(p, squareDist);   // (none where the boundary wall comes before the fog)
            return saturate(m * _FogWallMist.y);
        }

        // Where the line from the camera to p first goes into the boundary wall's rock
        // (p is inside the rock, the camera is out on the land).
        float3 RockEntry(float3 p)
        {
            float2 c = _FogRockWall.xz - 0.5;
            float2 q = abs(p.xz - c), qc = abs(_WorldSpaceCameraPos.xz - c);
            float face = _FogRockWall.y + 0.5;
            float pa = q.x > q.y ? q.x : q.y;     // along the axis p is deepest into the wall
            float ca = q.x > q.y ? qc.x : qc.y;
            float t = saturate((face - ca) / max(pa - ca, 0.001));
            return lerp(_WorldSpaceCameraPos, p, t);
        }

        // How much of the wall's mist covers this (texel-snapped) point, 0..1.
        half WallMist(float3 p)
        {
            if (_FogWallMist.y <= 0) return 0;
            float2 rd = abs(p.xz - (_FogRockWall.xz - 0.5)) - 0.5;
            if ((_FogRockWall.y > 0 && max(rd.x, rd.y) >= _FogRockWall.y + 2 && p.y <= _FogRockWall.w - 2)) // (past the worn hollows in the face)
            {
                // Inside the rock. From out on the land, a tunnel mouth gets the same mist as the
                // wall face around it, so the hole fades away with the cliff instead of sticking
                // out. From inside the tunnels, no mist: the walls don't glow pale far in.
                float2 rc = abs(_WorldSpaceCameraPos.xz - (_FogRockWall.xz - 0.5)) - 0.5;
                if (max(rc.x, rc.y) >= _FogRockWall.y) return 0;
                return WallMistAt(RockEntry(p));
            }
            return WallMistAt(p);
        }

        // The block being mined is hidden in the world; a wobbling copy (with _BreakProxy = 1)
        // is drawn in its place, so the wobble never opens gaps into neighbouring blocks.

        bool IsHiddenBreakingBlock(float3 positionWS, float3 normalWS)
        {
            if (_BreakCell.w <= 0 || _BreakProxy > 0.5) return false;
            float3 cell = floor(positionWS - normalWS * 0.001);
            // (w: how many cells tall the hidden thing is, from its own cell up - 1 for a block, 2 or 3 for a tall plant: 2026-11-01 23:16)
            float3 d = cell - _BreakCell.xyz;
            return abs(d.x) < 0.5 && abs(d.z) < 0.5 && d.y > -0.5 && d.y < _BreakCell.w - 0.5;
        }

        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_UnderTex);
        TEXTURE2D(_UnderBump);
        TEXTURE2D(_UnderMask);

        // Snap a world position on an axis-aligned face to the centre of its texel.
        // The coordinate along the face normal is left alone so the point stays on the face.
        float3 SnapToTexel(float3 positionWS, float3 normalWS)
        {
            float d = max(_TexelDensity, 1.0);
            float3 inward = positionWS - normalWS * (0.5 / d);
            float3 snapped = (floor(inward * d) + 0.5) / d;
            return lerp(snapped, positionWS, abs(normalWS));
        }
        ENDHLSL

        // ---------------------------------------------------------------- Forward
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite [_ZWriteMode]
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            // Murky water (2026-10-27, user: "lets make water murky by the block itself"): every block of water the eye looks
            // through clouds what's behind it a little more - a block or two is clear, a few blocks is murky, deep water is
            // lost in it. How much water is in the way comes from the depth of what's behind (the camera's depth texture).
            #define WATER_MURK_PER_BLOCK 0.32               // (how much each block of water clouds: 1 - e^-0.32 = 27% a block)
            #define WATER_SURFACE_ALPHA  0.5                // (the surface's own see-through-ness, as a share of the material's alpha)
            static const half3 WaterMurkShade = half3(0.34, 0.42, 0.36);   // (the murk: the water's own lit colour, darkened and greened)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;       // r = how much sky this face sees (set by the chunk mesher)
                float4 cornerSky  : TEXCOORD1;   // sky light at the face's 4 corners, for smooth bleeding
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                float4 tangentWS  : TEXCOORD4;   // xyz = tangent, w = bitangent sign
                half   sky        : TEXCOORD5;
                float4 cornerSky  : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = _Wind > 0.0 ? TransformWorldToHClip(pos.positionWS + WindOffset(pos.positionWS)) : pos.positionCS;   // (swaying in the wind - lit where it stands)
                o.positionWS = pos.positionWS;
                o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS  = float4(TransformObjectToWorldDir(input.tangentOS.xyz),
                                      input.tangentOS.w * GetOddNegativeScale());
                o.uv         = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor  = ComputeFogFactor(pos.positionCS.z);
                o.sky        = input.color.r;
                o.cornerSky  = input.cornerSky;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipChunkFade(input.positionCS);
                float3 faceNormal = normalize(input.normalWS);
                if (IsHiddenBreakingBlock(input.positionWS, faceNormal)) discard;
                float3 litPos     = SnapToTexel(input.positionWS, faceNormal);

                // The mesher adds 2 to u per quarter turn of the under texture; take it back off.
                float underTurn = floor(input.uv.x * 0.5);
                float2 faceUV = float2(input.uv.x - underTurn * 2.0, input.uv.y);
                float2 uv = AnimatedUV(faceUV);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            #if defined(_ALPHATEST_ON)
                clip(tex.a - _Cutoff);
            #endif

                // Normal map (point-sampled, so one normal per texel like everything else).
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);

                // Grass sides: below the grass band, show the dirt turned like the block's other dirt.
                if (_HasUnder > 0.5 && SAMPLE_TEXTURE2D(_UnderMask, sampler_BaseMap, uv).r < 0.5)
                {
                    int turn = (int)fmod(underTurn, 4.0);
                    float2 p = uv;
                    if (turn == 1) p = float2(1.0 - uv.y, uv.x);
                    else if (turn == 2) p = float2(1.0 - uv.x, 1.0 - uv.y);
                    else if (turn == 3) p = float2(uv.y, 1.0 - uv.x);
                    tex = SAMPLE_TEXTURE2D(_UnderTex, sampler_BaseMap, p) * _BaseColor;
                    half3 n = UnpackNormalScale(SAMPLE_TEXTURE2D(_UnderBump, sampler_BumpMap, p), _BumpScale);
                    // turn the bumps back with the texture so the light still hits them right
                    if (turn == 1) n.xy = half2(n.y, -n.x);
                    else if (turn == 2) n.xy = -n.xy;
                    else if (turn == 3) n.xy = half2(-n.y, n.x);
                    normalTS = n;
                }
                tex.rgb = SeasonShift(tex.rgb);   // (the season's turn of green things - 2026-10-29)
                // snow on the tops of blocks under the open sky (not lava, not water or anything see-through)
                if (_SnowCover > 0.001 && faceNormal.y > 0.5 && _Emission <= 0 && tex.a > 0.95)
                {
                    float3 tp = floor(litPos * _TexelDensity + 0.001);
                    half n = 0.6 * SnowHash(floor(tp / 4.0)) + 0.4 * SnowHash(tp);
                    half open = smoothstep(0.8, 0.97, input.sky);
                    half lay = step(n, _SnowCover * 1.15 - 0.08) * open;
                    half3 snowCol = half3(0.86, 0.89, 0.94) * (0.93 + 0.07 * SnowHash(tp + 7.0));
                    tex.rgb = lerp(tex.rgb, snowCol, lay);
                    normalTS = lerp(normalTS, half3(0, 0, 1), lay);
                }
                float3 tangent = normalize(input.tangentWS.xyz);
                float3 bitangent = cross(faceNormal, tangent) * input.tangentWS.w;
                float3 normalWS = normalize(TransformTangentToWorld(normalTS, half3x3(tangent, bitangent, faceNormal)));

                InputData inputData = (InputData)0;
                inputData.positionWS = litPos;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(litPos);
                // Look the sun's shadow up from a point lifted slightly off the surface and moved a
                // little towards the sun. The shadow's bias pulls each caster's shadow back from its
                // own base (by up to a shadow-map texel, more far away), which left thin cracks of
                // sunlight along the foot of anything casting a shadow - the wall, a cliff, a tree.
                // Stepping towards the sun crosses that gap into the shadow (the occluder is a whole
                // block thick, so the step never passes right through it), and keeps lit faces lit.
                float shadowStep = 0.18 + 0.0025 * distance(litPos, GetCameraPositionWS());   // (texels grow with distance)
                inputData.shadowCoord = TransformWorldToShadowCoord(litPos + faceNormal * 0.06 + _MainLightPosition.xyz * shadowStep);
                inputData.fogCoord = input.fogFactor;
                // Skylight: fades gradually under cover, down to pitch black far from open sky.
                // Blended between the face's corners (which share light with the neighbouring
                // blocks), worked out at the texel centre so it bleeds across blocks in 32x32 steps.
                // Sky light also dies away with depth (same heights as the fog darkening), so
                // light coming down a deep shaft never reaches the caves far below.
                half depthLight = 1.0 - DepthDarkness(litPos.y);
                half sky = input.sky * depthLight;
                float2 ab = abs(faceNormal.x) > 0.5 ? litPos.zy : abs(faceNormal.y) > 0.5 ? litPos.xz : litPos.xy;
                ab = frac(ab);
                half4 cs = input.cornerSky;
                half smoothSky = lerp(lerp(cs.x, cs.y, ab.x), lerp(cs.z, cs.w, ab.x), ab.y) * depthLight;
                half3 ambient = SampleSH(normalWS);
                // Faces looking down only see the dark ground in Unity's ambient light, which left the
                // undersides of blocks (like a log left floating in a tree) nearly black. Daylight
                // bounces back up off the ground, so give them part of the sky's light too.
                ambient = lerp(ambient, SampleSH(half3(0, 1, 0)), saturate(-normalWS.y) * 0.45);
            #if defined(_ALPHATEST_ON)
                // Leaves: sky light comes through the gaps, so even their undersides see some of it.
                ambient = lerp(ambient, SampleSH(half3(0, 1, 0)), 0.6);
            #endif
                // The sky's light is taken as plain grey (same brightness, no colour), so shade
                // doesn't pick up the blue of the sky.
                ambient = dot(ambient, half3(0.299, 0.587, 0.114)).xxx;
                inputData.bakedGI = ambient * smoothSky * (1.0 - _NightDim); // the sky's light fades at night
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = tex.rgb;
                surface.alpha = 1;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.normalTS = half3(0, 0, 1);

                // Matte lighting (diffuse + ambient only): no shine and no sky reflections,
                // which otherwise left a faint white sheen on every block.
                half4 color = UniversalFragmentBlinnPhong(inputData, surface);

                // Sunlight only reaches faces that can see the sky. The shadow map does most of
                // this, but it can leak into caves and doesn't reach far; this keeps covered places dark.
                // Faces at the open sky, or one block in from it (e.g. ground under a lone log still
                // sitting in a tree's leaves), leave the sun to the shadow map; deeper in, it's cut off.
                // Taken from the corner-blended sky light (not one value per block face), so the
                // edge where the sun stops - under an overhang, into a tunnel - fades across a block
                // instead of cutting off sharply along the block grid.
                half blendedSky = lerp(lerp(cs.x, cs.y, ab.x), lerp(cs.z, cs.w, ab.x), ab.y);
                half sunVisible = smoothstep(0.82, 0.95, max(blendedSky, input.sky * 0.97)) * depthLight;
                Light sunLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
                half3 sunPart = surface.albedo * sunLight.color * (sunLight.distanceAttenuation * sunLight.shadowAttenuation)
                              * saturate(dot(normalWS, sunLight.direction));
                color.rgb = max(color.rgb - sunPart * (1.0 - sunVisible), 0.0);
                // Deeper shade by day: wherever the sun doesn't reach (in a shadow, or a side turned
                // away from it), the soft sky light is dimmed too. Caves already go dark on their own.
                half sunReach = sunLight.shadowAttenuation * saturate(dot(faceNormal, sunLight.direction)) * sunVisible;
                // (applied under cover too, so the first block inside a tunnel or cave isn't darker
                // than the ones further in)
                half shade = (1.0 - saturate(sunReach * 2.5)) * (1.0 - _NightDim);
                color.rgb *= 1.0 - _SunShadowDarken * shade;
                // Bounce light: sunlit ground throws some light back up, so the undersides of blocks
                // (a log left in a tree, an overhang) aren't pitch black by day. Fades under cover.
                color.rgb += surface.albedo * sunLight.color * saturate(-normalWS.y)
                           * saturate(sunLight.direction.y) * 0.35 * smoothSky;
            #if defined(_ALPHATEST_ON)
                // Leaves are thin: sunlight shines through them, lighting the sides turned away
                // from the sun (the underside of a canopy) with a softer glow.
                half through = saturate(-dot(faceNormal, sunLight.direction)) * 0.6 + 0.25;
                color.rgb += surface.albedo * sunLight.color * sunLight.shadowAttenuation
                           * through * _LightThrough * sunVisible;
            #endif

                // Shine (2026-11-12, user: "Lets make it darker and shiny"): glassy blocks (obsidian - _Shine is set for a
                // smoothness of 0.5 and up) catch the sun and nearby lights as a highlight that moves with the eye, broken into
                // curved glints by the normal map, one value per texel like the rest of the lighting; and a faint sheen of the
                // sky at grazing angles. Everything else stays matte.
                if (_Shine > 0)
                {
                    half3 V = inputData.viewDirectionWS;
                    // (2026-11-14, user: "obsidian reflection is funky" - a torch close by laid a broad, blown-out sheet of light over the
                    // floor: the highlight is now much tighter (glints, not a sheet), dimmer, and a light's strength in it is capped at 1 (its colour kept),
                    // so a torch's near-field brightness can't blow it out)
                    half power = 32.0 + 96.0 * _Shine;
                    half3 H = normalize(sunLight.direction + V);
                    half ndh = saturate(dot(normalWS, H));
                    half spec = pow(ndh, power) * 0.6 + pow(ndh, 12.0) * 0.04;
                    color.rgb += sunLight.color * (spec * _Shine * saturate(dot(normalWS, sunLight.direction) * 4.0)
                               * sunLight.distanceAttenuation * sunLight.shadowAttenuation * sunVisible);
                    half fres = pow(1.0 - saturate(dot(normalWS, V)), 4.0);
                    color.rgb += ambient * (smoothSky * (1.0 - _NightDim) * fres * _Shine * 0.3);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint shineLights = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(shineLights)
                        Light l = GetAdditionalLight(lightIndex, inputData.positionWS, inputData.shadowMask);
                        half sl = pow(saturate(dot(normalWS, normalize(l.direction + V))), power * 2.0) * 0.5;
                        half3 lc = l.color / max(1.0, max(l.color.r, max(l.color.g, l.color.b)));   // (its colour, its strength capped at 1)
                        color.rgb += lc * (sl * _Shine * saturate(dot(normalWS, l.direction) * 4.0)
                                   * saturate(l.distanceAttenuation) * l.shadowAttenuation);
                    LIGHT_LOOP_END
                #endif
                }

                color.rgb = max(color.rgb, surface.albedo * GhostLight(faceNormal));   // (ghost sight: seen in the dark)
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                // Glowing blocks (lava) light themselves: bright, with each texel slowly shimmering.
                if (_Emission > 0)
                {
                    float2 texel = floor(faceUV * _TexelDensity);
                    half rnd = frac(sin(dot(texel, float2(12.9898, 78.233))) * 43758.5453);
                    half shimmer = 0.5 + 0.5 * sin(_Time.y * (1.2 + rnd) + rnd * 6.2832);
                    half3 glow = tex.rgb * lerp(1.0, 1.45, shimmer * shimmer);
                    color.rgb = lerp(color.rgb, glow, _Emission);
                }

                // richer colours by day
                half luma = dot(color.rgb, half3(0.299, 0.587, 0.114));
                color.rgb = max(lerp(luma.xxx, color.rgb, 1.0 + _DayVivid), 0.0);
                color.rgb = lerp(color.rgb, MistColor(litPos.y), WallMist(litPos));
                // Under the sea: the deeper below its surface, the more it's lost in the water's murk -
                // the sea floor fades from clear in the shallows to deep green-black - only where the
                // sky's light comes down through the water (caves under the sea floor are left as they are)
                if (_WaterMurk.a > 0 && _BaseColor.a >= 0.99)
                {
                    half under = saturate((_SeaLevel + 0.9 - litPos.y) / _WaterMurk.a);
                    under = sqrt(under) * smoothstep(0.05, 0.4, max(blendedSky, input.sky));
                    color.rgb = lerp(color.rgb, _WaterMurk.rgb, under * 0.95);
                }
                color.a = _BaseColor.a; // 1 for blocks; less for see-through water
                if (_TexAlpha > 0.5) color.a = tex.a;   // (glass: each texel as see-through as its own alpha - the Glass Pane, 2026-11-20)
                if (_BaseColor.a < 0.99 && _Frames > 1.5)   // (water: see-through and animated - not the slime corpse, see-through but still)
                {
                    // water: how far the eye goes through it to what's behind, in blocks
                    float2 suv = input.positionCS.xy / _ScaledScreenParams.xy;
                    float behindEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    float hereEye = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                    float along = distance(GetCameraPositionWS(), input.positionWS) / max(hereEye, 0.001);   // (eye depth -> distance along the ray)
                    float through = max(0.0, behindEye - hereEye) * along;
                    half clear = exp(-through * WATER_MURK_PER_BLOCK);
                    // the surface itself, then the murk building up block by block until nothing behind shows
                    half a0 = _BaseColor.a * WATER_SURFACE_ALPHA;
                    color.a = 1.0 - (1.0 - a0) * clear;
                    color.rgb = lerp(color.rgb * WaterMurkShade, color.rgb, clear);
                }
                return color;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- Shadows
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off   // both sides: chunks only contain faces that face open air, so a wall lit
                       // from behind must still block the sun

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            ShadowVaryings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ShadowVaryings o;
                o.uv = input.uv;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += WindOffset(positionWS);   // (its shadow sways with it)
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                // Only push the shadow away along the light, never shrink faces along their own normals
                // (Unity's normal offset): our chunks are separate faces, and shrinking each one inward
                // opens hairline gaps at every block edge that sunlight leaks through.
                // Only faces turned towards the light are pushed (that stops them shading themselves).
                // Faces turned away - the shaded side of a wall - stay put, so the shadow starts right
                // at the foot of the wall with no gap for light to slip under.
                float facing = step(0.0, dot(normalWS, lightDir));
                positionWS += lightDir * (_ShadowBias.x * lerp(0.1, 1.5, facing));
                float4 positionCS = TransformWorldToHClip(positionWS);
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 frag(ShadowVaryings input) : SV_Target
            {
                if (_CastShadows < 0.5) discard; // e.g. standing grass
                ClipGaps(input.uv);
                if (_BaseColor.a < 0.99) discard; // water
                return 0;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- Depth
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON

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
            };

            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.uv = input.uv;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS + WindOffset(o.positionWS));   // (swaying in the wind, as it's drawn)
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half frag(Varyings input) : SV_Target
            {
                ClipChunkFade(input.positionCS);
                if (IsHiddenBreakingBlock(input.positionWS, normalize(input.normalWS))) discard;
                ClipGaps(input.uv);
                if (_BaseColor.a < 0.99) discard; // water
                return 0;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- Depth + normals (SSAO)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ALPHATEST_ON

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
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.uv = input.uv;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS + WindOffset(o.positionWS));   // (swaying in the wind, as it's drawn)
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                ClipChunkFade(input.positionCS);
                if (IsHiddenBreakingBlock(input.positionWS, normalize(input.normalWS))) discard;
                ClipGaps(input.uv);
                if (_BaseColor.a < 0.99) discard; // water
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
