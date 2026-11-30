using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The block world, split into 32x32x32 chunks. A square wall of fog surrounds the
    /// viewer (the player's camera) at a fixed distance; only chunks inside it are loaded,
    /// and everything behind it is unloaded. Every block lookup, edit, collision
    /// and raycast goes through here.
    ///
    /// Cell (x,y,z) is the unit cube from (x,y,z) to (x+1,y+1,z+1).
    /// Chunks you've edited stay in memory after they unload, so changes
    /// persist while the game is running (saving to disk comes later).
    /// </summary>
    public class BlockWorld : MonoBehaviour
    {
        public static BlockWorld Instance { get; private set; }

        [Header("Blocks")]
        public BlockRegistry registry;
        [Tooltip("The very top layer of the terrain. Empty = the registry's block with id \"grass\", if any.")]
        public BlockType topBlock;
        public BlockType surfaceBlock;
        public BlockType fillBlock;

        [Header("Terrain")]
        public WorldGenerator generator = new WorldGenerator();

        [Header("Fog wall (applied when the game starts)")]
        [Tooltip("Show the sky above the fog. Off = plain fog-coloured background.")]
        public bool showSky = true;
        public Color fogColor = new Color(0.9f, 0.91f, 0.92f);
        [Tooltip("The fog darkens as you go down, to match the darkness underground: this colour deep down.")]
        public Color deepFogColor = new Color(0.01f, 0.01f, 0.012f);
        [Tooltip("Fog starts darkening when your eyes go below this height...")]
        public float fogDarkenStartY = 0f;
        [Tooltip("...and is fully the deep colour at this height.")]
        public float fogDarkenFullY = -30f;

        /// <summary>Fog colour at the surface right now (darker at night).</summary>
        public Color SurfaceFogColor => Color.Lerp(nightFogColor, Color.Lerp(fogColor, overcastFogColor, WeatherGrey), DayAmount);
        /// <summary>How grey the weather makes the fog and horizon (0 a clear day's pale haze - 1 the overcast grey):
        /// the more of being overcast and being foggy - fog is grey too, never white under a grey sky.</summary>
        public float WeatherGrey => Mathf.Max(Dimness, Fogginess);

        /// <summary>Fog colour for the current viewer height and time of day.</summary>
        public Color CurrentFogColor
        {
            get
            {
                float t = Mathf.InverseLerp(fogDarkenStartY, fogDarkenFullY, ViewerPosition.y);
                return Color.Lerp(SurfaceFogColor, deepFogColor, t * t * (3f - 2f * t));
            }
        }

        [Header("Day and night")]
        public bool dayNightCycle = true;
        [Tooltip("Real minutes for one whole day and night: 90 - an hour of daylight and half an hour of night in spring and autumn (Calendar.Daylight; longer days in summer, shorter in winter).")]
        // (2026-10-30 21:21, user: "Lets make days longer 60min daytime 30 min night" - 90 minutes in all, two thirds of it light; it was
        // 60, half and half. A new name so a scene keeping the old field's 60 takes the new length)
        [Min(0.1f)] public float dayAndNightMinutes = 90f;
        /// <summary>The same, read by its old name.</summary>
        public float fullDayMinutes => dayAndNightMinutes;
        [Tooltip("Time of day the game starts at: 0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset.")]
        [Range(0f, 1f)] public float startTime = 0.5f;
        [Tooltip("How far the sun's path leans away from straight overhead (degrees).")]
        [Range(0f, 60f)] public float sunPathTilt = 25f;
        [Tooltip("Extra lean on top of Sun Path Tilt, so the sun and moon hang lower off to one side and are easier to see.")]
        [Range(0f, 40f)] public float sunPathLean = 20f;
        [Tooltip("Each day the sun (and moon) rises from a different direction, up to this many degrees either way.")]
        [Range(0f, 180f)] public float sunDirectionVariation = 45f;
        [Tooltip("Each day the sun's path leans a different amount, up to this many degrees more or less.")]
        [Range(0f, 40f)] public float sunTiltVariation = 15f;
        public Color nightSkyColor = new Color(0.004f, 0.005f, 0.009f);
        public Color nightFogColor = new Color(0.008f, 0.009f, 0.012f);
        public Color moonLightColor = new Color(0.55f, 0.62f, 0.8f);
        [Tooltip("Brightness of moonlight at full moon. Nights are meant to be very dark: barely enough to make out shapes.")]
        public float fullMoonLight = 0.12f; // brightness of moonlight at full moon; it fades to nothing at new moon
        [Tooltip("How much of the sky's soft light is left at night (0 = none).")]
        [Range(0f, 1f)] public float nightAmbient = 0f;
        [Tooltip("The moon steps through this many phases, one per night. 10: a full moon every ten nights - three in each 30-day month, on its 1st, 11th and 21st nights (see Calendar).")]
        [Range(2, 32)] public int moonPhases = 10;
        [Tooltip("How many nights past full the world's first night is: 0 = the first night is always a full moon.")]
        public int startMoonPhase = 0;

        /// <summary>0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset.</summary>
        [System.NonSerialized] public float timeOfDay;
        /// <summary>Set by the title screen: the direction the sun is in at noon (and the moon at
        /// midnight), so their path crosses the part of the sky being looked at. Null: the usual path.</summary>
        [System.NonSerialized] public Vector3? sunNoonOverride;
        [System.NonSerialized] public int dayCount;
        /// <summary>1 in daylight, 0 at night, in between at dawn and dusk.</summary>
        public float DayAmount { get; private set; } = 1f;
        /// <summary>0 = new moon, 0.25 = first quarter, 0.5 = full, 0.75 = last quarter.</summary>
        public float MoonPhase { get; private set; } = 0.5f;

        float sunBaseIntensity = -1f, sunAzimuth;
        static readonly int SunShadowDarkenId = Shader.PropertyToID("_SunShadowDarken");
        static readonly int DayVividId = Shader.PropertyToID("_DayVivid");
        static readonly int NightDimId = Shader.PropertyToID("_NightDim");
        static readonly int SeaLevelId = Shader.PropertyToID("_SeaLevel"), WaterMurkId = Shader.PropertyToID("_WaterMurk");
        [Tooltip("Distance from the player (in blocks) to each side of the square fog wall.")]
        [Min(4f)] public float fogRadius = 48f;
        [Tooltip("How thick the wall is. It thickens from wisps on the inside to solid at the outer edge. " +
                 "Nothing beyond the outer edge is loaded.")]
        [Min(1f)] public float fogDepth = 8f;
        [Tooltip("How far in front of the wall (blocks) the thick mist builds up over the terrain.")]
        [Min(0f)] public float mistWidth = 14f;
        [Tooltip("How completely the mist swallows blocks right at the wall. 0 = no mist.")]
        [Range(0f, 1f)] public float mistStrength = 0.95f;
        [Tooltip("How far (blocks) the fog swells towards you on each pulse. 0 = still.")]
        [Min(0f)] public float fogPulseBlocks = 2.5f;
        [Tooltip("Seconds for one full pulse, in and back out.")]
        [Min(0f)] public float fogPulseCycleSeconds = 12f; // renamed so the old 5 s saved in the scene is dropped
        [Tooltip("Number of nested mist layers in the wall.")]
        [Range(2, 12)] public int fogLayers = 6;
        [Tooltip("World height the fog sits at. It stays here however high you climb, so from a tower you can look out over it.")]
        public float fogLevel = 6f;
        [Tooltip("How far the wall rises above Fog Level before fading into the sky.")]
        [Min(4f)] public float fogHeightAbove = 30f;
        [Tooltip("How far the wall reaches below Fog Level.")]
        [Min(4f)] public float fogDepthBelow = 70f;

        [Tooltip("Seconds the fog takes to catch up with you: it trails behind as you move instead of sticking to you.")]
        [Min(0f)] public float fogFollowSeconds = 1.5f;
        [Tooltip("Furthest (blocks) the fog's centre can trail behind you or drift off on its own.")]
        [Min(0f)] public float fogMaxLag = 6f;
        [Tooltip("How far (blocks) the fog slowly wanders about by itself, even while you stand still.")]
        [Min(0f)] public float fogWander = 2f;
        [Tooltip("How far (blocks) the whole fog wall, lid and mist drift left/right and forward/back on their own.")]
        [Min(0f)] public float fogDrift = 3f;
        [Tooltip("How fast the fog drifts about (1 = a slow sway taking roughly 20 seconds).")]
        [Min(0f)] public float fogDriftSpeed = 1f;

        /// <summary>Everything inside a square this far out on each side (blocks) is loaded.</summary>
        public float LoadRadius => fogRadius + fogDepth + fogPulseBlocks + fogMaxLag + fogDrift; // covers the fog at its furthest pulse, lag and drift

        FogWall fogWall;

        [Header("Far wall")]
        [Tooltip("Colour of the stand-in for the far boundary wall (drawn where the real wall isn't loaded) - only used if the fill block has no texture; otherwise it draws with the real stone's texture.")]
        public Color farWallColor = new Color(0.4f, 0.4f, 0.41f);
        [Tooltip("How much each block of the far wall stand-in varies in brightness.")]
        [Range(0f, 0.3f)] public float farWallSpeckle = 0.08f;

        [Header("Clouds")]
        public bool clouds = true;
        [Tooltip("Height of the bottom of the cloud layer.")]
        public float cloudBottomY = 140f; // (was cloudBaseY) (renamed 2026-10-27 20:05: a scene or editor holding the old field's value kept it - the new default never applied; a new name takes the new default) - // renamed from cloudHeight so it clears the taller wall (90 until 2026-10-27 19:25, user: "rasie the cloudes" - the wall now reaches 100-103)
        [Tooltip("Width of one cloud block (blocks).")]
        [Min(1f)] public float cloudBlockSize = 5f;
        [Tooltip("Height of one layer of cloud blocks (blocks).")]
        [Min(0.5f)] public float cloudLayerHeight = 3f;
        [Tooltip("Most layers a cloud piles up to in its thickest middle.")]
        [Range(1, 8)] public int cloudMaxLayers = 5;
        [Tooltip("How much of the sky is covered.")]
        [Range(0f, 1f)] public float cloudCover = 0.4f;
        [Tooltip("Drift speed, blocks per second.")]
        public float cloudSpeed = 1.2f;
        [Tooltip("How far away (blocks) the clouds fade into the horizon.")]
        [Min(20f)] public float cloudDistance = 260f;
        [Range(0f, 1f)] public float cloudOpacity = 0.85f;
        public Color cloudColor = new Color(0.78f, 0.79f, 0.81f);
        public Color cloudNightColor = new Color(0.025f, 0.028f, 0.035f);

        [Tooltip("Frame rate cap. 0 = uncapped.")]
        [Min(0)] public int maxFps = 60;

        [Tooltip("How far from the camera (blocks) shadows are drawn. Needs to reach the wall.")]
        [Min(10f)] public float shadowDistance = 140f;

        [Header("Sky")]
        [Tooltip("Colour straight overhead. The horizon always matches the fog.")]
        public Color daySkyColor = new Color(0.47f, 0.64f, 0.9f);   // a deeper, bluer daytime sky
        public Color daySunColor = new Color(1f, 0.93f, 0.76f);     // warm, golden sunlight
        [Tooltip("Sunlight colour as the sun nears the horizon (sunrise and sunset).")]
        public Color goldenHourColor = new Color(1f, 0.58f, 0.3f);
        [Tooltip("Multiplies the sun's brightness by day.")]
        [Range(0.5f, 3f)] public float sunBrightness = 1.2f;
        [Tooltip("Extra colour richness by day (0 = textures as they are). Fades away at night.")]
        [Range(0f, 1f)] public float dayColorRichness = 0.15f;
        [Tooltip("How much darker the shade is where the sun can't reach, by day (0 = as before).")]
        [Range(0f, 0.9f)] public float sunShadowDarkness = 0.4f;
        [Tooltip("Half-width of the square sun in the sky.")]
        [Range(0.005f, 0.3f)] public float sunDiscSize = 0.04f;   // renamed from sunSize (was 0.07)
        [Tooltip("Half-width of the square moon in the sky.")]
        [Range(0.005f, 0.3f)] public float moonDiscSize = 0.035f; // was 0.06
        [Range(0f, 1f)] public float sunGlow = 0.3f;
        [Tooltip("The directional light the sun follows. Found automatically if empty.")]
        public Light sun;

        [Header("Weather: a Dim Day (overcast)")]
        [Tooltip("The sky overhead on a Dim Day.")]
        public Color overcastSkyColor = new Color(0.44f, 0.46f, 0.49f);
        [Tooltip("The fog (and horizon) on a Dim Day.")]
        public Color overcastFogColor = new Color(0.5f, 0.51f, 0.53f);
        [Tooltip("The clouds on a Dim Day: heavy and dark.")]
        public Color overcastCloudColor = new Color(0.36f, 0.37f, 0.39f);
        [Tooltip("How much of the sun's light comes through on a Dim Day.")]
        [Range(0f, 1f)] public float overcastSunLight = 0.22f;
        [Tooltip("How much of the moon's light (and the stars) comes through on a Dim Night.")]
        [Range(0f, 1f)] public float overcastMoonLight = 0.3f;
        [Tooltip("How much gloomier everything is on a Dim Day (the sky's soft light dimmed by this much).")]
        [Range(0f, 1f)] public float overcastGloom = 0.3f;
        /// <summary>How overcast it is now (0 clear - 1 a Dim Day): from the weather, set each frame.</summary>
        public float Dimness { get; private set; }

        [Header("Water world: the sea")]
        [Tooltip("The colour deep water fades the sea floor (and anything else down there) to, by day.")]
        public Color waterMurkColor = new Color(0.05f, 0.13f, 0.14f);
        [Tooltip("How deep (blocks) under the sea's surface things are lost in its murk.")]
        [Min(1f)] public float waterMurkDepth = 9f;

        [Header("Under water")]
        // (2026-10-27, user, with a screenshot from under the sea - the floor lit as in open air, the sky white above:
        //  "what under water looks like")
        [Tooltip("The murk you see through with your eyes under water (by day; darker at night and on dim days).")]
        public Color underwaterColor = new Color(0.075f, 0.13f, 0.11f);
        [Tooltip("How much each block of water you look through clouds (the same as the water seen from above).")]
        [Range(0.05f, 1.5f)] public float underwaterMurkPerBlock = 0.32f;
        [Tooltip("Under water nothing is drawn past this many blocks: it's lost in the murk long before.")]
        [Range(8f, 96f)] public float underwaterViewBlocks = 28f;
        /// <summary>Is the camera inside water this frame?</summary>
        public bool CameraUnderwater { get; private set; }
        float dryFarClip = -1f; CameraClearFlags dryClear; Color dryBackground;

        [Header("Weather: fog")]
        [Tooltip("How near (blocks) the fog wall comes in the thickest fog (a Blind Fog). It closes in from Fog Radius as the fog thickens - only how it looks: what's loaded stays the same.")]
        [Min(4f)] public float thickFogWall = 10f;
        [Tooltip("In the thickest fog, how near (blocks) things start fading into it.")]
        [Min(0f)] public float thickFogStart = 1.5f;
        /// <summary>How thick the fog is now (0 none - 1 a Blind Fog): from the weather, set each frame.</summary>
        public float Fogginess { get; private set; }
        /// <summary>How far (blocks) the fog wall has closed in from Fog Radius for the weather.</summary>
        public float FogCloseIn => Fogginess * Mathf.Max(0f, fogRadius - thickFogWall);
        /// <summary>The clouds' colour and opacity now (heavier and greyer as it clouds over).</summary>
        public Color CloudColorNow => Color.Lerp(Color.Lerp(cloudColor, overcastCloudColor, Dimness), SurfaceFogColor, Fogginess);   // (melting into the fog as it thickens)
        public float CloudOpacityNow => Mathf.Lerp(cloudOpacity, 1f, 0.7f * Dimness) * (1f - Fogginess);   // (lost in the fog)
        float sunShadowBase = -1f, starBase = -1f;
        Color moonColorBase;

        Material skyMaterial;
        Texture2D moonTexture;   // the sky's 32x32 moon (MakeMoonTexture), destroyed with it

        [Header("Loading")]
        [Tooltip("Follows this. Leave empty to follow the main camera.")]
        public Transform viewer;
        [Tooltip("Lowest block height: the floor of the Hollow. Everything below is solid. (A kept world keeps the depth it was made with - older ones -64.)")]
        public int worldBottom = -1024;
        [Tooltip("Highest block height you can build to.")]
        public int worldTop = 63;
        [Tooltip("Milliseconds per frame spent loading and building chunks. Higher loads faster but may stutter.")]
        [Range(1f, 16f)] public float streamingBudgetMs = 4f;
        [Tooltip("How many chunk layers (32 blocks each) below the one you're in are loaded. The world is deep: only the layers round your height are loaded, not every layer down to the bottom.")]
        [Min(1)] public int layersBelow = 2;
        [Tooltip("How many chunk layers above the one you're in are loaded. Near the surface everything above is loaded too (the land, the wall and the sky over it).")]
        [Min(1)] public int layersAbove = 2;

        [Header("The Great Game")]
        [Tooltip("How many chunks further out than the load zone (each way) the awake box reaches. Chunks in it are " +
                 "'awake' for the Great Game: rated in the background (made, judged and let go - never loaded or drawn), " +
                 "and their creature tokens wander.")]
        [Min(0)] public int awakeMargin = 4;

        // Chunk layers covering worldBottom..worldTop.
        int MinChunkY => worldBottom >> Chunk.Shift;
        int MaxChunkY => worldTop >> Chunk.Shift;
        public int WorldFloorY => MinChunkY * Chunk.Size;
        public int WorldTopY => (MaxChunkY + 1) * Chunk.Size - 1;

        // The chunk layers loaded round you: a few below and above your own - and, when you're near
        // the surface (within reach of the lowest the ground goes), every layer up to the top, so
        // the land, the wall and the sky over it are all there. Deep down only the layers round
        // you are loaded; the rock far above and below waits (it's made when you get near it).
        int LowestGroundLayer => Mathf.FloorToInt(generator.baseHeight - Mathf.Abs(generator.amplitude)) - 8 >> Chunk.Shift;
        void LayerRange(int viewLayer, out int lo, out int hi)
        {
            lo = Mathf.Clamp(viewLayer - layersBelow, MinChunkY, MaxChunkY);
            hi = Mathf.Clamp(viewLayer + layersAbove, MinChunkY, MaxChunkY);
            if (viewLayer + layersAbove >= LowestGroundLayer) hi = MaxChunkY;
        }
        int loadLo = int.MinValue, loadHi = int.MaxValue;   // (the layers being loaded now)

        readonly System.Diagnostics.Stopwatch streamTimer = new System.Diagnostics.Stopwatch();

        readonly Dictionary<Vector3Int, Chunk> chunks = new Dictionary<Vector3Int, Chunk>();

        // The Great Game's survey of each chunk, made once as the world first makes it (green: ground
        // to stand on, yellow: open air or water, red: not viable - see TheGreatGame.ChunkSurveyor),
        // and kept with the world (WorldSave version 10) - so a kept world's chunks keep their first rating.
        readonly Dictionary<Vector3Int, Forgotten.TheGreatGame.ChunkSurvey> surveys = new Dictionary<Vector3Int, Forgotten.TheGreatGame.ChunkSurvey>();
        byte[] surveyKinds;
        byte[] SurveyKinds => surveyKinds ??= Forgotten.TheGreatGame.ChunkSurveyor.Kinds(this);
        /// <summary>Is this chunk (by chunk coordinate) loaded - in, with its blocks?</summary>
        public bool IsChunkLoaded(Vector3Int chunk) => chunks.ContainsKey(chunk);
        /// <summary>Does this cell's chunk show what's in it now (its mesh rebuilt since the last change)? (BlockMover keeps a glided block's
        /// copy drawn till it does, so it never blinks out.)</summary>
        public bool ChunkShows(Vector3Int cell) => chunks.TryGetValue(ChunkOf(cell), out var c) && c.MeshReady;
        /// <summary>A loaded chunk's blocks (by chunk coordinate), to read only (Chunk.Index order) - null if it isn't loaded.
        /// The same array for as long as the chunk stays loaded. (For the ghost's ore sight, OreSight.cs, 2026-10-27.)</summary>
        public ushort[] LoadedChunkData(Vector3Int chunk) => chunks.TryGetValue(chunk, out var c) ? c.data : null;
        /// <summary>The Great Game's survey of a chunk (by chunk coordinate), as the world first made it - if it's been made yet.</summary>
        public bool TryGetSurvey(Vector3Int chunk, out Forgotten.TheGreatGame.ChunkSurvey survey) => surveys.TryGetValue(chunk, out survey);

        // ---- the awake box: a box of chunks round you, wider than the load zone, kept rated for the Great Game
        Vector2Int awakeCenter;
        bool awakePlanned;
        readonly List<Vector3Int> awakeToRate = new List<Vector3Int>();   // (chunks in it with no rating yet, nearest first)
        int awakeCursor;
        /// <summary>How many chunks out from yours (across, each way) the awake box reaches.</summary>
        public int AwakeHalfSize => Mathf.CeilToInt(LoadRadius / Chunk.Size) + awakeMargin;
        /// <summary>The awake box's centre column (chunk x, z).</summary>
        public Vector2Int AwakeCenter => awakeCenter;
        /// <summary>Is this chunk inside the awake box round you (the Great Game's working space: rated, its tokens about)?
        /// Across: the load zone and awakeMargin more; up and down: the layers loaded and one more each way.</summary>
        public bool IsAwake(Vector3Int cc)
        {
            if (!awakePlanned) return false;
            int h = AwakeHalfSize;
            return Mathf.Abs(cc.x - awakeCenter.x) <= h && Mathf.Abs(cc.z - awakeCenter.y) <= h && cc.y >= awakeLo && cc.y <= awakeHi;
        }
        int awakeLo, awakeHi;
        /// <summary>The awake box's lowest and highest chunk layers.</summary>
        public int AwakeMinLayer => awakeLo;
        public int AwakeMaxLayer => awakeHi;

        // which chunks in the awake box still want rating (made again when you've moved)
        void PlanAwake(Vector2 here)
        {
            awakeCenter = new Vector2Int(Mathf.FloorToInt(here.x / Chunk.Size), Mathf.FloorToInt(here.y / Chunk.Size));
            LayerRange(Mathf.FloorToInt(ViewerPosition.y) >> Chunk.Shift, out int lo, out int hi);   // (the layers loaded round you)
            awakeLo = Mathf.Max(MinChunkY, lo - 1);
            awakeHi = Mathf.Min(MaxChunkY, hi + 1);
            awakePlanned = true;
            awakeToRate.Clear();
            awakeCursor = 0;
            int h = AwakeHalfSize;
            for (int dx = -h; dx <= h; dx++)
            for (int dz = -h; dz <= h; dz++)
            {
                var column = new Vector3Int(awakeCenter.x + dx, 0, awakeCenter.y + dz);
                if (ColumnOutsideWorld(column)) continue;   // (past the edge of the world: nothing there)
                for (int y = awakeLo; y <= awakeHi; y++)
                {
                    var cc = new Vector3Int(column.x, y, column.z);
                    if (!surveys.ContainsKey(cc)) awakeToRate.Add(cc);
                }
            }
            awakeToRate.Sort((a, b) => DistanceToChunk(here, a).CompareTo(DistanceToChunk(here, b)));
        }

        // Rate the awake box's chunks that haven't been yet - only with what's left over once every
        // chunk you need loaded is in or on its way: made on the workers, judged, and let go.
        void AwakenChunks(int spare)
        {
            bool surveyedHere = false;   // (at most one kept-changed chunk judged here a frame)
            while (spare > 0 && awakeCursor < awakeToRate.Count)
            {
                var cc = awakeToRate[awakeCursor];
                if (surveys.ContainsKey(cc) || chunks.ContainsKey(cc) || generating.Contains(cc)) { awakeCursor++; continue; }
                if (stored.TryGetValue(cc, out var data))
                {
                    // (a changed chunk kept in memory, from an older kept world: judged as it is)
                    if (surveyedHere) break;
                    surveys[cc] = Forgotten.TheGreatGame.ChunkSurveyor.Judge(data, SurveyKinds, generator, cc, topId, surfaceId, fillId);
                    surveyedHere = true;
                    awakeCursor++;
                    continue;
                }
                StartGenerating(cc);   // (CollectGenerated keeps its rating, and lets it go: it isn't wanted)
                awakeCursor++;
                spare--;
            }
        }
        /// <summary>Every chunk's survey made so far, for keeping with the world.</summary>
        public void KeepSurveys(List<KeyValuePair<Vector3Int, Forgotten.TheGreatGame.ChunkSurvey>> into) { foreach (var kv in surveys) into.Add(kv); }
        readonly Dictionary<Vector3Int, ushort[]> stored = new Dictionary<Vector3Int, ushort[]>();
        // Every change made to the world since it grew from its seed (cell -> block), for keeping
        // the world and for sending it to someone joining. Changes to chunks not built yet (from a
        // kept world, or sent by a host) wait in `overlay` and go in as each chunk is made.
        readonly Dictionary<Vector3Int, ushort> edits = new Dictionary<Vector3Int, ushort>();
        readonly Dictionary<Vector3Int, List<KeyValuePair<int, ushort>>> overlay = new Dictionary<Vector3Int, List<KeyValuePair<int, ushort>>>();
        /// <summary>Every change made to the world since it grew from its seed.</summary>
        public IReadOnlyDictionary<Vector3Int, ushort> Edits => edits;
        /// <summary>Forgets every change made so far (the blocks stay as they are): for the title's world,
        /// whose only changes are the menu backdrop's own scenery, before a new world is played in it.</summary>
        public void ForgetEdits() { edits.Clear(); recentEditsOverflow = true; }
        /// <summary>Cells changed lately, for the far land's stand-in (FarLand takes them and redoes the land round them;
        /// 2026-10-27, user: "can we do the same for player built structers"). Overflow: too many to list, redo it all.</summary>
        public readonly List<Vector3Int> recentEdits = new List<Vector3Int>();
        [System.NonSerialized] public bool recentEditsOverflow;
        void NoteEdit(Vector3Int cell)
        {
            if (recentEdits.Count < 50000) recentEdits.Add(cell);
            else { recentEdits.Clear(); recentEditsOverflow = true; }
        }
        readonly List<Vector3Int> wanted = new List<Vector3Int>();
        readonly List<Vector3Int> toUnload = new List<Vector3Int>();
        readonly HashSet<Vector3Int> pinned = new HashSet<Vector3Int>();   // always loaded (the wall's inner face)
        readonly HashSet<Vector3Int> wantedSet = new HashSet<Vector3Int>();
        [Header("Loading screen")]
        [Tooltip("At the start, a loading screen stays up until the world this many blocks around you is built.")]
        [Min(0f)] public float startLoadRadius = 48f;
        [Tooltip("Milliseconds per frame spent building the world while the loading screen is up (more = loads faster).")]
        [Min(1f)] public float loadingBudgetMs = 50f;
        [Tooltip("The loading screen always stays up at least this long once you start (seconds), so its hints can be read.")]
        [Min(0f)] public float minLoadingSeconds = 6f;

        /// <summary>True while the loading screen is up at the start: the player and time wait.</summary>
        public bool IsLoading { get; private set; } = true;
        /// <summary>0..1, how much of the starting area is built.</summary>
        public float LoadProgress { get; private set; }
        float loadingSince = -1f;

        Vector2 lastPlanned = new Vector2(float.MaxValue, float.MaxValue);
        int lastPlannedLayer = int.MinValue;
        ushort topId, surfaceId, fillId;

        void Awake()
        {
            Instance = this;
            if (MainMenu.TakePendingSeed(out int chosenSeed)) generator.seed = chosenSeed; // picked on the title screen
            MainMenu.ApplyWorldSize(generator);   // (and the world's size: how far out the wall stands)
            MainMenu.ApplyWorldDepth(this);       // (and its depth: a kept or joined world's own)
            // a kept world (or one joined): its changes go in as its chunks are made, and its clock
            var kept = WorldSave.Pending;
            if (kept != null)
            {
                LoadEdits(kept.edits);
                kept.edits.Clear();
                if (kept.timeOfDay >= 0f) SetClock(kept.timeOfDay, kept.dayCount);
                // the Great Game's ratings, as kept: those chunks aren't judged again
                foreach (var kv in kept.surveys) surveys[kv.Key] = kv.Value;
                kept.surveys.Clear();
                // each rope grass bulb's days, as kept (so a new bulb's five days go on counting)
                foreach (var b in kept.bulbs) { bulbSproutedDay[b.at] = b.sproutedDay; bulbSpreadDay[b.at] = b.spreadDay; }
                kept.bulbs.Clear();
                // and when each growing rope grass tuft reached its stage (FindGrowing keeps these as its chunk comes in)
                foreach (var g in kept.ropeStages) stageSince[g.Key] = g.Value;
                kept.ropeStages.Clear();
                foreach (var g in kept.ropePulls) ropePulls[g.Key] = g.Value;   // (rope grass pulled at, and how often)
                kept.ropePulls.Clear();
                foreach (var g in kept.grassDays) grassDay[g.Key] = g.Value;   // (each chunk column's grass tokens, counted from its day - version 35)
                kept.grassDays.Clear();
            }
            // room above the wall's top (it rises Wall Height above the ground, and its hills higher), plus some to build in
            worldTop = Mathf.Max(worldTop, generator.WallPeakY + 16);

            // Frame rate cap (vsync off so the cap is what decides).
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = maxFps > 0 ? maxFps : -1;

            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<BlockRegistry>();
                if (surfaceBlock != null) registry.blocks.Add(surfaceBlock);
                if (fillBlock != null && fillBlock != surfaceBlock) registry.blocks.Add(fillBlock);
            }
            registry.Init();
            surfaceId = registry.IdOf(surfaceBlock != null ? surfaceBlock : fillBlock);
            fillId = registry.IdOf(fillBlock != null ? fillBlock : surfaceBlock);
            if (topBlock == null) topBlock = registry.blocks.Find(b => b != null && b.id == "grass");
            topId = topBlock != null ? registry.IdOf(topBlock) : surfaceId;

            // Trees use the registry's "log" and "leaves" blocks if they exist.
            var log = registry.blocks.Find(b => b != null && b.id == "log");
            var leaves = registry.blocks.Find(b => b != null && b.id == "leaves");
            generator.logId = log != null ? registry.IdOf(log) : BlockRegistry.Air;
            generator.leavesId = leaves != null ? registry.IdOf(leaves) : BlockRegistry.Air;
            // the birch pine's (its groves grow ordinary pines if these don't exist)
            var birchLog = registry.blocks.Find(b => b != null && b.id == "birch_log");
            var birchLeaves = registry.blocks.Find(b => b != null && b.id == "birch_leaves");
            generator.birchLogId = birchLog != null ? registry.IdOf(birchLog) : BlockRegistry.Air;
            generator.birchLeavesId = birchLeaves != null ? registry.IdOf(birchLeaves) : BlockRegistry.Air;
            generator.worldTopY = WorldTopY;
            // The bottom of the world is lined with unbreakable stone, if it exists.
            var floor = registry.blocks.Find(b => b != null && b.id == "unbreakable_stone");
            generator.floorId = floor != null ? registry.IdOf(floor) : BlockRegistry.Air;
            generator.worldBottomY = WorldFloorY;
            var lava = registry.blocks.Find(b => b != null && b.id == "lava");
            generator.lavaId = lava != null ? registry.IdOf(lava) : BlockRegistry.Air;
            // the obsidian crust over the Hollow's lava sea (2026-11-12): none if there's no obsidian block (the lava left open)
            var crustBlock = registry.blocks.Find(b => b != null && b.id == "obsidian");
            generator.hollowCrustId = crustBlock != null ? registry.IdOf(crustBlock) : BlockRegistry.Air;
            var tallGrass = registry.blocks.Find(b => b != null && b.id == "tall_grass");
            generator.tallGrassId = tallGrass != null ? registry.IdOf(tallGrass) : BlockRegistry.Air;
            var ropeGrass = registry.blocks.Find(b => b != null && b.id == "rope_grass");
            generator.ropeGrassId = ropeGrass != null ? registry.IdOf(ropeGrass) : BlockRegistry.Air;
            var ropeBulb = registry.blocks.Find(b => b != null && b.id == "rope_grass_bulb");
            generator.ropeBulbId = ropeBulb != null ? registry.IdOf(ropeBulb) : BlockRegistry.Air;
            var clay = registry.blocks.Find(b => b != null && b.id == "clay");   // (clay by the water and underground, 2026-10-27)
            generator.clayId = clay != null ? registry.IdOf(clay) : BlockRegistry.Air;
            // the deep stone layers (2026-10-30): Old Stone through the bottom half of the world, Deep Stone through the bottom quarter
            var oldStone = registry.blocks.Find(b => b != null && b.id == "old_stone");
            generator.oldStoneId = oldStone != null ? registry.IdOf(oldStone) : BlockRegistry.Air;
            var deepStone = registry.blocks.Find(b => b != null && b.id == "deep_stone");
            generator.deepStoneId = deepStone != null ? registry.IdOf(deepStone) : BlockRegistry.Air;
            // rope grass growing up (0 = that stage doesn't exist: a bulb grows the full rope grass straight away)
            var sprout = registry.blocks.Find(b => b != null && b.id == "rope_grass_sprout");
            ropeSproutId = sprout != null ? registry.IdOf(sprout) : BlockRegistry.Air;
            var young = registry.blocks.Find(b => b != null && b.id == "rope_grass_young");
            ropeYoungId = young != null ? registry.IdOf(young) : BlockRegistry.Air;
            // little things lying on the ground (0 = that one doesn't exist: none are scattered)
            ushort IdOrAir(string bid) { var t = registry.blocks.Find(b => b != null && b.id == bid); return t != null ? registry.IdOf(t) : BlockRegistry.Air; }
            generator.smallRocksId = IdOrAir("small_rocks");
            generator.sandId = IdOrAir("sand");      // (the old land's beaches, 2026-10-27)
            generator.gravelId = IdOrAir("gravel");
            generator.sandstoneId = IdOrAir("sandstone");   // (under the sand - 2026-11-27)
            generator.flintId = IdOrAir("flint");
            generator.fallenStickId = IdOrAir("fallen_stick");
            generator.birchFallenStickId = IdOrAir("birch_fallen_stick");   // (under birch pines - 2026-11-28)
            generator.mediumRockId = IdOrAir("medium_rock");
            generator.largeRockId = IdOrAir("large_rock");
            generator.smallFlintId = IdOrAir("small_flint");
            generator.largeFlintId = IdOrAir("large_flint");
            generator.smallScrapId = IdOrAir("small_scrap");    // (scrap metal, 2026-10-28)
            generator.mediumScrapId = IdOrAir("medium_scrap");
            generator.largeScrapId = IdOrAir("large_scrap");
            generator.scrapPlateIds = new[] { IdOrAir("small_scrap_plate"), IdOrAir("medium_scrap_plate"), IdOrAir("large_scrap_plate") };   // (the scrap plates and blades - 2026-11-08 18:02)
            generator.ironScrapOreId = IdOrAir("iron_scrap_ore");     // (iron scrap ore in stone and dirt - 2026-11-08 21:04)
            generator.ironScrapDirtId = IdOrAir("iron_scrap_dirt");
            generator.scrapBladeIds = new[] { IdOrAir("small_scrap_blade"), IdOrAir("medium_scrap_blade"), IdOrAir("large_scrap_blade") };
            // the deep stones' rocks (2026-10-31)
            generator.oldRockSmallId = IdOrAir("old_rock_small"); generator.oldRockMediumId = IdOrAir("old_rock_medium"); generator.oldRockLargeId = IdOrAir("old_rock_large");
            generator.hollowRockSmallId = IdOrAir("hollow_rock_small"); generator.hollowRockMediumId = IdOrAir("hollow_rock_medium"); generator.hollowRockLargeId = IdOrAir("hollow_rock_large");
            generator.sandRockSmallId = IdOrAir("sandstone_rock_small"); generator.sandRockMediumId = IdOrAir("sandstone_rock_medium"); generator.sandRockLargeId = IdOrAir("sandstone_rock_large");   // (sandstone's, lying on sand - 2026-11-29)
            // tree seeds (2026-10-30): the trees' cones lying under them, and the stages a planted seed grows through
            generator.pineConeId = IdOrAir("pine_cone");
            generator.birchConeId = IdOrAir("birch_cone");
            // stalactites and stalagmites of each stone - grey, Old Stone, Hollowstone (2026-11-07)
            generator.stalactiteIds = new[] { IdOrAir("stalactite"), IdOrAir("old_stalactite"), IdOrAir("hollow_stalactite") };
            generator.stalagmiteIds = new[] { IdOrAir("stalagmite"), IdOrAir("old_stalagmite"), IdOrAir("hollow_stalagmite") };
            generator.webId = IdOrAir("web");   // (webs in the caves' corners - 2026-11-07, WorldGeneratorWebs.cs)
            saplingIds[0] = IdOrAir("pine_seedling"); saplingIds[1] = IdOrAir("pine_sapling"); saplingIds[2] = IdOrAir("pine_young");
            saplingIds[3] = IdOrAir("birch_seedling"); saplingIds[4] = IdOrAir("birch_sapling"); saplingIds[5] = IdOrAir("birch_young");
            FindLiquids();
            generator.waterId = waterLiquid != null && waterLiquid.ids.Length > 0 ? waterLiquid.ids[0] : BlockRegistry.Air;   // (a water world's sea: still water)
            if (surfaceId == 0) Debug.LogWarning("[Forgotten] BlockWorld has no Surface/Fill block set — the world will be empty.");

            gameObject.AddComponent<LoadingScreen>().world = this;
            gameObject.AddComponent<MainMenu>().world = this; // title screen and pause menu
            gameObject.AddComponent<Forgotten.Player.TimeControl>().world = this; // T / [ / ] to change the time
            gameObject.AddComponent<Forgotten.Player.CoordsDisplay>().world = this; // where you are, top left (F7 hides it)
            gameObject.AddComponent<Forgotten.Player.FeatureFinder>().world = this; // dots at the shafts, caves, mazes and ravines round you (F10)

            var wallGo = new GameObject("Fog Wall");
            fogWall = wallGo.AddComponent<FogWall>();
            fogWall.world = this;
            new GameObject("Clouds").AddComponent<Clouds>().world = this;
            new GameObject("Far Wall").AddComponent<WallImpostor>().world = this; // the wall over the fog
            new GameObject("Far Land").AddComponent<FarLand>().world = this;     // the land rising over the fog, seen from afar (2026-10-27)

            ApplyAtmosphere();
            FindPinnedChunks();

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                urp.shadowDistance = shadowDistance;
        }

        /// <summary>
        /// Nothing is kept loaded all the time any more: the far wall over the fog is a cheap
        /// stand-in (WallImpostor), and only the real wall near you is loaded. Kept so chunks
        /// can still be pinned if something ever needs it.
        /// </summary>
        void FindPinnedChunks()
        {
            pinned.Clear();
        }

        public Vector3 ViewerPosition => viewer != null ? viewer.position
            : Camera.main != null ? Camera.main.transform.position : Vector3.zero;

        /// <summary>Fog wall and the square-sun sky.</summary>
        public void ApplyAtmosphere()
        {
            // No distance fog: the only fog is the physical wall around the player.
            RenderSettings.fog = false;
            RenderSettings.fogColor = fogColor;
            if (fogWall != null) fogWall.Rebuild();

            var cam = viewer != null ? viewer.GetComponentInChildren<Camera>() : Camera.main;
            if (cam != null)
            {
                cam.clearFlags = showSky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                cam.backgroundColor = fogColor;
            }

            // Square-sun sky.
            if (skyMaterial == null)
            {
                var shader = Shader.Find("Forgotten/Square Sun Sky");
                if (shader != null)
                {
                    skyMaterial = new Material(shader) { name = "Square Sun Sky" };
                    moonTexture = MakeMoonTexture(generator.seed);   // (kept here to destroy with the sky: the shader has no _MoonTex property to read it back from - 2026-11-29)
                    skyMaterial.SetTexture("_MoonTex", moonTexture);
                    skyMaterial.SetFloat("_HasMoonTex", 1f);
                }
                else Debug.LogWarning("[Forgotten] Square Sun Sky shader not found.");
            }
            if (skyMaterial != null)
            {
                skyMaterial.SetColor("_ZenithColor", daySkyColor);
                skyMaterial.SetColor("_HorizonColor", fogColor);
                skyMaterial.SetColor("_SunColor", daySunColor);
                skyMaterial.SetFloat("_SunSize", sunDiscSize);
                skyMaterial.SetFloat("_MoonSize", moonDiscSize);
                skyMaterial.SetFloat("_SunGlow", sunGlow);
                RenderSettings.skybox = skyMaterial;
                UpdateSunDirection();
                DynamicGI.UpdateEnvironment(); // ambient light follows the new sky
            }
        }

        // The sun rises, crosses the sky and sets; at night the one directional light becomes
        // the moon (opposite the sun, pale and dim, brighter the fuller it is).
        // A 32x32 pixel moon, like the block textures: grey rock with dark seas and craters
        // (each with a dark floor and a bright rim on the side facing up-left).
        static Texture2D MakeMoonTexture(int seed)
        {
            const int N = 32;
            var rng = new System.Random(seed * 7 + 3);
            var v = new float[N, N];
            float ox = (float)rng.NextDouble() * 100f, oy = (float)rng.NextDouble() * 100f;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float sea = Mathf.PerlinNoise(ox + x * 0.09f, oy + y * 0.09f);           // dark "seas"
                float grain = (float)rng.NextDouble() * 0.06f;
                v[x, y] = 0.82f - Mathf.Clamp01((sea - 0.52f) * 3f) * 0.2f - grain;
            }
            int craters = 11;
            for (int c = 0; c < craters; c++)
            {
                float cx = 2f + (float)rng.NextDouble() * (N - 4), cy = 2f + (float)rng.NextDouble() * (N - 4);
                float r = 1.2f + (float)rng.NextDouble() * (c < 3 ? 4.5f : 2.2f);
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < r - 0.6f) v[x, y] -= 0.14f;                                     // floor
                    else if (d < r + 0.6f) v[x, y] += dy - dx > 0f ? 0.1f : -0.05f;          // rim: bright up-left, shaded down-right
                }
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Moon" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(v[x, y]) * 255f), 0, 255);
                px[y * N + x] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // A fixed random number from -1 to 1 for each day (same every time for the same world).
        float DayRandom(int day, int salt)
        {
            uint h = (uint)(day * 73856093) ^ (uint)(salt * 19349663) ^ (uint)(generator.seed * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 32767.5f - 1f;
        }

        static readonly int SeasonColorId = Shader.PropertyToID("_SeasonColor"), SnowCoverId = Shader.PropertyToID("_SnowCover");
        void UpdateDayNight()
        {
            if (sunBaseIntensity < 0f)
            {
                sunBaseIntensity = sun.intensity;
                sunShadowBase = sun.shadowStrength;
                starBase = skyMaterial.HasProperty("_StarAmount") ? skyMaterial.GetFloat("_StarAmount") : 0.6f;
                moonColorBase = skyMaterial.HasProperty("_MoonColor") ? skyMaterial.GetColor("_MoonColor") : new Color(0.82f, 0.86f, 0.92f, 1f);
                var f = sun.transform.forward;
                sunAzimuth = Mathf.Atan2(-f.x, -f.z) * Mathf.Rad2Deg;
                timeOfDay = startTime;
                if (pendingClock.HasValue) { timeOfDay = pendingClock.Value.x; dayCount = (int)pendingClock.Value.y; pendingClock = null; }
            }
            if (!IsLoading) timeOfDay += Time.deltaTime / (dayAndNightMinutes * 60f);
            while (timeOfDay >= 1f) { timeOfDay -= 1f; dayCount++; }

            // the sun's path: up from one side at sunrise, over (tilted), down the other side - its hours of light the season's (long in
            // summer, short in winter: Calendar.SunPhase, 2026-10-29)
            float a = (Calendar.SunPhase(dayCount, timeOfDay) - 0.25f) * Mathf.PI * 2f;
            // (green things turned by the season: the blocks' shaders read it)
            Shader.SetGlobalVector(SeasonColorId, Calendar.FoliageTint(dayCount + timeOfDay));
            Shader.SetGlobalFloat(SnowCoverId, Snow.Cover(this));   // (snow lying on open ground - 17:03)
            // every day has its own sun path; it eases from one day's to the next over the day,
            // so the sun and moon never jump
            float dayPos = dayCount + timeOfDay;
            int d0 = Mathf.FloorToInt(dayPos);
            float blend = Mathf.SmoothStep(0f, 1f, dayPos - d0);
            float turn = Mathf.Lerp(DayRandom(d0, 1), DayRandom(d0 + 1, 1), blend) * sunDirectionVariation;
            float leanDeg = Mathf.Lerp(DayRandom(d0, 2), DayRandom(d0 + 1, 2), blend) * sunTiltVariation;
            var across = Quaternion.Euler(0f, sunAzimuth + turn, 0f) * Vector3.forward;
            var lean = -Vector3.Cross(Vector3.up, across).normalized; // (which side of overhead the path leans to)
            float tilt = Mathf.Clamp(sunPathTilt + sunPathLean + leanDeg, 0f, 80f) * Mathf.Deg2Rad;
            var up = Vector3.up * Mathf.Cos(tilt) + lean * Mathf.Sin(tilt);
            // (the title screen can ask for the path to cross one part of the sky, so it's seen)
            if (sunNoonOverride.HasValue && Mathf.Abs(sunNoonOverride.Value.normalized.y) < 0.99f)
            {
                up = sunNoonOverride.Value.normalized;                       // noon (and midnight's moon) here
                across = Vector3.Cross(Vector3.up, up).normalized;           // rising and setting on the horizon either side
            }
            Vector3 toSun = (across * Mathf.Cos(a) + up * Mathf.Sin(a)).normalized;
            float h = toSun.y;

            DayAmount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.12f, h));
            float night = 1f - DayAmount;
            // the weather: how overcast it is (a Dim Day's grey lid of cloud)
            Dimness = Weather.DimnessAt(this);
            Fogginess = Weather.FogAt(this);
            float dim = Dimness, fog = Fogginess;
            // the moon changes phase each night (it ticks over at noon). Night 0 is the world's first
            // night (the evening of its first day): full - half way round the phases - and from there
            // one phase a night, so with ten phases the moon is full on the 1st, 11th and 21st of every month
            int nightNumber = Mathf.FloorToInt(dayCount + timeOfDay - 0.5f);
            int nightIndex = nightNumber + moonPhases / 2 + startMoonPhase;
            MoonPhase = ((nightIndex % moonPhases) + moonPhases) % moonPhases / (float)moonPhases;
            float moonLit = 1f - Mathf.Abs(MoonPhase - 0.5f) * 2f; // 0 new .. 1 full

            if (h > -0.02f)
            {
                sun.transform.rotation = Quaternion.LookRotation(-toSun);
                // golden near the horizon, warm white high up
                sun.color = Color.Lerp(goldenHourColor, daySunColor, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.35f, h)));
                sun.intensity = sunBaseIntensity * sunBrightness * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.15f, h));
                // overcast: the sun's light weak, flat and cold through the cloud
                sun.intensity *= Mathf.Lerp(1f, overcastSunLight, dim);
                sun.color = Color.Lerp(sun.color, new Color(0.8f, 0.82f, 0.86f), dim * 0.85f);
            }
            else
            {
                sun.transform.rotation = Quaternion.LookRotation(toSun); // moonlight comes from opposite the sun
                sun.color = moonLightColor;
                // a faint glow that follows the phase: brightest at full moon, none at new moon
                sun.intensity = fullMoonLight * moonLit * moonLit * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.15f, -h));
                sun.intensity *= Mathf.Lerp(1f, overcastMoonLight, dim);   // (behind the cloud)
            }
            sun.shadowStrength = sunShadowBase * Mathf.Lerp(1f, 0.3f, dim);   // (overcast: shadows faint)

            skyMaterial.SetVector("_SunDir", toSun);
            skyMaterial.SetVector("_MoonDir", -toSun);
            skyMaterial.SetFloat("_MoonPhase", MoonPhase);
            skyMaterial.SetFloat("_Night", night);
            // (in fog the sky overhead goes the fog's colour too: nothing to see but grey)
            skyMaterial.SetColor("_ZenithColor", Color.Lerp(Color.Lerp(nightSkyColor, Color.Lerp(daySkyColor, overcastSkyColor, dim), DayAmount), SurfaceFogColor, fog * 0.9f));
            skyMaterial.SetColor("_HorizonColor", SurfaceFogColor);
            // overcast: the sun a pale smudge behind the cloud, no glow; the moon and stars mostly hidden
            skyMaterial.SetColor("_SunColor", Color.Lerp(daySunColor, overcastSkyColor * 1.25f, dim));
            skyMaterial.SetFloat("_SunGlow", sunGlow * (1f - dim));
            skyMaterial.SetFloat("_StarAmount", starBase * Mathf.Lerp(1f, overcastMoonLight * 0.5f, dim));
            skyMaterial.SetColor("_MoonColor", Color.Lerp(moonColorBase, overcastFogColor * 0.35f, dim * (1f - overcastMoonLight)));
            Shader.SetGlobalFloat(NightDimId, Mathf.Clamp01(night * (1f - nightAmbient) + DayAmount * overcastGloom * dim));
            Shader.SetGlobalFloat(DayVividId, dayColorRichness * DayAmount * (1f - 0.8f * dim));
            Shader.SetGlobalFloat(SunShadowDarkenId, sunShadowDarkness * (1f - 0.7f * dim));
            ApplyWeatherFog(fog);
            // a water world's sea: things under it fade into the murk with depth (darker at night and overcast)
            bool sea = false;   // (off everywhere now: the water itself is murky, block by block - PixelLitBlock, 2026-10-27, user: "lets make water murky by the block itself". It was a water world's sea floor fading with its depth under the sea's top.)
            var murk = waterMurkColor * Mathf.Lerp(0.06f, 1f, DayAmount) * Mathf.Lerp(1f, 0.65f, dim);
            Shader.SetGlobalFloat(SeaLevelId, generator.SeaLevel);
            Shader.SetGlobalVector(WaterMurkId, new Vector4(murk.r, murk.g, murk.b, sea ? waterMurkDepth : 0f));
        }

        // Fog days: everything nearer than the (closed-in) fog wall fades into the fog with distance -
        // blocks, creatures, torches - in the fog's colour (black at night, like the wall). Not underground:
        // it thins away as you go down, as the sky's light does. Off on clear days (the wall alone, as always).
        void ApplyWeatherFog(float fog)
        {
            if (UpdateUnderwater()) return;   // (under water, the water's murk is the only fog)
            float under = Mathf.InverseLerp(fogDarkenStartY, fogDarkenFullY, ViewerPosition.y);
            float f = fog * (1f - under * under * (3f - 2f * under));
            if (f < 0.01f) { if (RenderSettings.fog) RenderSettings.fog = false; return; }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            float wall = fogRadius - FogCloseIn;
            RenderSettings.fogStartDistance = Mathf.Lerp(wall, thickFogStart, f);
            RenderSettings.fogEndDistance = Mathf.Max(RenderSettings.fogStartDistance + 1f, Mathf.Lerp(fogRadius + fogDepth, wall + 2f, f));
            var col = CurrentFogColor;
            if (dayNightCycle) col = Color.Lerp(Color.black, col, DayAmount);
            RenderSettings.fogColor = col;
        }

        // Under water: everything fades into the water's murk with distance - the same rate as the water's
        // surface clouds what's under it from above (PixelLitBlock) - and past it there's only murk: the camera
        // clears to it instead of the sky, and draws nothing beyond underwaterViewBlocks. Back out of the
        // water, the camera is put back as it was. True while under water.
        bool UpdateUnderwater()
        {
            var cam = Camera.main;
            bool wet = false;
            if (cam != null && waterLiquid != null && !IsLoading)
            {
                ushort id = GetBlockId(Vector3Int.FloorToInt(cam.transform.position));
                foreach (var w in waterLiquid.ids) if (w == id) { wet = true; break; }
            }
            if (wet != CameraUnderwater)
            {
                CameraUnderwater = wet;
                if (cam != null)
                {
                    if (wet) { dryFarClip = cam.farClipPlane; dryClear = cam.clearFlags; dryBackground = cam.backgroundColor; }
                    else if (dryFarClip > 0f) { cam.farClipPlane = dryFarClip; cam.clearFlags = dryClear; cam.backgroundColor = dryBackground; }
                }
            }
            if (!wet) return false;

            // the murk: darker at night and on dim days, as everything else is
            float light = (dayNightCycle ? Mathf.Lerp(0.12f, 1f, DayAmount) : 1f) * (1f - 0.45f * Dimness);
            var col = underwaterColor * light; col.a = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = underwaterMurkPerBlock;
            RenderSettings.fogColor = col;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = col;
            cam.farClipPlane = underwaterViewBlocks;
            return true;
        }

        void UpdateSunDirection()
        {
            if (skyMaterial == null) return;
            if (sun == null) sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (sun != null) skyMaterial.SetVector("_SunDir", -sun.transform.forward);
        }

        static readonly int SkyDarknessId = Shader.PropertyToID("_SkyDarkness");

        void LateUpdate()
        {
            if (dayNightCycle && sun != null && skyMaterial != null) UpdateDayNight();
            else { UpdateSunDirection(); UpdateUnderwater(); } // the sun in the sky tracks the light if it moves (and under water: its murk)
            // the sky never changes with depth now (2026-11-23 20:17, user: "no lets just have the sky not change at all" - it went black down a
            // ravine, by height alone); underground you don't see it anyway
            Shader.SetGlobalFloat(SkyDarknessId, 0f);
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (Application.isPlaying) ApplyAtmosphere(); // live tweaking in Play mode
        }
