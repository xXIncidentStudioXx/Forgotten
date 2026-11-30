using UnityEngine;

namespace Forgotten.UI
{
    /// <summary>
    /// The game's mouse pointer: a sign in the Forgotten script, like the writing on the walls -
    /// thin pale strokes, here a wedge pointing up and to the left with a mark inside it and a
    /// line of dots beneath, as if it were one more letter of the script. Each stroke pixel is
    /// drawn three wide with a dark edge round the whole sign, so it shows on light and dark alike.
    /// Built here and set once when the game starts; it shows wherever the mouse is free (the
    /// title screen, the pause).
    /// </summary>
    public static class GameCursor
    {
        // The sign, on the script's own 7 x 9 grid (# = stroke). Its top-left corner is the point.
        static readonly string[] Sign =
        {
            "#......",
            "##.....",
            "#.#....",
            "#..#...",
            "#.#.#..",
            "#....#.",
            "####...",
            "...#...",
            ".#.#.#.",
        };

        const int Scale = 3, Size = 32;   // (32 x 32: the size cursors are drawn at without being resized)
        static readonly Color32 Stroke = new Color32(222, 212, 190, 255);   // the pale of the wall writing
        static readonly Color32 Edge = new Color32(16, 12, 10, 255);
        static Texture2D texture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            if (texture == null) texture = Build();
            Cursor.SetCursor(texture, new Vector2(1f, 1f), CursorMode.Auto);   // (the point: inside the dark edge)
        }

        static Texture2D Build()
        {
            // the strokes, scaled up, one pixel in from the corner (room for the edge)
            var on = new bool[Size, Size];   // [x, y], y downwards
            for (int y = 0; y < Sign.Length; y++)
            for (int x = 0; x < Sign[y].Length; x++)
            {
                if (Sign[y][x] != '#') continue;
                for (int dy = 0; dy < Scale; dy++)
                for (int dx = 0; dx < Scale; dx++)
                {
                    int px = 1 + x * Scale + dx, py = 1 + y * Scale + dy;
                    if (px < Size && py < Size) on[px, py] = true;
                }
            }
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "Game Cursor",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Color32 c = new Color32(0, 0, 0, 0);
                if (on[x, y]) c = Stroke;
                else
                {
                    // the dark edge: any pixel touching a stroke
                    for (int oy = -1; oy <= 1 && c.a == 0; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int nx = x + ox, ny = y + oy;
                        if (nx >= 0 && ny >= 0 && nx < Size && ny < Size && on[nx, ny]) { c = Edge; break; }
                    }
                }
                pixels[(Size - 1 - y) * Size + x] = c;   // (texture rows run upwards)
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);   // (kept readable: the cursor needs to read it)
            return tex;
        }
    }
}
