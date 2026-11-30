using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Crude Medium Sticks (2026-10-26 21:30, user: "let's cut those new sticks in half with an axe to make 2 medium crude
    /// sticks"): a crude large stick cut across its middle - 7 sixteenths long, 2 by 2 across - drawn as the large one is
    /// (end grain on its ends, the cut one too, split wood on its four long faces), each wood its own, in the cut logs' sheets.
    /// Pictures baked from the same box and sheets (Claude's mstick/ folder, cstick's render.py).
    /// </summary>
    public static class CrudeMediumStickModel
    {
        static readonly float[] Boxes =
        {
            -8f, -8f, -1f, 0f, -6f, 1f,    // (16 long since 21:32 - user: "let's make them match the regular stick in model length":
            0f, -8f, -1f, 8f, -6f, 1f      //  the Medium Stick shows a block long dropped; was 7. Two boxes, so the grain stays on the sheet)
        };
        const float Inset = 0.01f;
        static Mesh mesh;
        static Texture2D plankIcon, birchIcon, plankTall, birchTall;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { mesh = null; plankIcon = birchIcon = plankTall = birchTall = null; }

        // a corner's place on the sheet (texels): the ends end grain; the flat faces split wood (top from v 2, bottom from v 16);
        // the -z edge split wood (from v 28); the +z edge bark, its streaks along the board
        // a corner's place on the sheet (texels): the ends end grain; the long faces split wood, the flat ones as the plank's (top
        // from v 2, bottom from v 16), the edges as its split edge (from v 28) - u from the box's own start, each box a little further
        // along the sheet, so the stick (longer than the sheet's 14) stays on it
        static Vector2 UV(int ax, int s, Vector3 p, Vector3 lo, int box)
        {
            if (ax == 0) return new Vector2(36f + (p.z + 3f) * 2f, 42f + (p.y + 8f) * 2f);
            if (ax == 1) return new Vector2(2f + box * 4f + (p.x - lo.x) * 2f, (s == 0 ? 16f : 2f) + (p.z + 3f) * 2f);
            return new Vector2(2f + box * 4f + (p.x - lo.x) * 2f, 28f + (p.y + 8f) * 2f);
        }

        /// <summary>The mesh (shared by both woods: the sheet decides which).</summary>
        public static Mesh Build()
        {
            if (mesh != null) return mesh;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i + 5 < Boxes.Length; i += 6)
            {
                var lo = new Vector3(Boxes[i], Boxes[i + 1], Boxes[i + 2]);
                var hi = new Vector3(Boxes[i + 3], Boxes[i + 4], Boxes[i + 5]);
                for (int ax = 0; ax < 3; ax++)
                    for (int s = 0; s < 2; s++)
                    {
                        var nrm = Vector3.zero; nrm[ax] = s == 1 ? 1f : -1f;
                        int a1 = ax == 0 ? 1 : 0, a2 = ax == 2 ? 1 : 2;
                        int b = v.Count;
                        var fuv = new Vector2[4];
                        for (int k = 0; k < 4; k++)
                        {
                            var p = Vector3.zero;
                            p[ax] = s == 1 ? hi[ax] : lo[ax];
                            p[a1] = (k == 1 || k == 2) ? hi[a1] : lo[a1];
                            p[a2] = (k >= 2) ? hi[a2] : lo[a2];
                            fuv[k] = UV(ax, s, p, lo, i / 6);
                            v.Add(p / 16f); n.Add(nrm);
                        }
                        var mid = (fuv[0] + fuv[1] + fuv[2] + fuv[3]) * 0.25f;
                        for (int k = 0; k < 4; k++)
                        {
                            var q = fuv[k];
                            q.x += Mathf.Sign(mid.x - q.x) * Inset; q.y += Mathf.Sign(mid.y - q.y) * Inset;
                            uv.Add(q / 64f);
                        }
                        bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), nrm) < 0f;
                        if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                        else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                    }
            }
            var col = new Color[v.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (black: no fire glow)
            mesh = new Mesh { name = "Crude Medium Stick Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Its sheet: the cut logs' (the log's or the birch pine log's).</summary>
        public static Texture2D Texture(bool birch) => CutLogModel.Texture(birch);
        /// <summary>Its one-slot picture (64 x 64), from the bark side.</summary>
        public static Texture2D Icon(bool birch) => birch ? (birchIcon != null ? birchIcon : (birchIcon = Load("Crude Birch Medium Stick Icon", BirchIconPng))) : (plankIcon != null ? plankIcon : (plankIcon = Load("Crude Medium Stick Icon", PlankIconPng)));
        /// <summary>Its picture over its two slots in the pack (one across, two down): stood on end (64 x 128).</summary>
        public static Texture2D TallIcon(bool birch) => birch ? (birchTall != null ? birchTall : (birchTall = Load("Crude Birch Medium Stick Tall Icon", BirchTallPng))) : (plankTall != null ? plankTall : (plankTall = Load("Crude Medium Stick Tall Icon", PlankTallPng)));

        static Texture2D Load(string name, string png) => ModelKit.LoadPng(name, png);

        // (stick2/render.py 64 64 icon_*.png <sheet> y:200; 64 128 tall_*.png <sheet> z:90 y:140 cam:-0.9,0.9,-2)
        const string PlankIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAD+ElEQVR42u2Yu48cRRDGv3ns7M3adxJINvgCMELGPtuyZJEYAwJi84wR/B9IEPCnkJAZbDlFBICcG4lHQkCAhNFx3O7t7jz6UQTT1dc9O2cDxuZs6pfN7Gx3V9X3VfcMIAiCIAiCIAiCIAiCIAiCIPx/SB71AN95+SwRUXTv2jc/JI9cAt5+aYsAIEtTAICxtgsw6UI8/8wTAIDUXX/8yZcJAOQPW6BXLp0mABjl6eDvW08fAwDs2hYAcKI8AgCoWw2lDXpiOLwJ+Oj917pAsy7QqtUAgG9/+hUAcPHUZvS8Nl3FiQhVozDJMgDAbFFHSgCAedUcnh7w+gtnKM+SKCilTbTofhKOlkUUNFM1yv9/e7rEWhHXN8/2VfPHvManX9xK8gft0dCnjTKRPw9iXndyLvLM/U/7cX7ZnsFacteJlzszXTRwt+EeQ5om988CH7z7CoVSDb168dRmJFUAaJVBqwyKUYZlrZD0NDke5SiLEX6+vRtVMQuCSNME82Xj5sugXQOcLpporNYpixN5Twn48L1X6U4yvXz+qUGZskRZ5sUod/e657anyyhBWRY3uyaobtjtQ+pGR8lXhlaeKcf5X0vAlUuniYMc8ioRIUkSKGMxylKURY6q1ZhXrV8AS54rqLTBvGq9VEdBRcJqWSKYmhPRzZ0GbWvRqEgJXbB2xfc8/bpLNoFWFfDG5TPEeyT/bNxgZ93WUoxWF6qNxdgN3PcqANzemfvx+l5lqarauGrS4DyN0lhz7ao18bMMNzylDY6scZM00TO/7S5cc+1tg+dOHqeusie8ZHkC9lzTahhLsJagtI0GaZTGzl7lPd33alWrSKpDFQ/tYmk/UdwoGQ6Oi8VBhumYuX7Ac6bJ6mZ34+aP8UHo+ec2I4+x9zggvv59towGCr06WzReqmbA+yxRlikrYlysOnFjMobSxidraL/eXdSwLkhOQNkb63pw7D3wXeDCs0+SUgZvvrjlB5xXbSRrljkA7C0bL1OuljGxVzlxpif7EGsJ65PxShBsIaUNKFhLWM19W9mV8/3fIQeA9XKMHbXE1J2aWDozt40QEZpWRwcJ9PoES3XtgKNFWeR+0bwDsJz70s2Dpml7Z9erX333rx7e/Gof35j4BejeScwfHgLfhT5ljpaFlyorpu/VoYD7b2v3I9A7JsAS+YUaY32luCkVAy8eG5NxVM2hxra3bCKpDvn0swcU6F2/B5w7eZz4SMrV5YWyErhS1PPpolYrUu179b8O9K4WeGy99J1+nA6vdc81I0sU+TTk86+/f6i+MeTDLx8qaobZwD569ZBW9J4+ib018FXl+j/cXgRBEARBEARBEARBEARBEATh8PEnr/8RKF0qSnMAAAAASUVORK5CYII=";
        const string BirchIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAEVUlEQVR42u2Yy28bVRTGv3nY43f8ipMmfURVN+xZsu2aRal4bFBBAiREywIWSKgSSyQKArEqCIkNoqJCAgkhlvwBrLpppRLhBL/jBrexPR7bc1nMPTdzx0OKoLRJOb9NYo9z557vfN+5EwMMwzAMwzAMwzAMwzAMwzDM/wfjcS/w7VefF74QWrEfXP3aeOwEeOuV5wQAWKYJAJjO5wi/Xl0uAwBsywIAXHrvEwMA7KNW6MUL5wQAJBOJ2Ou1agkA4E1nAIBiIQcAGI1d1KolCF9onz+0Anx0+Q0BAAk76Nhw7AIAGu0eAODk2kpgYelhKhgACrkskkm9tFw2rX5vdncOzwy49NIzwraDzZ6SRU1nQTGmtG9UhEIuq9layIzTddf18Gu9gWwmJa8H9wqLsrnVwtWvvjfsh53RcC5dzwMAHJOF/BXUveVyMRDGMtW1Gzc3Mff9YF35/mjkquv1RkcJSUIZhvHfReD9d14TYauGs3pqfUWzKll3OpsjYVsoLuW0zQFA2nEAAL/cuCW7mJDDbF8EyzSx3eoCAFJOUjloZ3egrUUCOk7i3wtw5d3XxUE2feLMRmBnWXC4rlq1BNcNup9OBwX6sou3f2tor225LtHduaN1cTqbL+ytvFTQLD+f+9pPACjmc39PgIsXzgm6WVxWfd+HaZqqi9l0CsOxi7t7Q5w+uaYdPeGstnp9ZVXHSS5YtL87gC8EZrJAEiLsj3w2oxxB+EJokz7lJOHL17lMWruPJsCbL58XpmFqi83mMzlsKlqXo8cO2XRvNNKsBgA3b9fVEIpm9Y97e8GmB0J2KCjWiRRVKRaQlZsne3veVPtMPpdR79NnJ3LGELc2t+JnwNmnnhQAsHF8Vd1gJjdDGXYnHlZrFWXN8CLjyQSbW001gaNZbff6mlVTsuNRVqplTSDLMjEeT3R7FwvaIJ1Mpwtd/V3OA6oh2lgA+PTLb/UHodMnAruWlvJBtxPBJbITTV7KKAkQzup2s7tg1ehQW10ugx5NaW06roah6V2rlOB6nupmHPVGW7mK6s/JtYiPv7h+4FFvA8CJtRV899MPePH8s0q17Wag4uBuYNNUylF/1Gj3lE2pmFlkGFVlDMiq0ayqyVwpqnuS6BQpotXpq99N01joeFDoN//omcYO54qOEipmq9mRXRbaBqMdBaCsGs2qejrLZ9WmSZRod+noTMhhaxiGNrmj/8g8CFRFpdJx1Bsd7egitekMJwGGI1flVOt6ZX/45a1MbFYBYOwGYu0O7gXdjNnYgy70QAHcyUTrKHWKhIgbWrVKSXuai8tqo91Ta819PzanVz67ZhyK7wNeePqsOLOxruWrkM9qXdwfOELl1PU8dHd2F6wazeqjLvS+EfA8D2k56OyY8x4AWt2+Oq/DOQ3z4efXjtR3DLFPgp3eHW2QWZb1yDL60AS4/uPPxvqxmog+8d3vHGUYhmEYhmEYhmEYhmEYhmGYo8OfnrXjCwQQb1YAAAAASUVORK5CYII=";
        const string PlankTallPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAACACAYAAAC7gW9qAAAFkklEQVR42u1d3YrkRBQ+51SS7pmR2fFn1wtBvBL3TvRCxBdQLxR8AvEBfCdfQBFE0CtBQcQLFy90FVFQ1MFdZ92dpWc6SVV50SRdqfx0Mr1VlarkQCA9dA91Ts7/+VIFMNNMVunNV56XY1oPumT++slRef/BZ99h0AJ467WbFeYXMYPDRVx+/vvsvPabz7/9BYMQwHtvvCwBAO4+WJXMq3R8uCjv/7hzHwAADhThAAB8/NWPRtYa2WC8oKeOD+H2nQcA67z8280bx5XfXDta1v7PxToztkZjAnj39ZekkFv+C3V/8Zkn4NafZxtmCeGvu1vVR+UZHx0k8HCVAgAAY+ifAM7OL8p7IQQ8e+Ok/PzC9ePa9081H2DyqVszAZV+/+e/8j6ONj7g8ccO4BzF5ok/uY0IF/dWld/mXBhbF7mMwfceXsA1ZJXr39P7le+oZhScAHaRaeaNmsA+bouoeC7CuACcaAAiltfRshrvGVGDMNF/J9hFuhB0EyD0UABcCPCBrGiArtYIAEPcmwQZnglg6fCwU3NiRkajwajDYMzIXxNgyuKFGO7MCCGsVLji1Tu4Y0Q15ptCYzBhMMvFjqQIwWRCaEy0DBHYHvFbyG5N8UYDGCJknA9mPqg8oG7nqPQGN0tYZ5sukdT0Pc142D5AF4TOfBDF0DIZjZzdaYAqhOLJJlp3uI36fs87E0gzDnqg0NNeRJxuR8g080Y1IFUSnCSiK9UAawtCdq4Bq8tq+ztqKIBMVoOjcM+6EJryBe8EIPd8ahkX4YTBJmfWJSCdeW5QGJFrD892ND3SnEMSsWmGwTTn/pqAmr0RYdkVmmwq3Le2bxIUM9gbHLUJtFWJXgggewT2a5p54yZQCEHHBPER+QPnHaEixnfZOYYmgCZqSnYKZAgjD/sB0Z6em1majEQue/9xS5lsi3nnJpDlotYv1POFGSPkqwaog9DLNB/cIbbRDnOiAaowALYDkW2ZXGfeZN4wijCoC6FNk/wajjLaq4jJuTDOvJ3hKCOIBzqznItphEEVN1zUDrb7BqMKg7HB1pd9nKCixjkXe6fG3puAatdd8/4mTGCww1EAO41PJz6Ay3E2Qa1qQCEEzjVhxDvMxaJW0BjQoCoidNnQB8xDnAz1gcWaBEkb1wBCLK+r0MISrihyMRQpPrdlfTrzJrNDpz6ACCuvzyBibTKcGM4OR90RSiykxlbeGlOxAH06PTYHJ9ajgJSy0vVlRJW3RJqAEyL0jlBbbVAAKk1ihUc/HQ7CBPROcJrxQRVekNVgod4zVHaGyrbXBuup9QSLqbJeGAUNlW2DydqaFJPJhGcfuGzGhd9YYVUQujPbJZgs9MGIKpBifNaGB05zDskUMEJNc8QZKhs6VLavUIKFyvYRirdQWfAAJ2zUBFSssAqV5SPzBZFLmGwR/nbZePBQ2bYcYIbKhgyVjTtK5ElAZQuhzFBZmBBUdshGCkFCZS/TvAaVrZfPE4PKdsFkJw2VtcH8DJWdobIzVNYOVBamPhzVbXrouHtSUFkb0LgZH2DFByihT4XK9t0q3xZcluw3P2QnQnQZRzXmg4fKdu0ea9onGIfKXpUWSWTFIRrXAEJshMp2ZXwLi/sPRq6HImrpK6WEjAtYqAskMppU0ZgxQRFRGHuJIcLgvYHzkPYS0+FwuGNbfp15k+0xcq/21cs2cNogRuhRHNLgeRgshDC0ySEsvnJH7ueCspIe08C9BwPaR0i2agIDD50gEZbXWMERzrbU3PnWWBxdaSs+70yACGvljp4DmD5nZD5kxRYCfFCKKwN+ayxiBCvlyM0+hy598vVPGHQYbOPu029+Rm814KMvfygX/7Z25G4f+lD5fTAHL0PDOcTPPX1S+fv3v57CF7d+Q5givf/OqxJmmskq/Q9+dRj+8vA8ygAAAABJRU5ErkJggg==";
        const string BirchTallPng = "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";
    }
}