#endif

        void OnDestroy()
        {
            generationStopped = true; // background chunks still being built are thrown away
            foreach (var c in chunks.Values) c.Destroy();
            Chunk.EndFades();   // (any still fading out after unloading)
            chunks.Clear();
            bulbsByChunk.Clear();
            growingByChunk.Clear();
            stageSince.Clear();
            bulbSproutedDay.Clear();
            bulbSpreadDay.Clear();
            grassDay.Clear();
            surveys.Clear();
            // what this world made for itself (2026-10-30: they outlived it, one more each world opened)
            foreach (var f in fallingBlocks) if (f.mesh != null) Destroy(f.mesh);
            foreach (var f in fallingPool) if (f.mesh != null) Destroy(f.mesh);
            fallingBlocks.Clear(); fallingPool.Clear();
            if (skyMaterial != null)
            {
                if (RenderSettings.skybox == skyMaterial) RenderSettings.skybox = null;
                if (moonTexture != null) Destroy(moonTexture);
                moonTexture = null;
                Destroy(skyMaterial);
                skyMaterial = null;
            }
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ coordinates

        public static Vector3 CenterOf(Vector3Int cell) => cell + Vector3.one * 0.5f;
        public static Vector3Int ChunkOf(Vector3Int cell) => new Vector3Int(cell.x >> Chunk.Shift, cell.y >> Chunk.Shift, cell.z >> Chunk.Shift);

        // ------------------------------------------------------------ queries

        public ushort GetBlockId(Vector3Int cell)
        {
            var cc = ChunkOf(cell);
            int i = Chunk.Index(cell.x & Chunk.Mask, cell.y & Chunk.Mask, cell.z & Chunk.Mask);
            if (chunks.TryGetValue(cc, out var chunk)) return chunk.data[i];
            if (stored.TryGetValue(cc, out var data)) return data[i];
            if (edits.TryGetValue(cell, out var changed)) return changed;   // (changed, but its chunk isn't made yet)
            // Not loaded: ask the generator directly.
            if (cell.y < WorldFloorY) return fillId;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            ushort got = generator.BlockAtWorld(cell.x, cell.y, cell.z, topId, surfaceId, fillId);
            if (System.Threading.Thread.CurrentThread.ManagedThreadId == mainThreadId)
            {
                hitchGenLookups++;
                hitchGenLookupTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            }
            return got;
        }

        public BlockType GetBlockType(Vector3Int cell) => registry.Get(GetBlockId(cell));

        public bool HasBlock(Vector3Int cell) => GetBlockId(cell) != BlockRegistry.Air;

        /// <summary>True for liquids (lava): you can move through, aim through and build into them.</summary>
        public bool IsLiquid(Vector3Int cell) => IsLiquidId(GetBlockId(cell));

        public bool IsLiquidId(ushort id)
        {
            if (id == BlockRegistry.Air) return false;
            var t = registry.Get(id);
            return t != null && t.liquid;
        }

        public bool GlowsId(ushort id)
        {
            if (id == BlockRegistry.Air) return false;
            var t = registry.Get(id);
            return t != null && t.glows;
        }

        [Header("Lava")]
        public Color lavaLightColor = new Color(1f, 0.45f, 0.15f);
        [Tooltip("How far lava's light reaches (blocks).")]
        public float lavaLightRange = 12f;
        public float lavaLightIntensity = 2.2f;

        /// <summary>True if the cell holds a block that things collide with.</summary>
        public bool IsSolid(Vector3Int cell) => IsSolidId(GetBlockId(cell));

        public bool IsSolidId(ushort id)
        {
            if (id == BlockRegistry.Air) return false;
            var t = registry.Get(id);
            return t == null || t.isSolid;
        }

        /// <summary>True if a block (or liquid, or falling block) can simply take this cell's place: air, liquids, standing grass.</summary>
        public bool IsReplaceableId(ushort id)
        {
            if (id == BlockRegistry.Air) return true;
            var t = registry.Get(id);
            return t != null && (t.liquid || t.replaceable);
        }
        public bool CanReplace(Vector3Int cell) => IsReplaceableId(GetBlockId(cell));

        bool IsCrossId(ushort id)
        {
            if (id == BlockRegistry.Air) return false;
            var t = registry.Get(id);
            return t != null && t.cross;
        }

        bool IsLeafLike(ushort id)
        {
            if (id == BlockRegistry.Air) return false;
            var t = registry.Get(id);
            return t != null && t.seeThrough && !t.liquid;
        }

        /// <summary>True if this block completely hides the faces of blocks touching it.</summary>
        public bool IsOpaque(ushort id)
        {
            if (id == BlockRegistry.Air) return false;
            var t = registry.Get(id);
            return t == null || ((t.isSolid || t.liquid) && !t.seeThrough && !t.stair && !t.table && !t.box && !t.furnace && !t.anvil && (t.liquid || t.height >= 1f));   // (nor a crafting table, open under its worktop - 2026-10-27)   // (a short block never hides what's next to or above it; nor a stair - 2026-10-26)
        }

        /// <summary>How tall the block in this cell is, of a whole block: 1 for full blocks (and air,
        /// liquids, standing grass); less for short ones - a slime's corpse is 0.5 - which sit on the
        /// bottom of their cell.</summary>
        public float HeightOf(Vector3Int cell)
        {
            ushort id = GetBlockId(cell);
            if (id == BlockRegistry.Air) return 1f;
            var t = registry.Get(id);
            if (t != null && t.halfSpot > 0) return 1f;   // (a half at the top of its cell, or standing upright: up to the cell's top - 2026-10-26)
            return t == null || t.liquid || t.cross ? 1f : Mathf.Clamp(t.height, 0.05f, 1f);
        }

        /// <summary>How tall the block in this cell is under a footprint (world x0..x1, z0..z1): HeightOf - but a stair is its
        /// whole cell high over its back and half high over its step (StairShape.TopOver; 2026-10-26), so you walk up it a half
        /// block at a time.</summary>
        public float TopIn(Vector3Int cell, float x0, float x1, float z0, float z1)
        {
            ushort id = GetBlockId(cell);
            if (id == BlockRegistry.Air) return 1f;
            var t = registry.Get(id);
            if (t != null && t.stair) return StairShape.TopOver(t.stairFacing, t.stairUpsideDown, x0 - cell.x, x1 - cell.x, z0 - cell.z, z1 - cell.z);
            if (t != null && t.halfSpot > 0) return HalfShape.TopOver(t.halfSpot, x0 - cell.x, x1 - cell.x, z0 - cell.z, z1 - cell.z);   // (the top, or upright: whole where it is, nothing beside it)
            if (t != null && t.spike != SpikeShape.None)
            {
                // a stalactite or stalagmite (2026-11-12): whole where its box is, nothing beside it (so you pass by it in its cell)
                SpikeBox(cell, id, t, out float bx0, out float bx1, out float bz0, out float bz1);
                return x1 > cell.x + bx0 && x0 < cell.x + bx1 && z1 > cell.z + bz0 && z0 < cell.z + bz1 ? 1f : 0f;
            }
            return t == null || t.liquid || t.cross ? 1f : Mathf.Clamp(t.height, 0.05f, 1f);
        }

        /// <summary>How far up its cell the block in it starts, of a whole block: 0 for nearly everything; 0.5 for a half block at the top of
        /// its cell (HalfShape spot 1) - its lower half is open, to walk, crouch or jump into (2026-11-03 02:12, user: "yes lets do that as
        /// well": it collided as a whole block till then). (An upside-down stair still counts from its cell's bottom.)</summary>
        public float BottomIn(Vector3Int cell)
        {
            ushort id = GetBlockId(cell);
            if (id == BlockRegistry.Air) return 0f;
            var t = registry.Get(id);
            return t != null && t.halfSpot == 1 ? 0.5f : 0f;
        }

        /// <summary>Across x and z (world), the part of the block in this cell that stands above feet at height feetY: the whole
        /// cell - but for a stair with your feet on its step, just its rise at the back (2026-10-26), so walking into the rise
        /// stops you against it, not back at the cell's edge.</summary>
        public void SpanAbove(Vector3Int cell, float feetY, out float x0, out float x1, out float z0, out float z1)
        {
            x0 = cell.x; x1 = cell.x + 1; z0 = cell.z; z1 = cell.z + 1;
            var t = GetBlockType(cell);
            if (t != null && t.halfSpot >= 2)
            {
                // a half standing upright: just its half - you stop against it, beside it in its cell
                HalfShape.Box(t.halfSpot, out var lo, out var hi);
                x0 = cell.x + lo.x; x1 = cell.x + hi.x; z0 = cell.z + lo.z; z1 = cell.z + hi.z;
                return;
            }
            if (t != null && t.spike != SpikeShape.None)
            {
                // a stalactite or stalagmite: just its box - you stop against the spike, not its cell's edge (2026-11-12)
                SpikeBox(cell, GetBlockId(cell), t, out float kx0, out float kx1, out float kz0, out float kz1);   // (not bx0..: the stair's, below, share this scope)
                x0 = cell.x + kx0; x1 = cell.x + kx1; z0 = cell.z + kz0; z1 = cell.z + kz1;
                return;
            }
            if (t == null || !t.stair || t.stairUpsideDown || feetY < cell.y + 0.5f - 0.01f) return;
            StairShape.Back(t.stairFacing, out float bx0, out float bx1, out float bz0, out float bz1);
            x0 = cell.x + bx0; x1 = cell.x + bx1; z0 = cell.z + bz0; z1 = cell.z + bz1;
        }

        /// <summary>Is this cell a stalactite or stalagmite? (2026-11-12)</summary>
        public bool IsSpike(Vector3Int cell)
        {
            var t = GetBlockType(cell);
            return t != null && t.spike != SpikeShape.None;
        }

        /// <summary>Solid and a whole block's worth to stand on, hold or climb onto: IsSolid, but not a stalactite or stalagmite, which are
        /// only their own thin box (2026-11-12, user: "Lets not have them read as full blocks") - a ledge, a spawning spot's ground.</summary>
        public bool IsGround(Vector3Int cell) => IsSolid(cell) && !IsSpike(cell);

        /// <summary>Is this point in something solid? IsSolid of its cell - but in a stalactite's or stalagmite's cell, only inside its box
        /// (2026-11-12).</summary>
        public bool SolidAtPoint(Vector3 p)
        {
            var cell = Vector3Int.FloorToInt(p);
            ushort id = GetBlockId(cell);
            if (!IsSolidId(id)) return false;
            var t = registry.Get(id);
            if (t == null || t.spike == SpikeShape.None) return true;
            SpikeBox(cell, id, t, out float x0, out float x1, out float z0, out float z1);
            float fx = p.x - cell.x, fz = p.z - cell.z;
            return fx >= x0 && fx < x1 && fz >= z0 && fz < z1;
        }

        /// <summary>A stalactite's or stalagmite's box in its cell (0..1 across x and z; SpikeModels.CellBox): its place in the spike counted
        /// up and down the column, as ChunkMesher.AddSpike draws it, so the box is round the spike you see (2026-11-12).</summary>
        void SpikeBox(Vector3Int cell, ushort id, BlockType t, out float x0, out float x1, out float z0, out float z1)
        {
            bool hanging = t.spike == SpikeShape.Hanging;
            int rootDir = hanging ? 1 : -1;
            int toRoot = 0, toTip = 0;
            while (toRoot < SpikeModels.MaxLength - 1 && GetBlockId(new Vector3Int(cell.x, cell.y + rootDir * (toRoot + 1), cell.z)) == id) toRoot++;
            while (toTip < SpikeModels.MaxLength - 1 && GetBlockId(new Vector3Int(cell.x, cell.y - rootDir * (toTip + 1), cell.z)) == id) toTip++;
            uint seed = LyingModels.CellSeed(cell.x, cell.y + rootDir * toRoot, cell.z);
            SpikeModels.CellBox(hanging, toRoot, toTip, seed, out x0, out x1, out z0, out z1);
        }

        /// <summary>The block type with this id string (e.g. "slime_corpse"), or null.</summary>
        public BlockType TypeById(string id)
        {
            if (registry == null) return null;
            foreach (var t in registry.blocks) if (t != null && t.id == id) return t;
            return null;
        }

        public Material MaterialFor(ushort id, int face)
        {
            var t = registry.Get(id);
            return t != null ? t.MaterialForFace(face) : null;
        }

        /// <summary>
        /// Height of the highest block in this column that blocks the sky (see-through blocks
        /// like leaves don't count). Anything below it is in shade. Reads loaded chunks directly
        /// and asks the generator for layers that aren't loaded.
        /// </summary>
        public int HighestOpaque(int x, int z)
        {
            int lx = x & Chunk.Mask, lz = z & Chunk.Mask;
            for (int cy = MaxChunkY; cy >= MinChunkY; cy--)
            {
                var cc = new Vector3Int(x >> Chunk.Shift, cy, z >> Chunk.Shift);
                ushort[] data = chunks.TryGetValue(cc, out var ch) ? ch.data
                              : stored.TryGetValue(cc, out var st) ? st : null;
                if (data == null)
                {
                    // not loaded: the generator knows the ground height (or that it's wall)
                    int g = generator.InWall(x, z) ? Mathf.Min(generator.WallTopAt(x, z), WorldTopY) : generator.HeightAt(x, z);
                    if (g >= cy * Chunk.Size) return Mathf.Min(g, cy * Chunk.Size + Chunk.Mask);
                    continue;
                }
                for (int ly = Chunk.Mask; ly >= 0; ly--)
                    if (IsOpaque(data[Chunk.Index(lx, ly, lz)])) return cy * Chunk.Size + ly;
            }
            return int.MinValue;
        }

        /// <summary>Y of the first air cell above the highest solid block in this column.</summary>
        public int SurfaceY(int x, int z)
        {
            for (int y = WorldTopY; y >= WorldFloorY; y--)
                if (IsSolid(new Vector3Int(x, y, z))) return y + 1;
            return WorldFloorY;
        }

        // ------------------------------------------------------------ edits

        readonly List<Vector3Int> placeCells = new List<Vector3Int>(3);
        readonly List<ushort> placeIds = new List<ushort>(3);
        public bool Place(BlockType type, Vector3Int cell)
        {
            ushort id = registry.IdOf(type);
            if (id == BlockRegistry.Air || !CanReplace(cell) || !InBounds(cell)) return false;
            // a crude door (2026-11-27): its bottom half here and its top half in the cell above - which must be free too
            BlockType doorTop = type.door && !type.doorTop ? type.DoorFor(type.facing, type.doorOpen, true) : null;
            var doorAbove = cell + Vector3Int.up;
            if (type.door && (type.doorTop || doorTop == null || !InBounds(doorAbove) || !CanReplace(doorAbove) || IsLiquid(doorAbove))) return false;
            // Grass smothered by a solid block turns back into dirt.
            var below = cell + Vector3Int.down;
            bool smother = topId != surfaceId && IsOpaque(id) && GetBlockId(below) == topId;
            if (doorTop == null && !smother) SetBlock(cell, id);
            else
            {
                // (2026-11-29, user: "placing block causes frame drops": the block, a door's top half and the grass under it turned to dirt were
                //  each set on their own, and each rebuilt its chunk's mesh at once - so most blocks put down outdoors built the same chunk twice
                //  in the frame, more at a chunk's edge. Set together, each chunk they touch is rebuilt once)
                placeCells.Clear(); placeIds.Clear();
                placeCells.Add(cell); placeIds.Add(id);
                if (doorTop != null) { placeCells.Add(doorAbove); placeIds.Add(registry.IdOf(doorTop)); }
                if (smother) { placeCells.Add(below); placeIds.Add(surfaceId); }
                SetBlocks(placeCells, placeIds);
            }
            PlayClip(type.placeSound, CenterOf(cell));
            return true;
        }

        // (inside the world: between its floor and top, and not past its edge - a block asked for out there, by another
        // player say, would grow a chunk outside the world and keep it in the save, 2026-10-30)
        public bool InBounds(Vector3Int cell) => cell.y >= WorldFloorY && cell.y <= WorldTopY && !generator.OutsideWorld(cell.x, cell.z);

        public bool Break(Vector3Int cell)
        {
            if (!InBounds(cell)) return false;
            var type = GetBlockType(cell);
            if (!HasBlock(cell)) return false;
            if (type != null && type.unbreakable) return false;
            SetBlock(cell, BlockRegistry.Air);
            if (type != null) PlayClip(type.breakSound, CenterOf(cell));
            return true;
        }

        public void SetBlock(Vector3Int cell, ushort id) => SetBlock(cell, id, true);
        /// <summary>Like SetBlock, but the chunks are redone over the next frames (for many edits at once).</summary>
        public void SetBlockSoon(Vector3Int cell, ushort id) => SetBlock(cell, id, false);

        /// <summary>
        /// Several SetBlocks at once, shown at once - but each chunk they touch (and each neighbour whose edge faces they change) is rebuilt
        /// only once, not once per block (2026-11-08: a pushed row of up to 12 blocks rebuilt its chunk 12 times in one frame lifting
        /// them out, and again setting them down - the stutter). Light further off is redone over the next frames, as SetBlock leaves it.
        /// </summary>
        public void SetBlocks(List<Vector3Int> cells, List<ushort> ids)
        {
            var redo = new HashSet<Vector3Int>();
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                SetBlock(cell, ids[i], false);
                var cc = ChunkOf(cell);
                redo.Add(cc);
                int lx = cell.x & Chunk.Mask, ly = cell.y & Chunk.Mask, lz = cell.z & Chunk.Mask;
                if (lx <= 1) redo.Add(cc + Vector3Int.left);
                if (lx >= Chunk.Mask - 1) redo.Add(cc + Vector3Int.right);
                if (ly <= 1) redo.Add(cc + Vector3Int.down);
                if (ly >= Chunk.Mask - 1) redo.Add(cc + Vector3Int.up);
                if (lz <= 1) redo.Add(cc + new Vector3Int(0, 0, -1));
                if (lz >= Chunk.Mask - 1) redo.Add(cc + new Vector3Int(0, 0, 1));
            }
            foreach (var cc in redo)
                if (chunks.TryGetValue(cc, out var c) && c.meshDirty) c.Rebuild(this);
        }

        // immediate = false: just mark the chunks for rebuilding (they're redone over the next
        // frames within the streaming budget) - used by flowing lava, which changes many cells.
        void SetBlock(Vector3Int cell, ushort id, bool immediate)
        {
            ushort was = SetBlockOne(cell, id, immediate);
            if (was != id) DoorFollows(cell, was, id, immediate);   // (a door's other half - 2026-11-27)
        }

        // a crude door's two halves change together (2026-11-27, user: "Lets make doors"): one half swung open or shut, the other swings with it; one
        // taken away (broken, burnt, pushed, replaced - by anything, here or by another player), the other goes too, giving nothing (the half broken
        // gives the door). It reaches the other only if that's the same door's other half, so it stops there
        void DoorFollows(Vector3Int cell, ushort was, ushort id, bool immediate)
        {
            if (was == BlockRegistry.Air) return;
            var wt = registry.Get(was);
            if (wt == null || !wt.door) return;
            var other = cell + (wt.doorTop ? Vector3Int.down : Vector3Int.up);
            if (!InBounds(other)) return;
            var ot = GetBlockType(other);
            if (ot == null || !ot.door || ot.doorTop == wt.doorTop || ot.Upright != wt.Upright) return;
            var nt = id == BlockRegistry.Air ? null : registry.Get(id);
            if (nt != null && nt.door && nt.Upright == wt.Upright && nt.doorTop == wt.doorTop)
            {
                var want = wt.Upright.DoorFor(nt.facing, nt.doorOpen, !nt.doorTop);   // (swung, or turned: the other half to match)
                if (want != null && want != ot) SetBlock(other, registry.IdOf(want), immediate);
                return;
            }
            SetBlock(other, BlockRegistry.Air, immediate);
        }

        // one cell's block set (SetBlock - which keeps a door's two halves together - calls this): what was there before
        ushort SetBlockOne(Vector3Int cell, ushort id, bool immediate)
        {
            var cc = ChunkOf(cell);
            if (!chunks.TryGetValue(cc, out var chunk)) chunk = LoadChunk(cc);
            int lx = cell.x & Chunk.Mask, ly = cell.y & Chunk.Mask, lz = cell.z & Chunk.Mask;
            int index = Chunk.Index(lx, ly, lz);
            // Light only changes if the cell went from letting light through to blocking it, or back.
            bool lightChanges = IsOpaque(chunk.data[index]) != IsOpaque(id);
            // Leaves hide faces that face leaves buried two blocks deep, so an edit near a chunk's
            // edge can change what the next chunk over should show: widen the edge by one.
            int edge = IsLeafLike(chunk.data[index]) || IsLeafLike(id) ? 1 : 0;
            int oldTop = lightChanges ? HighestOpaque(cell.x, cell.z) : 0;
            ushort was = chunk.data[index];
            chunk.data[index] = id;
            if (was != id) BulbChanged(cc, cell, was, id);
            chunk.edited = true;
            edits[cell] = id;                         // (kept, and sent to anyone joining)
            NoteEdit(cell);                           // (the far land's stand-in shows it too)
            WorldNet.BlockChanged?.Invoke(cell, id);  // (hosting: everyone else sees it too)
            int newTop = lightChanges ? HighestOpaque(cell.x, cell.z) : 0;
            if (lightChanges) SetColumnTop(cell.x, cell.z, newTop);
            ScheduleLiquidsAround(cell); // liquids next to here may now flow, or lose what feeds them
            // standing grass loses its footing when the ground under it goes (or turns to something else)
            var above = cell + Vector3Int.up;
            // (not a ladder or vines: those hang on the wall beside them, not on what's under them)
            if (!IsSolidId(id) && above.y <= WorldTopY && IsCrossId(GetBlockId(above)) && !(GetBlockType(above)?.climbable ?? false)) SetBlock(above, BlockRegistry.Air, immediate);
            fallPending.Add(cell); fallPending.Add(cell + Vector3Int.up); // loose blocks here or above may now fall

            if (!immediate)
            {
                chunk.meshDirty = true;
                if (lx <= edge) MarkDirty(cc + Vector3Int.left);
                if (lx >= Chunk.Mask - edge) MarkDirty(cc + Vector3Int.right);
                if (ly <= edge) MarkDirty(cc + Vector3Int.down);
                if (ly >= Chunk.Mask - edge) MarkDirty(cc + Vector3Int.up);
                if (lz <= edge) MarkDirty(cc + new Vector3Int(0, 0, -1));
                if (lz >= Chunk.Mask - edge) MarkDirty(cc + new Vector3Int(0, 0, 1));
                if (lightChanges) MarkLightChange(cell, oldTop, newTop);
                return was;
            }
            // mark the wider area for relighting first, so the rebuilds right here clear their marks
            if (lightChanges) MarkLightChange(cell, oldTop, newTop);
            chunk.Rebuild(this);

            // Faces of neighbouring chunks may have been hidden or revealed.
            if (lx <= edge) RebuildIfLoaded(cc + Vector3Int.left);
            if (lx >= Chunk.Mask - edge) RebuildIfLoaded(cc + Vector3Int.right);
            if (ly <= edge) RebuildIfLoaded(cc + Vector3Int.down);
            if (ly >= Chunk.Mask - edge) RebuildIfLoaded(cc + Vector3Int.up);
            if (lz <= edge) RebuildIfLoaded(cc + new Vector3Int(0, 0, -1));
            if (lz >= Chunk.Mask - edge) RebuildIfLoaded(cc + new Vector3Int(0, 0, 1));
            return was;
        }

        // Redo the lighting of only the chunks whose sky light can actually have changed.
        // Sky light reaches Chunk.SkyReach blocks through air (plus a block of blending), so:
        //  - the column's top didn't move: only cells within that reach of this cell change;
        //  - the column's top moved (sky opened or closed): cells from just below the lower top
        //    to just above the higher one, within that reach sideways.
        // Chunks lying wholly in the fully dark depths are skipped: their sky light shows as black anyway.
        void MarkLightChange(Vector3Int cell, int oldTop, int newTop)
        {
            int reach = Chunk.SkyReach + 2;
            int yLo = cell.y - reach, yHi = cell.y + reach;
            if (oldTop != newTop)
            {
                yLo = Mathf.Min(yLo, Mathf.Min(oldTop, newTop) - reach);
                yHi = Mathf.Max(yHi, Mathf.Max(oldTop, newTop) + reach);
            }
            int darkBelow = Mathf.FloorToInt(fogDarkenFullY) - 2;
            yLo = Mathf.Max(yLo, darkBelow, WorldFloorY);
            yHi = Mathf.Min(yHi, WorldTopY);
            if (yLo > yHi) return;

            var a = ChunkOf(new Vector3Int(cell.x - reach, yLo, cell.z - reach));
            var b = ChunkOf(new Vector3Int(cell.x + reach, yHi, cell.z + reach));
            for (int y = a.y; y <= b.y; y++)
            for (int z = a.z; z <= b.z; z++)
            for (int x = a.x; x <= b.x; x++)
                MarkDirty(new Vector3Int(x, y, z));
        }

        /// <summary>Draw the chunk with this cell in it again, its blocks unchanged (a crude box opened or shut - BoxLidView, 2026-11-08).</summary>
        public void RemeshCell(Vector3Int cell) => MarkDirty(ChunkOf(cell));

        void MarkDirty(Vector3Int cc)
        {
            if (chunks.TryGetValue(cc, out var c)) c.meshDirty = true;
        }

        void RebuildIfLoaded(Vector3Int cc)
        {
            if (chunks.TryGetValue(cc, out var c)) c.Rebuild(this);
        }

        // ------------------------------------------------------------ streaming

        // ---- hitch log (2026-10-27 22:49, user: "when flying down to see the hollow i notice major frame drops"): a frame
        // over 40 ms writes one line to the log saying where this script's time went in the frame before (each part of
        // Update, the meshes put in, the generator asked block by block from the game for places not loaded yet), what
        // was waiting, and whether the garbage collector ran - so the cause can be found from the log. At most twice a second.
        [Tooltip("Write a line to the log for each frame over 40 ms, saying where the time went.")]
        public bool logHitches = true;
        static int mainThreadId = -1;
        static long hitchGenLookupTicks; static int hitchGenLookups;
        readonly System.Diagnostics.Stopwatch hitchWatch = new System.Diagnostics.Stopwatch();
        readonly double[] hitchParts = new double[8], hitchLast = new double[8];
        static readonly string[] HitchNames = { "plan", "generated-in", "meshes-in", "start-work", "visibility", "liquids", "falling", "grass+bulbs" };
        int hitchMeshes, hitchMeshesLast; double hitchMeshMax, hitchMeshMaxLast;
        int hitchLookupsLast; double hitchLookupMsLast; int hitchGcLast = -1; float nextHitchLog; bool hitchPlannedLast, hitchPlanned;
        void HitchLap(int part) { hitchParts[part] += hitchWatch.Elapsed.TotalMilliseconds; hitchWatch.Restart(); }

        void HitchReport()
        {
            if (mainThreadId < 0) mainThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
            float frameMs = Time.unscaledDeltaTime * 1000f;
            int gc = System.GC.CollectionCount(0);
            if (logHitches && frameMs > 40f && Time.unscaledTime >= nextHitchLog && !IsLoading)
            {
                nextHitchLog = Time.unscaledTime + 0.5f;
                var sb = new System.Text.StringBuilder(256);
                sb.Append("[Hitch] frame ").Append(frameMs.ToString("0")).Append(" ms at y ").Append(Mathf.FloorToInt(ViewerPosition.y)).Append(" | BlockWorld.Update ");
                double total = 0; for (int i = 0; i < hitchLast.Length; i++) total += hitchLast[i];
                sb.Append(total.ToString("0.0")).Append(" ms:");
                for (int i = 0; i < hitchLast.Length; i++) if (hitchLast[i] >= 0.5) sb.Append(' ').Append(HitchNames[i]).Append(' ').Append(hitchLast[i].ToString("0.0"));
                if (hitchPlannedLast) sb.Append(" (re-planned)");
                sb.Append(" | meshes in ").Append(hitchMeshesLast).Append(" (slowest ").Append(hitchMeshMaxLast.ToString("0.0")).Append(" ms)");
                sb.Append(" | generator lookups from the game ").Append(hitchLookupsLast).Append(" in ").Append(hitchLookupMsLast.ToString("0.0")).Append(" ms");
                sb.Append(" | chunks ").Append(chunks.Count).Append(", generating ").Append(generating.Count).Append(", meshing ").Append(meshJobs)
                  .Append(", meshes waiting ").Append(meshQueue.Count).Append(", generated waiting ").Append(generatedQueue.Count);
                int lp = 0; foreach (var l in liquids) lp += l.pending.Count + l.settling.Count;
                sb.Append(", liquid cells waiting ").Append(lp).Append(", falling waiting ").Append(fallPending.Count);
                if (hitchGcLast >= 0 && gc != hitchGcLast) sb.Append(" | GARBAGE COLLECTED x").Append(gc - hitchGcLast);
                sb.Append(" | heap ").Append((System.GC.GetTotalMemory(false) / (1024 * 1024))).Append(" MB");
                Debug.Log(sb.ToString());
            }
            hitchGcLast = gc;
            // this frame's figures become the last frame's
            for (int i = 0; i < hitchParts.Length; i++) { hitchLast[i] = hitchParts[i]; hitchParts[i] = 0; }
            hitchMeshesLast = hitchMeshes; hitchMeshMaxLast = hitchMeshMax; hitchMeshes = 0; hitchMeshMax = 0;
            hitchLookupsLast = hitchGenLookups; hitchLookupMsLast = hitchGenLookupTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            hitchGenLookups = 0; hitchGenLookupTicks = 0;
            hitchPlannedLast = hitchPlanned; hitchPlanned = false;
        }

        void Update()
        {
            HitchReport();
            hitchWatch.Restart();
            Vector3 viewPos = ViewerPosition;
            var here = new Vector2(viewPos.x, viewPos.z);

            // Re-plan after moving a few blocks: load what's now inside the fog, drop what's behind it.
            // (or after moving up or down into another chunk layer, so the layers around you load first)
            int layer = Mathf.FloorToInt(viewPos.y) >> Chunk.Shift;
            if ((here - lastPlanned).sqrMagnitude > 4f * 4f || layer != lastPlannedLayer)
            {
                lastPlanned = here;
                lastPlannedLayer = layer;
                BuildWantedList(here);
                UnloadBehindFog(here);
                PlanAwake(here);
                hitchPlanned = true;
            }
            HitchLap(0);

            // Load and build nearest chunks first, until this frame's time budget is used.
            streamTimer.Restart();
            float budget = IsLoading ? loadingBudgetMs : streamingBudgetMs;
            // New chunks are generated on the other cores; here they're picked up as they finish,
            // and meshed once the chunks around them are in (so their edges don't have to be
            // worked out block by block from the generator).
            CollectGenerated();
            HitchLap(1);
            CollectMeshes(budget * 0.5f); // (leaves time to hand the workers more chunks)
            HitchLap(2);
            int cap = IsLoading ? Mathf.Max(1, SystemInfo.processorCount - 1) : GenerationWorkers;   // (generating and meshing together, 22:55 - every core but one while the world first loads, behind the loading screen)
            bool allUnderway = true;   // (every chunk you need is in, or being made)
            foreach (var cc in wanted)
            {
                if (streamTimer.Elapsed.TotalMilliseconds >= budget) { allUnderway = false; break; }
                if (!chunks.TryGetValue(cc, out var chunk))
                {
                    if (stored.ContainsKey(cc)) chunk = LoadChunk(cc);              // edited before: instant
                    else
                    {
                        if (generating.Count + meshJobs < cap && !generating.Contains(cc)) StartGenerating(cc);
                        if (!generating.Contains(cc)) allUnderway = false;
                        continue;
                    }
                }
                if (chunk.meshDirty && !chunk.meshing && generating.Count + meshJobs < cap && NeighboursReady(cc)) StartMeshing(chunk);
            }
            // the Great Game's awake box: rated in the background, with the workers' spare time (half of them at most)
            if (allUnderway && !IsLoading) AwakenChunks(Mathf.Max(1, GenerationWorkers / 2) - generating.Count);
            HitchLap(3);

            if (IsLoading) UpdateLoading(here);
            Chunk.FadesOn = !IsLoading;   // (chunks coming into sight and going fade - not while the world loads)
            UpdateVisibility(here);
            Chunk.TickFades(Time.deltaTime);
            KeepWallInView(viewPos);
            HitchLap(4);
            if (WorldNet.Simulates)
            {
                UpdateLavaFlow();
                HitchLap(5);
                UpdateFalling();
                HitchLap(6);
                UpdateGrassSpread();
                UpdateRopeBulbs();
                UpdateRopeGrowing();
                HitchLap(7);
            }
            else
            {
                // in someone else's world: their copy runs liquids, falling blocks and grass, and
                // sends what changes; nothing is worked out here
                fallPending.Clear();
                foreach (var l in liquids) { l.pending.Clear(); l.settling.Clear(); }
            }
        }

        // ------------------------------------------------------------ kept and sent changes

        /// <summary>Changes to go in as their chunks are made (a kept world, before anything is built).</summary>
        public void LoadEdits(List<KeyValuePair<Vector3Int, ushort>> list)
        {
            foreach (var e in list) AddToOverlay(e.Key, e.Value);
        }

        void AddToOverlay(Vector3Int cell, ushort id)
        {
            edits[cell] = id;
            NoteEdit(cell);
            var cc = ChunkOf(cell);
            int index = Chunk.Index(cell.x & Chunk.Mask, cell.y & Chunk.Mask, cell.z & Chunk.Mask);
            if (stored.TryGetValue(cc, out var data)) { data[index] = id; return; }   // (kept in memory: change it there)
            if (!overlay.TryGetValue(cc, out var l)) overlay[cc] = l = new List<KeyValuePair<int, ushort>>();
            l.Add(new KeyValuePair<int, ushort>(index, id));
        }

        // a freshly made chunk takes the changes waiting for it
        void ApplyOverlay(Chunk chunk)
        {
            if (!overlay.TryGetValue(chunk.coord, out var l)) return;
            foreach (var e in l) chunk.data[e.Key] = e.Value;
            chunk.edited = true;
            overlay.Remove(chunk.coord);
        }

        /// <summary>
        /// A change sent by the host: shown straight away if its chunk is here, otherwise kept for
        /// when it is. soon: just mark the chunks for redoing (for many at once).
        /// </summary>
        public void ApplyRemoteEdit(Vector3Int cell, ushort id, bool soon = false)
        {
            if (cell.y < WorldFloorY || cell.y > WorldTopY) return;
            if (chunks.ContainsKey(ChunkOf(cell)))
            {
                if (GetBlockId(cell) != id) SetBlock(cell, id, !soon);
                else edits[cell] = id;
            }
            else AddToOverlay(cell, id);
        }

        /// <summary>Sets the clock (time of day 0..1, and the day), now or as soon as the sky is set up.</summary>
        public void SetClock(float time, int day)
        {
            if (sunBaseIntensity < 0f && dayNightCycle) { pendingClock = new Vector2(Mathf.Repeat(time, 1f), day); return; }
            timeOfDay = Mathf.Repeat(time, 1f);
            dayCount = day;
        }
        Vector2? pendingClock;

        // ------------------------------------------------------------ grass spreading

        [Header("Grass spreading")]
        [Tooltip("Grass creeps onto bare dirt next to it (one block up or down too), if the dirt is open to the sky.")]
        public bool grassSpreads = true;
        // On the Toll since 2026-11-29 00:29, user: "lets move Grass creeping over dirt to the toll": no timer. Each column of chunks gets a grass
        // token at every midnight (2026-11-29 00:32, user: "lets make dirt gen a token in a chunk and the stack togethr so the chang at the sam time" (chose: stack while away)): its tokens stack while you're away, and
        // once you're back near it (grassGrowRadius) they're spent all at once - a ring for each: every bare dirt block open to the sky next
        // to grass (a block up or down too) turns to grass, then the next ring, so three midnights away and three rings come in together.
        // Counted from the day it was last brought up to date (grassDay, kept with the world - version 35); by the host.
        // (It was a random creep by the clock - 24 columns every 0.5 s at a quarter chance, since 2026-11-10 04:15.)
        [Tooltip("How far around you (blocks) the chunks' grass tokens are spent.")]
        [Min(4)] public int grassGrowRadius = 32;
        // (left from the timer, unused since the toll - kept so nothing that still names them breaks)
        [HideInInspector] public float grassGrowSeconds = 0.5f;
        [HideInInspector] public int grassChecks = 24;
        [HideInInspector] public float grassTakeChance = 0.25f;
        /// <summary>The most rings a column of chunks keeps stacked: a chunk's width, 32 (chunks are 32 x 32 blocks; it was 16 by mistake till
        /// 2026-11-29 14:22, user: "Chuncks should be 32by32 blocks"). By then any dug patch in it is green.</summary>
        public const int GrassTokensMost = 32;

        // the world day (Toll.Day - midnights rung) each column of chunks last had its grass tokens spent; one first seen starts from today
        readonly Dictionary<Vector2Int, int> grassDay = new Dictionary<Vector2Int, int>();
        readonly List<Vector3Int> grassTaking = new List<Vector3Int>();
        float nextGrassLook;

        /// <summary>Each column of chunks' grass day, for keeping the world (WorldSave version 35).</summary>
        public void KeepGrassDays(List<KeyValuePair<Vector2Int, int>> into) { foreach (var kv in grassDay) into.Add(kv); }

        void UpdateGrassSpread()
        {
            if (!grassSpreads || topId == surfaceId || IsLoading || !Forgotten.Player.Toll.Running || Time.time < nextGrassLook) return;
            nextGrassLook = Time.time + 1f;
            int today = Forgotten.Player.Toll.Day, size = Chunk.Size;
            var view = ViewerPosition;
            int vx = Mathf.FloorToInt(view.x), vz = Mathf.FloorToInt(view.z), r = grassGrowRadius;
            for (int ccx = (vx - r) >> Chunk.Shift; ccx <= (vx + r) >> Chunk.Shift; ccx++)
            for (int ccz = (vz - r) >> Chunk.Shift; ccz <= (vz + r) >> Chunk.Shift; ccz++)
            {
                int x0 = ccx * size, z0 = ccz * size;
                // only a column that's here to look at (its middle's ground loaded): one that isn't keeps its tokens
                int my = HighestOpaque(x0 + size / 2, z0 + size / 2);
                if (my == int.MinValue || !chunks.ContainsKey(ChunkOf(new Vector3Int(x0 + size / 2, my, z0 + size / 2)))) continue;
                var key = new Vector2Int(ccx, ccz);
                if (!grassDay.TryGetValue(key, out int last) || last > today) { grassDay[key] = today; continue; }   // (first seen, or the clock turned back: from today)
                int tokens = Mathf.Min(today - last, GrassTokensMost);
                if (tokens <= 0) continue;
                grassDay[key] = today;
                for (int ring = 0; ring < tokens; ring++)   // (its stacked tokens, all spent now: a ring each, one after another)
                {
                    grassTaking.Clear();
                    for (int x = x0; x < x0 + size; x++)
                    for (int z = z0; z < z0 + size; z++)
                    {
                        int y = HighestOpaque(x, z);
                        if (y == int.MinValue || y >= WorldTopY) continue;
                        var cell = new Vector3Int(x, y, z);
                        if (!chunks.ContainsKey(ChunkOf(cell)) || GetBlockId(cell) != surfaceId) continue;
                        if (HasBlock(cell + Vector3Int.up)) continue; // needs open air above (not water, not lava)
                        if (GrassNextTo(cell)) grassTaking.Add(cell);
                    }
                    if (grassTaking.Count == 0) break;   // (nothing more to green here)
                    foreach (var cell in grassTaking) SetBlock(cell, topId, false);   // (after the look: one ring a token)
                }
            }
        }

        bool GrassNextTo(Vector3Int cell)
        {
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                if (GetBlockId(cell + new Vector3Int(dx, dy, dz)) == topId) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ rope grass bulbs
        // A rope grass bulb, buried in the ground, grows rope grass on the open dirt and grass
        // around and above it, a tuft at a time, till the ground there is fairly full - a meadow
        // over every bulb. Grown on the host (like grass spreading), for bulbs near you.

        [Header("Rope grass bulbs")]
        [Tooltip("Rope grass bulbs grow rope grass on the dirt and grass around them.")]
        public bool ropeBulbsGrow = true;
        [Tooltip("Seconds between looks at the bulbs near you (each puts up its sprouts once a day).")]
        [Min(0.1f)] public float ropeBulbGrowSeconds = 3f;
        [Tooltip("How many sprouts a bulb puts up each day of the world's time (2026-10-26, user: \"a bulb starts a new set of 3 rope grass sprouts each day\").")]
        [Range(0, 16)] public int ropeBulbSproutsPerDay = 3;
        [Tooltip("How far out from a bulb (blocks, sideways) it grows rope grass.")]
        [Range(1, 16)] public int ropeBulbReach = 6;   // (the same as the meadows the world makes: 9 for a while on 2026-10-26 - "let's make bulb reach consistent at 9" - then 6 with them, "let's make rope grass meadow smaller")
        [Tooltip("How far above a bulb the ground may be for it to grow rope grass there (blocks).")]
        [Range(1, 16)] public int ropeBulbReachUp = 8;
        [Tooltip("A tuft won't grow where this many of the 8 spots around it already have rope grass (keeps it in clumps, not a solid carpet).")]
        [Range(1, 8)] public int ropeBulbCrowding = 4;
        [Tooltip("Only bulbs within this many blocks of you grow.")]
        [Min(8)] public int ropeBulbAwakeRadius = 64;
        [Tooltip("Every this many of the world's days, a bulb turns one dirt block near it into a new bulb (2026-10-26, user: \"after 5 days one of the dirt blocks near the bulb is turned into a bulb\"). 0 = never.")]
        [Range(0, 60)] public int ropeBulbSpreadDays = 5;
        [Tooltip("How near (blocks, any way) the dirt it turns into a bulb must be.")]
        [Range(1, 8)] public int ropeBulbSpreadReach = 3;
        [Tooltip("A bulb doesn't make a new one while this many bulbs (itself included) are already within its reach (ropeBulbReach) - keeps them from filling the ground.")]
        [Range(1, 32)] public int ropeBulbClusterMax = 7;   // (4 until 2026-10-26 - user: "bump up max bulb growth to 7")

        // the bulbs in each loaded chunk (only chunks that have any)
        readonly Dictionary<Vector3Int, List<Vector3Int>> bulbsByChunk = new Dictionary<Vector3Int, List<Vector3Int>>();
        float nextBulbTick;

        // a chunk has come in: note its bulbs
        void FindBulbs(Chunk chunk)
        {
            FindGrowing(chunk);
            bulbsByChunk.Remove(chunk.coord);
            ushort bulb = generator.ropeBulbId;
            if (bulb == BlockRegistry.Air) return;
            List<Vector3Int> list = null;
            var d = chunk.data;
            for (int i = 0; i < d.Length; i++)
            {
                if (d[i] != bulb) continue;
                if (list == null) list = new List<Vector3Int>();
                // (the index runs x, then z, then y: see Chunk.Index)
                list.Add(chunk.Origin + new Vector3Int(i & Chunk.Mask, i >> (Chunk.Shift * 2), (i >> Chunk.Shift) & Chunk.Mask));
            }
            if (list != null) bulbsByChunk[chunk.coord] = list;
        }

        // a block changed: a bulb put down or taken away
        void BulbChanged(Vector3Int cc, Vector3Int cell, ushort was, ushort now)
        {
            GrowingChanged(cc, cell, was, now);
            ushort bulb = generator.ropeBulbId;
            if (bulb == BlockRegistry.Air || (was != bulb && now != bulb)) return;
            bulbsByChunk.TryGetValue(cc, out var list);
            if (now == bulb)
            {
                if (list == null) bulbsByChunk[cc] = list = new List<Vector3Int>();
                if (!list.Contains(cell)) list.Add(cell);
            }
            else
            {
                bulbSproutedDay.Remove(cell);   // (a bulb taken away forgets its days; one put down starts its own)
                bulbSpreadDay.Remove(cell);
                if (list != null)
                {
                    list.Remove(cell);
                    if (list.Count == 0) bulbsByChunk.Remove(cc);
                }
            }
        }

        /// <summary>Each rope grass bulb's days, for keeping the world (WorldSave version 20): the day it last put up its
        /// sprouts and the day it last made a new bulb (or appeared), so its five days go on counting after loading.</summary>
        public void KeepBulbDays(List<WorldSave.KeptBulb> into)
        {
            foreach (var kv in bulbSpreadDay)
            {
                if (!bulbSproutedDay.TryGetValue(kv.Key, out int sprouted)) sprouted = kv.Value;
                into.Add(new WorldSave.KeptBulb { at = kv.Key, sproutedDay = sprouted, spreadDay = kv.Value });
            }
            foreach (var kv in bulbSproutedDay)
                if (!bulbSpreadDay.ContainsKey(kv.Key))
                    into.Add(new WorldSave.KeptBulb { at = kv.Key, sproutedDay = kv.Value, spreadDay = kv.Value });
        }

        readonly List<Vector3Int> bulbsAwake = new List<Vector3Int>();
        // the world day (FloorToInt of dayCount + timeOfDay) each bulb last put up its sprouts. Kept with the world (WorldSave
        // version 20, KeepBulbDays); a bulb with none kept (an older save, or one never seen near you) - a
        // bulb first seen this session counts today as done, and starts tomorrow
        readonly Dictionary<Vector3Int, int> bulbSproutedDay = new Dictionary<Vector3Int, int>();
        // the world day each bulb last made a new bulb (or appeared, or was first seen) - kept with the world too
        readonly Dictionary<Vector3Int, int> bulbSpreadDay = new Dictionary<Vector3Int, int>();
        readonly List<Vector3Int> bulbsSpreading = new List<Vector3Int>();

        void UpdateRopeBulbs()
        {
            ushort grass = generator.ropeGrassId;
            if (!ropeBulbsGrow || grass == BlockRegistry.Air || bulbsByChunk.Count == 0 || Time.time < nextBulbTick) return;
            nextBulbTick = Time.time + ropeBulbGrowSeconds;
            var view = ViewerPosition;
            float awake2 = (float)ropeBulbAwakeRadius * ropeBulbAwakeRadius;
            bulbsAwake.Clear();
            foreach (var list in bulbsByChunk.Values)
                foreach (var b in list)
                {
                    float dx = b.x + 0.5f - view.x, dz = b.z + 0.5f - view.z;
                    if (dx * dx + dz * dz <= awake2) bulbsAwake.Add(b);
                }
            // once a day, each bulb near you puts up a new set of sprouts (ropeBulbSproutsPerDay), where there's room for them
            int today = Mathf.FloorToInt(dayCount + timeOfDay);
            foreach (var b in bulbsAwake)
            {
                if (!bulbSproutedDay.TryGetValue(b, out int last)) { bulbSproutedDay[b] = Forgotten.Player.Toll.BelongsTo; continue; }   // (its first day the Toll's - tomorrow if come by in the grace before midnight, so that toll passes it by: 2026-11-29 00:25, user: "lets make shure it keeping track by the tokens and not a timer for the thing afected")
                if (last >= today) continue;
                bulbSproutedDay[b] = today;
                // (a set for each day it was left alone, up to the Toll's most at once - its tokens, 2026-11-04 20:16, user: "Lets add tokens to plants food and torches" (chose: keep them going while away))
                int sets = Mathf.Min(today - last, Forgotten.Player.Toll.MostAtOnce), want = ropeBulbSproutsPerDay * sets;
                int grown = 0;
                for (int tries = 0; tries < want * 4 && grown < want; tries++)
                    if (GrowFromBulb(b, grass)) grown++;
            }
            // every ropeBulbSpreadDays days, each bulb near you turns a dirt block near it into a new bulb
            if (ropeBulbSpreadDays <= 0) return;
            bulbsSpreading.Clear();
            foreach (var b in bulbsAwake)
            {
                if (!bulbSpreadDay.TryGetValue(b, out int since)) { bulbSpreadDay[b] = Forgotten.Player.Toll.BelongsTo; continue; }   // (the same)
                if (today - since < ropeBulbSpreadDays) continue;
                int spreads = Mathf.Min((today - since) / ropeBulbSpreadDays, 2);   // (left alone through more than one spreading: caught up, up to twice - 2026-11-04 20:16)
                bulbSpreadDay[b] = today;
                for (int k = 0; k < spreads; k++) bulbsSpreading.Add(b);   // (done after the loop: a new bulb changes the lists bulbsAwake came from)
            }
            foreach (var b in bulbsSpreading) SpreadBulb(b);
        }

        // turn one dirt block near the bulb into a new bulb, unless enough bulbs are already round it. True if it did
        bool SpreadBulb(Vector3Int bulb)
        {
            ushort id = generator.ropeBulbId;
            if (id == BlockRegistry.Air || BulbsNear(bulb, ropeBulbReach) >= ropeBulbClusterMax) return false;
            int r = ropeBulbSpreadReach;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var c = bulb + new Vector3Int(UnityEngine.Random.Range(-r, r + 1), UnityEngine.Random.Range(-r, r + 1), UnityEngine.Random.Range(-r, r + 1));
                if (c == bulb || !chunks.ContainsKey(ChunkOf(c))) continue;
                if (GetBlockId(c) != surfaceId) continue;   // dirt only (not grass, stone or anything placed)
                SetBlock(c, id, false);
                bulbSpreadDay[c] = Forgotten.Player.Toll.BelongsTo;   // (its own five days start now - counted in tolls, tomorrow's if begun in the grace: 2026-11-29)
                return true;
            }
            return false;
        }

        int BulbsNear(Vector3Int at, int reach)
        {
            int n = 0;
            float r2 = (float)reach * reach;
            foreach (var list in bulbsByChunk.Values)
                foreach (var b in list)
                {
                    float dx = b.x - at.x, dz = b.z - at.z;
                    if (dx * dx + dz * dz <= r2) n++;
                }
            return n;
        }

        // one try: a spot near the bulb (nearer ones likelier), on open dirt or grass. True if it put a sprout up
        bool GrowFromBulb(Vector3Int bulb, ushort grass)
        {
            int r = ropeBulbReach;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                int dx = UnityEngine.Random.Range(-r, r + 1), dz = UnityEngine.Random.Range(-r, r + 1);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > r) continue;   // (no further than the reach, as the meadows the world makes)
                if (UnityEngine.Random.value > 1f - 0.6f * d / (r + 1f)) continue;   // (thinner toward the edge)
                int x = bulb.x + dx, z = bulb.z + dz;
                int y = HighestOpaque(x, z);
                if (y == int.MinValue || y <= bulb.y || y - bulb.y > ropeBulbReachUp || y + 2 > WorldTopY) continue;
                var ground = new Vector3Int(x, y, z);
                if (!chunks.ContainsKey(ChunkOf(ground))) continue;
                ushort g = GetBlockId(ground);
                if (g != surfaceId && g != topId) continue;                       // dirt or grass only
                var spot = ground + Vector3Int.up;
                if (GetBlockId(spot) != BlockRegistry.Air) continue;              // open (no grass, water, snow...)
                if (IsOpaque(GetBlockId(spot + Vector3Int.up))) continue;         // room for it to stand tall
                if (RopeGrassAround(spot, grass) >= ropeBulbCrowding) continue;
                SetBlock(spot, ropeSproutId != BlockRegistry.Air ? ropeSproutId : grass, false);   // (a sprout, which grows up - below)
                return true;
            }
            return false;
        }

        int RopeGrassAround(Vector3Int spot, ushort grass)
        {
            int n = 0;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0) continue;
                for (int dy = -1; dy <= 1; dy++)
                    if (IsRopeGrassAny(GetBlockId(spot + new Vector3Int(dx, dy, dz)), grass)) { n++; break; }   // (at any stage)
            }
            return n;
        }

        bool IsRopeGrassAny(ushort id, ushort grass) =>
            id != BlockRegistry.Air && (id == grass || id == ropeSproutId || id == ropeYoungId);

        // ------------------------------------------------------------ rope grass growing up
        // (2026-10-26, user: "let's do stages for the rope grass" - three: sprout, young, full - "grows on its own over time")
        // (on the Toll since 2026-11-04 17:44, user: "Lets move food decay and plant groth to the toll": a stage of ropeGrassStageDays tolls turns at its toll - one come up in
        // the grace before midnight waits for the toll after; tree seeds the same, saplingStageDays and youngTreeDays tolls)
        // A bulb's new tufts come up as sprouts; each stage takes a day of the world's time (ropeGrassStageDays): sprout ->
        // young -> the full rope grass (two blocks tall, so only with room above). The meadows the world makes start full.
        // Grown on the host, like the bulbs, for tufts near you (one far off grows on when you come back), kept like any edit.

        [Header("Rope grass growing up")]
        [Tooltip("How long each stage takes, in the world's days (2026-10-26, user: \"let's make each stage take a day\"): a sprout is young a day after it came up, and full a day after that.")]
        [Min(0.01f)] public float ropeGrassStageDays = 1f;
        [Tooltip("Seconds between looks at the growing tufts near you (each grows on once its stage's time is up).")]
        [Min(1f)] public float ropeGrassStageSeconds = 5f;

        ushort ropeSproutId, ropeYoungId;
        // the sprouts and young tufts in each loaded chunk (only chunks that have any)
        readonly Dictionary<Vector3Int, List<Vector3Int>> growingByChunk = new Dictionary<Vector3Int, List<Vector3Int>>();
        readonly List<Vector3Int> growingAwake = new List<Vector3Int>();
        float nextGrowTick;
        // when each sprout or young tuft reached its stage, in the world's days (dayCount + timeOfDay). Kept with the world
        // (WorldSave version 21, KeepRopeStages); a tuft with none kept (an older save) starts its day when its chunk comes in
        readonly Dictionary<Vector3Int, float> stageSince = new Dictionary<Vector3Int, float>();

        /// <summary>When each growing rope grass tuft reached its stage, for keeping the world (WorldSave version 21).</summary>
        public void KeepRopeStages(List<KeyValuePair<Vector3Int, float>> into)
        {
            foreach (var kv in stageSince) into.Add(kv);
        }

        // ------------------------------------------------------------ pulling fiber from rope grass
        // (2026-10-26, user: "instead of breaking rope grass you grab at it and you get the item, and you can do it three times
        // before it breaks"): each pull at a full tuft gives a rope fiber; the third takes the tuft away. Counted here, per cell,
        // and kept with the world (WorldSave version 22). A tuft that changes in any way (broken, grown over) forgets its count.

        [Header("Pulling rope grass")]
        [Tooltip("How many times a full rope grass tuft can be pulled at for fiber - it goes at the last one.")]
        [Range(1, 10)] public int ropeGrassPulls = 3;
        readonly Dictionary<Vector3Int, int> ropePulls = new Dictionary<Vector3Int, int>();

        /// <summary>A full rope grass tuft is pulled at: counts it, and returns true if that was its last (it's to go).</summary>
        public bool PullRopeGrass(Vector3Int cell)
        {
            ropePulls.TryGetValue(cell, out int n);
            n++;
            if (n >= ropeGrassPulls) { ropePulls.Remove(cell); return true; }
            ropePulls[cell] = n;
            return false;
        }

        /// <summary>How often each tuft has been pulled at, for keeping the world.</summary>
        public void KeepRopePulls(List<KeyValuePair<Vector3Int, int>> into)
        {
            foreach (var kv in ropePulls) into.Add(kv);
        }
        float WorldDays => dayCount + timeOfDay;

        bool IsGrowing(ushort id) => id != BlockRegistry.Air && (id == ropeSproutId || id == ropeYoungId || IsSapling(id, out _, out _));

        // ------------------------------------------------------------ tree seeds growing up
        // (2026-10-30, user: "Lets add tree seeds"; chose: planted, it grows into a tree) - a Pine Seed or Birch Seed planted in grass or
        // dirt comes up as a seedling; it's a sapling a day later (saplingStageDays), a young tree two blocks tall the day after (with room
        // above), and two days after that (youngTreeDays) a whole tree, shaped as the world's own (WorldGenerator.GrownTree) - where its
        // trunk has room; its needles only fill air and what's replaceable. Grown with the rope grass (the same list of growing things, the
        // same days kept with the world), near you, on the host.

        [Header("Tree seeds growing up")]
        [Tooltip("How long a seedling takes to become a sapling, and a sapling a young tree, in the world's days.")]
        [Min(0.01f)] public float saplingStageDays = 1f;
        [Tooltip("How long a young tree takes to grow into a whole tree, in the world's days.")]
        [Min(0.01f)] public float youngTreeDays = 2f;

        // the seedling, sapling and young tree of the pine (0 - 2) and the birch pine (3 - 5); Air where that block doesn't exist
        readonly ushort[] saplingIds = new ushort[6];
        readonly List<KeyValuePair<Vector3Int, ushort>> treeCells = new List<KeyValuePair<Vector3Int, ushort>>();

        /// <summary>Is this block a seed growing up - and whose (birch) and how far on (0 seedling, 1 sapling, 2 young tree)?</summary>
        public bool IsSapling(ushort id, out bool birch, out int stage)
        {
            birch = false; stage = 0;
            if (id == BlockRegistry.Air) return false;
            for (int i = 0; i < saplingIds.Length; i++)
                if (saplingIds[i] == id) { birch = i >= 3; stage = i % 3; return true; }
            return false;
        }
        /// <summary>The block of a pine's (or birch pine's) seed at this stage (0 seedling, 1 sapling, 2 young tree); Air if it doesn't exist.</summary>
        public ushort SaplingId(bool birch, int stage) => saplingIds[(birch ? 3 : 0) + Mathf.Clamp(stage, 0, 2)];

        // a young tree grown: the whole tree, if its trunk has room (else it waits, and tries again) - true if it grew
        bool GrowTree(Vector3Int at, bool birch)
        {
            treeCells.Clear();
            generator.GrownTree(at.x, at.y, at.z, birch, (uint)(at.x * 73856093) ^ (uint)(at.z * 19349663) ^ (uint)Mathf.FloorToInt(WorldDays * 7f), treeCells);
            if (treeCells.Count == 0) return false;
            foreach (var kv in treeCells)
            {
                if (kv.Key.x != at.x || kv.Key.z != at.z || !IsLogId(kv.Value)) continue;
                if (kv.Key == at) continue;   // (where it stands now)
                if (!InBounds(kv.Key)) return false;
                ushort there = GetBlockId(kv.Key);
                if (there != BlockRegistry.Air && !(GetBlockType(kv.Key)?.replaceable ?? false) && !IsLeafLike(there)) return false;   // (no room for its trunk)
            }
            foreach (var kv in treeCells)
            {
                if (!InBounds(kv.Key)) continue;
                bool log = IsLogId(kv.Value);
                ushort there = GetBlockId(kv.Key);
                bool free = there == BlockRegistry.Air || (GetBlockType(kv.Key)?.replaceable ?? false) || kv.Key == at;
                if (!free && !(log && IsLeafLike(there))) continue;   // (its needles only into air and grass; its trunk through leaves too)
                SetBlock(kv.Key, kv.Value, false);
            }
            return true;
        }
        bool IsLogId(ushort id) => id != BlockRegistry.Air && (id == generator.logId || id == generator.birchLogId);

        void FindGrowing(Chunk chunk)
        {
            growingByChunk.Remove(chunk.coord);
            if (ropeSproutId == BlockRegistry.Air && ropeYoungId == BlockRegistry.Air && System.Array.TrueForAll(saplingIds, x => x == BlockRegistry.Air)) return;   // (nor seeds - 2026-10-30)
            List<Vector3Int> list = null;
            var d = chunk.data;
            for (int i = 0; i < d.Length; i++)
            {
                if (!IsGrowing(d[i])) continue;
                if (list == null) list = new List<Vector3Int>();
                var at = chunk.Origin + new Vector3Int(i & Chunk.Mask, i >> (Chunk.Shift * 2), (i >> Chunk.Shift) & Chunk.Mask);
                list.Add(at);
                if (!stageSince.ContainsKey(at)) stageSince[at] = WorldDays;
            }
            if (list != null) growingByChunk[chunk.coord] = list;
        }

        void GrowingChanged(Vector3Int cc, Vector3Int cell, ushort was, ushort now)
        {
            if (was != now && ropePulls.Count > 0) ropePulls.Remove(cell);   // (a tuft pulled at that's changed: its count goes)
            bool wasG = IsGrowing(was), nowG = IsGrowing(now);
            if (nowG) stageSince[cell] = WorldDays;   // (a new stage - or a new tuft - starts its day now)
            else if (wasG) stageSince.Remove(cell);
            if (wasG == nowG) return;
            growingByChunk.TryGetValue(cc, out var list);
            if (nowG)
            {
                if (list == null) growingByChunk[cc] = list = new List<Vector3Int>();
                if (!list.Contains(cell)) list.Add(cell);
            }
            else if (list != null)
            {
                list.Remove(cell);
                if (list.Count == 0) growingByChunk.Remove(cc);
            }
        }

        void UpdateRopeGrowing()
        {
            ushort full = generator.ropeGrassId;
            if (growingByChunk.Count == 0 || Time.time < nextGrowTick) return;   // (rope grass or not: seeds grow too - 2026-10-30)
            nextGrowTick = Time.time + ropeGrassStageSeconds;
            var view = ViewerPosition;
            float awake2 = (float)ropeBulbAwakeRadius * ropeBulbAwakeRadius;
            growingAwake.Clear();
            foreach (var list in growingByChunk.Values)
                foreach (var c in list)
                {
                    float dx = c.x + 0.5f - view.x, dz = c.z + 0.5f - view.z;
                    if (dx * dx + dz * dz <= awake2) growingAwake.Add(c);
                }
            foreach (var c in growingAwake)
            {
                ushort id = GetBlockId(c);
                stageSince.TryGetValue(c, out float since);
                // a seed growing up (2026-10-30): seedling -> sapling -> young tree (two blocks tall: room above) -> a whole tree
                if (IsSapling(id, out bool birchSeed, out int seedStage))
                {
                    if (stageSince.ContainsKey(c) && !Forgotten.Player.Toll.Ripe(since, seedStage == 2 ? youngTreeDays : saplingStageDays)) continue;   // (a stage of so many tolls - the Toll, 2026-11-04 17:44, user: "Lets move food decay and plant groth to the toll")
                    bool hadSeed = stageSince.ContainsKey(c);
                    if (seedStage == 0) { ushort next = SaplingId(birchSeed, 1); if (next != BlockRegistry.Air) SetBlock(c, next, false); }
                    else if (seedStage == 1) { ushort next = SaplingId(birchSeed, 2); if (next != BlockRegistry.Air && !IsOpaque(GetBlockId(c + Vector3Int.up)) && GetBlockId(c + Vector3Int.up) == BlockRegistry.Air) SetBlock(c, next, false); }
                    else GrowTree(c, birchSeed);
                    if (hadSeed) CaughtUp(c, id, since, seedStage == 2 ? youngTreeDays : saplingStageDays);
                    continue;
                }
                if (full == BlockRegistry.Air) continue;
                if (stageSince.ContainsKey(c) && !Forgotten.Player.Toll.Ripe(since, ropeGrassStageDays)) continue;   // (its toll hasn't rung yet - the Toll, 2026-11-04)
                bool hadTuft = stageSince.ContainsKey(c);
                if (id == ropeSproutId) SetBlock(c, ropeYoungId != BlockRegistry.Air ? ropeYoungId : full, false);
                else if (id == ropeYoungId && !IsOpaque(GetBlockId(c + Vector3Int.up))) SetBlock(c, full, false);   // (full: two blocks tall - room above)
                if (hadTuft) CaughtUp(c, id, since, ropeGrassStageDays);
            }
        }

        // the Toll's tokens for plants (2026-11-04 20:16, user: "Lets add tokens to plants food and torches" (chose: keep them going while away)): a stage that's turned starts
        // its next from the toll it turned at - not from now - so a plant left alone while you were away (far off, or its chunk not loaded) has
        // its next stages' tolls already counted, and grows on through them, a stage a look, once you're back near it
        void CaughtUp(Vector3Int c, ushort was, float since, float tollsLong)
        {
            if (GetBlockId(c) == was || !stageSince.ContainsKey(c)) return;   // (it didn't turn - or it's grown out of growing: a tree, full rope grass)
            stageSince[c] = Forgotten.Player.Toll.BelongsToAt(since) + Mathf.Max(1, Mathf.RoundToInt(tollsLong));   // (that toll's midnight)
        }

        // ------------------------------------------------------------ falling blocks (sand, gravel)

        [Header("Falling blocks")]
        [Tooltip("How fast falling blocks (sand, gravel) speed up, blocks per second per second.")]
        [Min(1f)] public float fallGravity = 32f;
        [Tooltip("Top speed of a falling block, blocks per second.")]
        [Min(1f)] public float fallMaxSpeed = 40f;

        readonly HashSet<Vector3Int> fallPending = new HashSet<Vector3Int>();
        readonly List<Vector3Int> fallWork = new List<Vector3Int>();

        // A loose block in mid-air: drawn as a stand-alone copy that slides down smoothly,
        // then turned back into a real block where it lands.
        class FallingBlock
        {
            public ushort id;
            public Vector3 center;
            public float speed;          // blocks per second, downwards
            public Vector3Int litCell;   // cell its lighting was taken from
            public GameObject go;
            public Mesh mesh;
            public MeshRenderer renderer;
            public Chunk landedIn;       // set once landed: kept until that chunk has redrawn
            public float landedAt;
        }
        readonly List<FallingBlock> fallingBlocks = new List<FallingBlock>();
        readonly Stack<FallingBlock> fallingPool = new Stack<FallingBlock>();
        MaterialPropertyBlock fallingMpb;

        bool FallsId(ushort id)
        {
            if (id == BlockRegistry.Air) return false;
            var t = registry.Get(id);
            return t != null && t.falls;
        }

        // a falling half block (a slime's corpse) coming down onto another of it: the two make the
        // full block - it settles into the cell below rather than resting half a block above it
        bool HalfJoins(ushort fallingId, Vector3Int cell)
        {
            if (cell.y < WorldFloorY || !chunks.ContainsKey(ChunkOf(cell))) return false;
            var t = registry.Get(fallingId);
            return t != null && t.fullBlock != null && GetBlockType(cell) == t;
        }

        bool FallsThrough(Vector3Int cell)
        {
            if (cell.y < WorldFloorY || !chunks.ContainsKey(ChunkOf(cell))) return false;
            ushort id = GetBlockId(cell);
            return IsReplaceableId(id);
        }

        void UpdateFalling()
        {
            // Loose blocks that lost their support lift out of the world and start falling,
            // together with any loose blocks stacked on top of them.
            if (fallPending.Count > 0)
            {
                fallWork.Clear();
                fallWork.AddRange(fallPending);
                fallPending.Clear();
                fallWork.Sort((a, b) => a.y.CompareTo(b.y)); // lowest first, so stacks fall together
                foreach (var c in fallWork)
                {
                    if (!FallsId(GetBlockId(c))) continue;
                    var under = c + Vector3Int.down;
                    if (!FallsThrough(under) && !HalfJoins(GetBlockId(c), under)) continue;   // (held up - unless it's a half on a half: it settles into it)
                    for (var cell = c; cell.y <= WorldTopY && FallsId(GetBlockId(cell)); cell += Vector3Int.up)
                        StartFalling(cell);
                }
            }

            if (fallingBlocks.Count == 0) return;
            fallingBlocks.Sort((a, b) => a.center.y.CompareTo(b.center.y)); // lowest lands first
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            for (int i = 0; i < fallingBlocks.Count; i++)
            {
                var f = fallingBlocks[i];
                if (f.landedIn != null)
                {
                    // Stay drawn until the chunk shows the real block, so it never blinks out.
                    if (f.landedIn.MeshReady || Time.time - f.landedAt > 2f) { Recycle(f); fallingBlocks.RemoveAt(i--); }
                    continue;
                }

                f.speed = Mathf.Min(f.speed + fallGravity * dt, fallMaxSpeed);
                float bottom = f.center.y - 0.5f - f.speed * dt;
                // Check every cell the bottom passes through this frame, so fast falls can't skip one.
                int fromCell = Mathf.CeilToInt(f.center.y - 0.5f) - 1;
                int toCell = Mathf.FloorToInt(bottom);
                int x = Mathf.FloorToInt(f.center.x), z = Mathf.FloorToInt(f.center.z);
                bool landed = false;
                for (int y = fromCell; y >= toCell; y--)
                {
                    var cy = new Vector3Int(x, y, z);
                    if (HalfJoins(f.id, cy))
                    {
                        // onto another half: it comes down into the top of that cell, and the two are one block
                        if (bottom <= y + 0.5f) { if (!JoinHalves(f, cy)) fallingBlocks.RemoveAt(i--); landed = true; }
                        break;
                    }
                    if (FallsThrough(cy)) continue;
                    if (!Land(f, new Vector3Int(x, y + 1, z))) fallingBlocks.RemoveAt(i--);
                    landed = true;
                    break;
                }
                if (landed) continue;

                f.center.y = bottom + 0.5f;
                f.go.transform.position = f.center;
                var lit = Vector3Int.FloorToInt(f.center);
                if (lit != f.litCell) { f.litCell = lit; f.renderer.sharedMaterials = Chunk.BuildBlockMesh(this, f.id, lit, f.mesh); }
            }
        }

        void StartFalling(Vector3Int cell)
        {
            ushort id = GetBlockId(cell);
            var f = fallingPool.Count > 0 ? fallingPool.Pop() : NewFallingBlock();
            f.id = id;
            f.center = CenterOf(cell);
            f.speed = 0f;
            f.litCell = cell;
            f.landedIn = null;
            f.renderer.sharedMaterials = Chunk.BuildBlockMesh(this, id, cell, f.mesh);
            f.renderer.SetPropertyBlock(fallingMpb);
            f.go.transform.position = f.center;
            f.go.SetActive(true);
            fallingBlocks.Add(f);
            SetBlock(cell, BlockRegistry.Air, false);
        }

        FallingBlock NewFallingBlock()
        {
            if (fallingMpb == null) { fallingMpb = new MaterialPropertyBlock(); fallingMpb.SetFloat("_BreakProxy", 1f); }
            var go = new GameObject("Falling Block");
            go.transform.SetParent(transform, false);
            var f = new FallingBlock { go = go, mesh = new Mesh { name = "Falling Block" } };
            go.AddComponent<MeshFilter>().sharedMesh = f.mesh;
            f.renderer = go.AddComponent<MeshRenderer>();
            return f;
        }

        // A falling half come down on another of it: that cell becomes the full block, and the falling
        // half is drawn sitting on top of the one below till the chunk shows the full block.
        bool JoinHalves(FallingBlock f, Vector3Int cell)
        {
            var type = registry.Get(f.id);
            ushort full = registry.IdOf(type.fullBlock);
            f.center = CenterOf(cell) + Vector3.up * 0.5f;
            f.go.transform.position = f.center;
            SetBlock(cell, full, false);
            if (type != null) PlayClip(type.placeSound, f.center);
            f.landedAt = Time.time;
            if (!chunks.TryGetValue(ChunkOf(cell), out var ch)) { Recycle(f); return false; }
            f.landedIn = ch;
            return true;
        }

        // Returns false if the block was dropped instead (nowhere to put it).
        bool Land(FallingBlock f, Vector3Int cell)
        {
            // Something was put in the way: settle in the first free cell above it.
            while (cell.y <= WorldTopY && !CanReplace(cell)) cell += Vector3Int.up;
            if (cell.y > WorldTopY) { Recycle(f); return false; }

            f.center = CenterOf(cell);
            f.go.transform.position = f.center;
            SetBlock(cell, f.id, false);
            var under = cell + Vector3Int.down; // grass buried under it turns back into dirt
            if (topId != surfaceId && IsOpaque(f.id) && GetBlockId(under) == topId) SetBlock(under, surfaceId, false);
            var type = registry.Get(f.id);
            if (type != null) PlayClip(type.placeSound, f.center);
            f.landedAt = Time.time;
            if (!chunks.TryGetValue(ChunkOf(cell), out var ch)) { Recycle(f); return false; }
            f.landedIn = ch;
            return true;
        }

        void Recycle(FallingBlock f)
        {
            f.go.SetActive(false);
            f.landedIn = null;
            fallingPool.Push(f);
        }

        // ------------------------------------------------------------ flowing liquids (lava, water)

        [Header("Lava flow")]
        [Tooltip("Seconds between each step of lava spreading. Lava is thick and sluggish: it creeps.")]
        [Min(0.05f)] public float lavaFlowSeconds = 2f;
        [Header("Water flow")]
        [Tooltip("Seconds between each step of water spreading.")]
        [Min(0.05f)] public float waterFlowSeconds = 0.35f;
        [Tooltip("Most liquid cells updated per step (keeps big floods from stalling the game).")]
        [Min(16)] public int liquidFlowPerStep = 400;

        /// <summary>One kind of liquid: its source block (ids[0]) and the steps of it flowing
        /// away from a source (ids[n] = n blocks out), found from the blocks' liquidGroup/flowLevel.</summary>
        class Liquid
        {
            public string group;
            public ushort[] ids = new ushort[0];
            public int Max => ids.Length - 1;
            public float stepSeconds, nextStep;
            public readonly HashSet<Vector3Int> pending = new HashSet<Vector3Int>();
            // source blocks that may still slide downhill once the liquid has finished spreading
            public readonly HashSet<Vector3Int> settling = new HashSet<Vector3Int>();
        }

        readonly List<Liquid> liquids = new List<Liquid>();
        Liquid lavaLiquid, waterLiquid;
        readonly List<Vector3Int> liquidWork = new List<Vector3Int>();
        readonly List<Vector3Int> settleWork = new List<Vector3Int>();
        readonly Queue<Vector3Int> settleQueue = new Queue<Vector3Int>();
        readonly HashSet<Vector3Int> settleSeen = new HashSet<Vector3Int>();
        ushort hardenedLavaId; // what lava turns into where water touches it
        ushort obsidianId;     // what still lava (a source) turns into where water touches it (2026-11-12 17:09, user: "Lets make obsidian block")

        void FindLiquids()
        {
            liquids.Clear();
            var groups = new Dictionary<string, SortedDictionary<int, ushort>>();
            foreach (var t in registry.blocks)
            {
                if (t == null || !t.liquid) continue;
                string g = string.IsNullOrEmpty(t.liquidGroup) ? "lava" : t.liquidGroup;
                if (!groups.TryGetValue(g, out var levels)) groups[g] = levels = new SortedDictionary<int, ushort>();
                if (!levels.ContainsKey(t.flowLevel)) levels[t.flowLevel] = registry.IdOf(t);
            }
            foreach (var kv in groups)
            {
                // keep only an unbroken run 0, 1, 2, ...
                var ids = new List<ushort>();
                for (int i = 0; kv.Value.TryGetValue(i, out var id); i++) ids.Add(id);
                if (ids.Count == 0) continue;
                liquids.Add(new Liquid { group = kv.Key, ids = ids.ToArray() });
            }
            lavaLiquid = liquids.Find(l => l.group == "lava");
            waterLiquid = liquids.Find(l => l.group == "water");
            var stone = registry.blocks.Find(b => b != null && b.id == "stone");
            hardenedLavaId = stone != null ? registry.IdOf(stone) : fillId;
            var obsidian = registry.blocks.Find(b => b != null && b.id == "obsidian");
            obsidianId = obsidian != null ? registry.IdOf(obsidian) : hardenedLavaId;
        }

        // Which liquid (if any) and how far from a source (0 = source) this block is.
        Liquid LiquidOf(ushort id, out int level)
        {
            level = -1;
            if (id == BlockRegistry.Air) return null;
            foreach (var l in liquids)
                for (int i = 0; i < l.ids.Length; i++)
                    if (l.ids[i] == id) { level = i; return l; }
            return null;
        }

        int LevelAt(Liquid l, Vector3Int c)
        {
            var other = LiquidOf(GetBlockId(c), out int level);
            return other == l ? level : -1;
        }

        void ScheduleLiquidsAround(Vector3Int c)
        {
            if (liquids.Count == 0) return;
            for (int i = 0; i < 7; i++)
            {
                var n = i == 0 ? c : c + Neighbours[i - 1];
                var l = LiquidOf(GetBlockId(n), out int level);
                if (l == null) continue;
                l.pending.Add(n);
                if (level == 0) l.settling.Add(n); // a source next to a change may now slide downhill
            }
            // liquids beside here may flow into it (it might be newly empty)
            foreach (var l in liquids) l.pending.Add(c);
        }

        static readonly Vector3Int[] Sideways =
            { Vector3Int.left, Vector3Int.right, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
        static readonly Vector3Int[] Neighbours =
            { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        // Can this liquid at this level move into the cell? (Air, or a weaker flow of the same liquid.)
        bool LiquidCanEnter(Liquid l, Vector3Int c, int level)
        {
            if (c.y <= WorldFloorY || c.y > WorldTopY) return false;
            if (!chunks.ContainsKey(ChunkOf(c))) return false; // don't flow into unloaded areas
            ushort id = GetBlockId(c);
            if (IsReplaceableId(id) && !IsLiquidId(id)) return true; // air, or standing grass it washes away
            return LiquidOf(id, out int other) == l && other > level;
        }

        void SetLiquid(Liquid l, Vector3Int c, int level) => SetBlock(c, level < 0 ? BlockRegistry.Air : l.ids[level], false);

        void UpdateLavaFlow() // (all liquids)
        {
            if (lavaLiquid != null) lavaLiquid.stepSeconds = lavaFlowSeconds;
            if (waterLiquid != null) waterLiquid.stepSeconds = waterFlowSeconds;
            foreach (var l in liquids) UpdateLiquid(l);
        }

        void UpdateLiquid(Liquid l)
        {
            if (Time.time < l.nextStep) return;
            if (l.pending.Count == 0)
            {
                // everything has finished spreading: let source blocks slide downhill
                if (l.settling.Count > 0) { l.nextStep = Time.time + l.stepSeconds; SettleSources(l); }
                return;
            }
            l.nextStep = Time.time + l.stepSeconds;

            liquidWork.Clear();
            foreach (var c in l.pending) { liquidWork.Add(c); if (liquidWork.Count >= liquidFlowPerStep) break; }
            foreach (var c in liquidWork) l.pending.Remove(c);

            foreach (var c in liquidWork)
            {
                int level = LevelAt(l, c);
                if (level < 0) continue;

                // Lava touched by water hardens: still lava (a source) into obsidian, flowing lava into stone (2026-11-12 17:09, user: "Lets make
                // obsidian block"; chose "Water meets lava" - all of it into stone till then)
                if (l == lavaLiquid && waterLiquid != null)
                {
                    bool wet = false;
                    foreach (var d in Neighbours) if (LevelAt(waterLiquid, c + d) >= 0) { wet = true; break; }
                    if (wet) { SetBlock(c, level == 0 ? obsidianId : hardenedLavaId, false); continue; }
                }

                // A flow needs something feeding it: the same liquid above it (falling), or a
                // stronger flow (or source) beside it. Otherwise it drains away.
                if (level > 0)
                {
                    int wanted = -1;
                    if (LevelAt(l, c + Vector3Int.up) >= 0) wanted = 1;
                    else
                        foreach (var d in Sideways)
                        {
                            int n = LevelAt(l, c + d);
                            if (n >= 0 && n + 1 <= l.Max && (wanted < 0 || n + 1 < wanted)) wanted = n + 1;
                        }
                    if (wanted != level) { SetLiquid(l, c, wanted); continue; } // changing it schedules the neighbours
                }

                // Falls first; only spreads sideways where it can't go down.
                var below = c + Vector3Int.down;
                if (LiquidCanEnter(l, below, 1)) { SetLiquid(l, below, Mathf.Min(1, l.Max)); continue; }
                if (LiquidOf(GetBlockId(below), out _) != null) continue; // pouring into liquid
                if (level >= l.Max) continue;
                foreach (var d in Sideways)
                    if (LiquidCanEnter(l, c + d, level + 1)) SetLiquid(l, c + d, level + 1);
            }
        }

        // Once a liquid has spread out, its source block moves to the lowest spot it reached.
        // The old spot then drains, and it spreads again from the new one - so it creeps
        // downhill step by step until its source is as low as it can get.
        void SettleSources(Liquid l)
        {
            settleWork.Clear();
            foreach (var c in l.settling) { settleWork.Add(c); if (settleWork.Count >= 64) break; }
            foreach (var c in settleWork) l.settling.Remove(c);

            foreach (var src in settleWork)
            {
                if (LevelAt(l, src) != 0) continue;
                // walk the liquid connected to this source, looking for its lowest flowing cell
                settleQueue.Clear(); settleSeen.Clear();
                settleQueue.Enqueue(src); settleSeen.Add(src);
                Vector3Int best = src; bool found = false;
                while (settleQueue.Count > 0 && settleSeen.Count < 1024)
                {
                    var c = settleQueue.Dequeue();
                    int level = LevelAt(l, c);
                    if (level > 0 && c.y < src.y && (c.y < best.y || (found && c.y == best.y && level < LevelAt(l, best))))
                    { best = c; found = true; }
                    foreach (var d in Neighbours)
                    {
                        var n = c + d;
                        if (settleSeen.Contains(n) || LevelAt(l, n) < 0) continue;
                        settleSeen.Add(n);
                        settleQueue.Enqueue(n);
                    }
                }
                if (!found) continue; // already as low as it gets: settled
                SetBlock(best, l.ids[0], false);           // the source moves down (and keeps settling)...
                SetBlock(src, BlockRegistry.Air, false);   // ...and what it left behind drains away
            }
        }

        // The camera draws far enough to see the far side of the boundary wall (corners too)
        // from wherever you stand inside it, so it always shows rising above the fog.
        void KeepWallInView(Vector3 viewPos)
        {
            var cam = Camera.main;
            if (cam == null || !generator.boundaryWall || CameraUnderwater) return;   // (under water: kept short, UpdateUnderwater)
            var c = generator.wallCenter;
            float fx = Mathf.Abs(viewPos.x - c.x) + generator.wallDistance + 8f;
            float fz = Mathf.Abs(viewPos.z - c.y) + generator.wallDistance + 8f;
            float need = Mathf.Sqrt(fx * fx + fz * fz) + 16f; // to the furthest corner
            if (cam.farClipPlane < need) cam.farClipPlane = need;
        }

        // Nothing past the fog wall's solid outer edge can be seen, except what rises above it.
        // Loaded chunks out there (the always-loaded wall face, and chunks waiting to unload)
        // aren't drawn unless they reach up past the fog, or only into the shadow map when the
        // sun throws their shadow back inside the fog.
        void UpdateVisibility(Vector2 here)
        {
            float seen = LoadRadius;
            float fogTop = fogLevel + fogHeightAbove - 4f; // the fog lid: only things rising above it show past the fog
            Vector3 f = sun != null ? sun.transform.forward : Vector3.down;
            var flat = new Vector2(f.x, f.z);
            float viewY = ViewerPosition.y;
            foreach (var kv in chunks)
            {
                var cc = kv.Key;
                float d = DistanceToChunk(here, cc);
                Chunk.Visibility v;
                // inside the fog, or tall enough to rise above it (the wall over the fog)
                if (d < seen || (cc.y + 1) * Chunk.Size > fogTop) v = Chunk.Visibility.Shown;
                else
                {
                    // Where this chunk's shadow can land: the chunk swept along the sun's direction
                    // for as far as its top could throw a shadow down to below the viewer.
                    float drop = Mathf.Max((cc.y + 1) * Chunk.Size - (viewY - Chunk.Size), 0f);
                    Vector2 reach = f.y < -0.01f ? flat * (drop / -f.y) : flat.normalized * shadowDistance;
                    if (reach.magnitude > shadowDistance) reach = reach.normalized * shadowDistance;
                    float x0 = cc.x * Chunk.Size, z0 = cc.z * Chunk.Size;
                    float minX = Mathf.Min(x0, x0 + reach.x), maxX = Mathf.Max(x0, x0 + reach.x) + Chunk.Size;
                    float minZ = Mathf.Min(z0, z0 + reach.y), maxZ = Mathf.Max(z0, z0 + reach.y) + Chunk.Size;
                    float dx = Mathf.Max(minX - here.x, 0f, here.x - maxX);
                    float dz = Mathf.Max(minZ - here.y, 0f, here.y - maxZ);
                    v = Mathf.Max(dx, dz) < seen ? Chunk.Visibility.ShadowOnly : Chunk.Visibility.Hidden;
                }
                kv.Value.SetVisibility(v);
            }
        }

        // How far a chunk column sits outside a square centred on the point (0 if it overlaps
        // the point). Square, to match the fog wall: max of the x and z gaps.
        static float DistanceToChunk(Vector2 p, Vector3Int cc)
        {
            float x0 = cc.x * Chunk.Size, z0 = cc.z * Chunk.Size;
            float dx = Mathf.Max(x0 - p.x, 0f, p.x - (x0 + Chunk.Size));
            float dz = Mathf.Max(z0 - p.y, 0f, p.y - (z0 + Chunk.Size));
            return Mathf.Max(dx, dz);
        }

        /// <summary>Start counting the loading again (the place being loaded round has moved, e.g.
        /// from the title screen's spot by the wall back to the player).</summary>
        public void RestartLoading()
        {
            IsLoading = true;
            LoadProgress = 0f;
            loadingSince = -1f;
        }

        // The loading screen comes down once every chunk near the start is built (or after 60 s).
        void UpdateLoading(Vector2 here)
        {
            if (loadingSince < 0f) loadingSince = Time.unscaledTime;
            int needed = 0, ready = 0;
            foreach (var cc in wanted)
            {
                if (DistanceToChunk(here, cc) > startLoadRadius) continue;
                needed++;
                if (chunks.TryGetValue(cc, out var c) && c.MeshReady) ready++;
            }
            LoadProgress = needed > 0 ? ready / (float)needed : 1f;
            float waited = Time.unscaledTime - loadingSince;
            if ((ready >= needed && waited > 0.3f) || waited > 60f)
            {
                IsLoading = false;
                LoadProgress = 1f;
            }
        }

        void BuildWantedList(Vector2 here)
        {
            wanted.Clear();
            wantedSet.Clear();
            LayerRange(Mathf.FloorToInt(ViewerPosition.y) >> Chunk.Shift, out loadLo, out loadHi);
            float r = LoadRadius;
            int cx = Mathf.FloorToInt(here.x / Chunk.Size), cz = Mathf.FloorToInt(here.y / Chunk.Size);
            int span = Mathf.CeilToInt(r / Chunk.Size) + 1;
            for (int dx = -span; dx <= span; dx++)
            for (int dz = -span; dz <= span; dz++)
            {
                var column = new Vector3Int(cx + dx, 0, cz + dz);
                if (DistanceToChunk(here, column) > r) continue; // behind the fog
                if (ColumnOutsideWorld(column)) continue;          // past the edge of the world
                for (int y = loadLo; y <= loadHi; y++)                // (only the layers round your height)
                {
                    var cc = new Vector3Int(column.x, y, column.z);
                    if (wantedSet.Add(cc)) wanted.Add(cc);
                }
            }
            foreach (var cc in pinned)
                if (wantedSet.Add(cc)) wanted.Add(cc);

            // Nearest first; layers near your own height before ones far above or below.
            int viewY = Mathf.FloorToInt(ViewerPosition.y) >> Chunk.Shift;
            wanted.Sort((a, b) =>
            {
                float da = DistanceToChunk(here, a), db = DistanceToChunk(here, b);
                if (da != db) return da.CompareTo(db);
                return Mathf.Abs(a.y - viewY).CompareTo(Mathf.Abs(b.y - viewY));
            });
        }

        // A chunk column lying entirely past the world's edge never needs to exist.
        bool ColumnOutsideWorld(Vector3Int cc)
        {
            int x0 = cc.x * Chunk.Size, z0 = cc.z * Chunk.Size, x1 = x0 + Chunk.Size - 1, z1 = z0 + Chunk.Size - 1;
            // the column is outside if even its corner nearest the centre is outside
            var c = generator.wallCenter;
            int nx = Mathf.Clamp(c.x, x0, x1), nz = Mathf.Clamp(c.y, z0, z1);
            return generator.OutsideWorld(nx, nz);
        }

        void UnloadBehindFog(Vector2 here)
        {
            float limit = LoadRadius + 8f; // a little slack so chunks don't flicker at the edge
            toUnload.Clear();
            foreach (var kv in chunks)
                if ((DistanceToChunk(here, kv.Key) > limit || kv.Key.y < loadLo - 1 || kv.Key.y > loadHi + 1) && !pinned.Contains(kv.Key))
                    toUnload.Add(kv.Key);   // (behind the fog, or well above or below the layers round you)

            foreach (var cc in toUnload)
            {
                var c = chunks[cc];
                if (c.edited) stored[cc] = c.data;
                c.Destroy(true);   // (fades out first if it's still being seen - 2026-10-26)
                chunks.Remove(cc);
                bulbsByChunk.Remove(cc);
                growingByChunk.Remove(cc);
                ColumnChanged(cc);
            }
        }

        // ------------------------------------------------------------ background generation
        // Generating a chunk (terrain, wall, tunnels, the Hollow, trees) only reads the
        // generator's settings and writes the chunk's own block array, so it runs on worker
        // threads, one chunk each. Meshing and everything that touches Unity stays here.

        [Header("Cores")]
        [Tooltip("How many background threads build new chunks (0 = every core but one).")]
        [Min(0)] public int generationThreads = 0;

        struct Generated { public Vector3Int cc; public Chunk chunk; public System.Exception error; public bool surveyed; public Forgotten.TheGreatGame.ChunkSurvey survey; }
        readonly System.Collections.Concurrent.ConcurrentQueue<Generated> generatedQueue = new System.Collections.Concurrent.ConcurrentQueue<Generated>();
        readonly HashSet<Vector3Int> generating = new HashSet<Vector3Int>();
        volatile bool generationStopped;

        // (2026-10-27 22:55: the hitch log showed BlockWorld.Update itself taking only 0-6 ms in frames of 40-140 ms, while up to
        //  7 chunks were generating and 30 meshing at once - the background work had every core, and the game's own thread
        //  and the renderer were left waiting for one. Now generating and meshing together are held to about half the
        //  logical cores less one (most 12; was every core but one each, twice over), and run at below-normal priority.)
        int GenerationWorkers => generationThreads > 0 ? generationThreads : Mathf.Clamp(SystemInfo.processorCount / 2 - 1, 1, 12);

        static void BackgroundPriority(bool low)
        {
            try { System.Threading.Thread.CurrentThread.Priority = low ? System.Threading.ThreadPriority.BelowNormal : System.Threading.ThreadPriority.Normal; }
            catch { }
        }

        void StartGenerating(Vector3Int cc)
        {
            generating.Add(cc);
            var gen = generator;
            ushort t = topId, s = surfaceId, f = fillId;
            int floorY = WorldFloorY;
            var queue = generatedQueue;
            var kinds = SurveyKinds;
            bool survey = !surveys.ContainsKey(cc);   // (rated already - in a kept world: not again)
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                if (generationStopped) return;
                BackgroundPriority(true);
                var result = new Generated { cc = cc };
                try
                {
                    var chunk = new Chunk(cc, new ushort[Chunk.Volume]);
                    if (s != 0) gen.Fill(chunk, t, s, f, floorY);
                    result.chunk = chunk;
                    // (the Great Game's survey of it, as made)
                    if (survey)
                    {
                        result.survey = Forgotten.TheGreatGame.ChunkSurveyor.Judge(chunk.data, kinds, gen, cc, t, s, f);
                        result.surveyed = true;
                    }
                }
                catch (System.Exception e) { result.error = e; }
                BackgroundPriority(false);
                queue.Enqueue(result);
            });
        }

        // Take in the chunks the workers have finished.
        void CollectGenerated()
        {
            while (generatedQueue.TryDequeue(out var g))
            {
                generating.Remove(g.cc);
                if (g.surveyed && !surveys.ContainsKey(g.cc)) surveys[g.cc] = g.survey;   // (kept even if the chunk itself isn't wanted now)
                if (g.error != null)
                {
                    Debug.LogException(g.error);
                    if (!chunks.ContainsKey(g.cc) && wantedSet.Contains(g.cc)) LoadChunk(g.cc); // try again here, where the error shows
                    continue;
                }
                // already made here meanwhile (an edit reached into it), or no longer wanted
                if (chunks.ContainsKey(g.cc) || stored.ContainsKey(g.cc) || !wantedSet.Contains(g.cc)) continue;
                ApplyOverlay(g.chunk);   // (any kept or sent changes for it)
                chunks[g.cc] = g.chunk;
                ColumnGained(g.chunk);
                FindBulbs(g.chunk);
            }
        }

        // Are the chunks around this one in (or not going to be)? Only then is it meshed.
        bool NeighboursReady(Vector3Int cc)
        {
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0 && dz == 0) continue;
                var n = new Vector3Int(cc.x + dx, cc.y + dy, cc.z + dz);
                if (chunks.ContainsKey(n)) continue;
                if (generating.Contains(n) || wantedSet.Contains(n)) return false; // on its way
            }
            return true;
        }

        // ------------------------------------------------------------ column heights
        // The highest sky-blocking block in every column, worked out once per 32x32 column of
        // chunks and kept up to date as blocks change, instead of being searched for again
        // every time a chunk is meshed. Dropped (and worked out again when next needed) when
        // a chunk in that column loads or unloads.

        readonly Dictionary<Vector2Int, int[]> columnTops = new Dictionary<Vector2Int, int[]>();

        int[] ColumnTops(int ccx, int ccz)
        {
            var key = new Vector2Int(ccx, ccz);
            if (columnTops.TryGetValue(key, out var t)) return t;
            if (columnTops.Count > 4096) columnTops.Clear(); // (only ever this big after a long trip)
            t = new int[Chunk.Size * Chunk.Size];
            int x0 = ccx * Chunk.Size, z0 = ccz * Chunk.Size;
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
                t[x + z * Chunk.Size] = HighestOpaque(x0 + x, z0 + z);
            columnTops[key] = t;
            return t;
        }

        /// <summary>Height of the highest sky-blocking block in this column (from the height map).</summary>
        public int ColumnTop(int x, int z) => ColumnTops(x >> Chunk.Shift, z >> Chunk.Shift)[(x & Chunk.Mask) + (z & Chunk.Mask) * Chunk.Size];

        void SetColumnTop(int x, int z, int top)
        {
            if (columnTops.TryGetValue(new Vector2Int(x >> Chunk.Shift, z >> Chunk.Shift), out var t))
                t[(x & Chunk.Mask) + (z & Chunk.Mask) * Chunk.Size] = top;
        }

        // A chunk left: its column is worked out again when next needed (it's usually far away by then).
        void ColumnChanged(Vector3Int cc) => columnTops.Remove(new Vector2Int(cc.x, cc.z));

        // A chunk arrived: only columns whose top lies at or below this chunk's top can change,
        // and this chunk's own blocks settle them (or, rarely, a search further down).
        void ColumnGained(Chunk chunk)
        {
            var cc = chunk.coord;
            if (!columnTops.TryGetValue(new Vector2Int(cc.x, cc.z), out var t)) return;
            var opaque = BlockInfo.opaque;
            int lo = cc.y * Chunk.Size, hi = lo + Chunk.Mask;
            var data = chunk.data;
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                int i = x + z * Chunk.Size, top = t[i];
                if (top > hi) continue; // something higher up decides it
                int found = int.MinValue;
                for (int y = Chunk.Mask; y >= 0; y--)
                {
                    ushort id = data[Chunk.Index(x, y, z)];
                    if (id != BlockRegistry.Air && (id >= opaque.Length || opaque[id])) { found = lo + y; break; }
                }
                if (found != int.MinValue) t[i] = found;
                else if (top >= lo) t[i] = HighestOpaque(cc.x * Chunk.Size + x, cc.z * Chunk.Size + z); // its guess was in here, but it's open
            }
        }

        // ------------------------------------------------------------ background meshing
        // A chunk's mesh is built from a copy of it and its surroundings (MeshInput), on a worker
        // thread, then uploaded here. Edits made by the player still rebuild at once, right here.

        BlockInfoTable blockInfo;
        /// <summary>Block properties as plain arrays, for the mesher (rebuilt if blocks are added).</summary>
        public BlockInfoTable BlockInfo
        {
            get
            {
                if (blockInfo == null || blockInfo.count != registry.blocks.Count + 1) blockInfo = BlockInfoTable.Build(this);
                return blockInfo;
            }
        }

        readonly System.Collections.Concurrent.ConcurrentQueue<MeshOutput> meshQueue = new System.Collections.Concurrent.ConcurrentQueue<MeshOutput>();
        static readonly System.Collections.Concurrent.ConcurrentBag<MeshInput> InputPool = new System.Collections.Concurrent.ConcurrentBag<MeshInput>();
        static readonly System.Collections.Concurrent.ConcurrentBag<MeshOutput> OutputPool = new System.Collections.Concurrent.ConcurrentBag<MeshOutput>();
        static readonly System.Collections.Concurrent.ConcurrentBag<ChunkMesher> MesherPool = new System.Collections.Concurrent.ConcurrentBag<ChunkMesher>();
        int meshJobs;

        /// <summary>Copies everything a chunk's mesh depends on into the input (main thread).</summary>
        public void PrepareMeshInput(Chunk chunk, MeshInput input)
        {
            var coord = chunk.coord;
            input.chunk = chunk;
            input.coord = coord;
            input.serial = ++chunk.meshSerial;
            input.info = BlockInfo;
            input.generator = generator;
            input.top = topId; input.surface = surfaceId; input.fill = fillId;
            input.floorY = WorldFloorY;
            input.missing.Clear();

            // the chunk and the edges of the 26 around it
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var n = new Vector3Int(coord.x + dx, coord.y + dy, coord.z + dz);
                ushort[] data = dx == 0 && dy == 0 && dz == 0 ? chunk.data
                              : chunks.TryGetValue(n, out var c) ? c.data
                              : stored.TryGetValue(n, out var st) ? st : null;
                if (data == null)
                {
                    if (n.y > MaxChunkY) data = AirChunk;          // above the world: air
                    else if (n.y < MinChunkY) data = FillChunk;    // below it: solid rock
                }
                if (data == null) input.missing.Add(n);           // the mesher generates it
                else input.CopyNeighbour(data, dx, dy, dz);
            }

            // column heights for the chunk and its border
            const int B = MeshInput.B, P = MeshInput.P;
            for (int cz = -1; cz <= 1; cz++)
            for (int cx = -1; cx <= 1; cx++)
            {
                var tops = ColumnTops(coord.x + cx, coord.z + cz);
                // the part of this column of chunks that lies in the border: local x/z from..to
                int x0 = cx < 0 ? Chunk.Size - B : 0, x1 = cx > 0 ? B : Chunk.Size;
                int z0 = cz < 0 ? Chunk.Size - B : 0, z1 = cz > 0 ? B : Chunk.Size;
                for (int z = z0; z < z1; z++)
                for (int x = x0; x < x1; x++)
                {
                    int hx = cx * Chunk.Size + x, hz = cz * Chunk.Size + z;  // relative to the chunk's corner
                    input.heights[(hx + B) + (hz + B) * P] = tops[x + z * Chunk.Size];
                }
            }
        }

        static readonly ushort[] AirChunk = new ushort[Chunk.Volume];
        ushort[] fillChunk;
        ushort[] FillChunk
        {
            get
            {
                if (fillChunk == null || fillChunk[0] != fillId)
                {
                    fillChunk = new ushort[Chunk.Volume];
                    for (int i = 0; i < fillChunk.Length; i++) fillChunk[i] = fillId;
                }
                return fillChunk;
            }
        }

        void StartMeshing(Chunk chunk)
        {
            if (!InputPool.TryTake(out var input)) input = new MeshInput();
            PrepareMeshInput(chunk, input);
            chunk.meshDirty = false;
            chunk.meshing = true;
            meshJobs++;
            var queue = meshQueue;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                BackgroundPriority(true);
                if (!MesherPool.TryTake(out var mesher)) mesher = new ChunkMesher();
                if (!OutputPool.TryTake(out var output)) output = new MeshOutput();
                try { mesher.Build(input, output); }
                catch (System.Exception e)
                {
                    output.chunk = input.chunk; output.coord = input.coord; output.serial = input.serial;
                    output.error = e;
                }
                MesherPool.Add(mesher);
                InputPool.Add(input);
                BackgroundPriority(false);
                queue.Enqueue(output);
            });
        }

        // Upload the meshes the workers have finished, while there's time this frame.
        void CollectMeshes(float budgetMs)
        {
            while (streamTimer.Elapsed.TotalMilliseconds < budgetMs && meshQueue.TryDequeue(out var m))
            {
                meshJobs--;
                var c = m.chunk;
                c.meshing = false;
                // only if the chunk is still here, and hasn't been rebuilt (by an edit) since
                bool current = chunks.TryGetValue(m.coord, out var now) && now == c && m.serial == c.meshSerial;
                if (m.error != null)
                {
                    Debug.LogException(m.error);
                    if (current) { try { c.Rebuild(this); } catch (System.Exception e) { Debug.LogException(e); } }
                }
                else if (current)
                {
                    double before = streamTimer.Elapsed.TotalMilliseconds;
                    c.ApplyMesh(this, m);
                    double took = streamTimer.Elapsed.TotalMilliseconds - before;
                    hitchMeshes++; if (took > hitchMeshMax) hitchMeshMax = took;
                }
                m.chunk = null;
                OutputPool.Add(m);
            }
        }

        Chunk LoadChunk(Vector3Int cc)
        {
            Chunk chunk;
            if (stored.TryGetValue(cc, out var data))
            {
                chunk = new Chunk(cc, data) { edited = true };
                stored.Remove(cc);
                if (!surveys.ContainsKey(cc)) surveys[cc] = Forgotten.TheGreatGame.ChunkSurveyor.Judge(chunk.data, SurveyKinds, generator, cc, topId, surfaceId, fillId);   // (kept changed, from a kept world: surveyed as it is)
            }
            else
            {
                chunk = new Chunk(cc, new ushort[Chunk.Volume]);
                if (surfaceId != 0) generator.Fill(chunk, topId, surfaceId, fillId, WorldFloorY);
                if (!surveys.ContainsKey(cc)) surveys[cc] = Forgotten.TheGreatGame.ChunkSurveyor.Judge(chunk.data, SurveyKinds, generator, cc, topId, surfaceId, fillId);   // (the Great Game's survey of it, as made)
                ApplyOverlay(chunk);
            }
            chunks[cc] = chunk;
            ColumnGained(chunk);
            FindBulbs(chunk);
            return chunk;
        }

        static void PlayClip(AudioClip clip, Vector3 pos)
        {
            if (clip != null) AudioSource.PlayClipAtPoint(clip, pos);
        }
    }
}
