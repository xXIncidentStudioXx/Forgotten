using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Crude Short Sticks (2026-10-26 21:35, user: "let's cut the crude medium stick in half to make short sticks"): a crude
    /// medium stick cut across with the axe - 9 sixteenths long (about the Small Stick's 0.55 of a block, as the crude ones match
    /// the regular sticks' lengths), 2 by 2 across - end grain on its ends, split wood on its four long faces, each wood its own,
    /// in the cut logs' sheets. Its picture baked from the same box and sheets (Claude's stick2/render.py, S/).
    /// </summary>
    public static class CrudeShortStickModel
    {
        static readonly float[] Boxes =
        {
            -4.5f, -8f, -1f, 4.5f, -6f, 1f   // (9 long: the Small Stick's length, near enough)
        };
        const float Inset = 0.01f;
        static Mesh mesh;
        static Texture2D plankIcon, birchIcon;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { mesh = null; plankIcon = birchIcon = null; }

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
            mesh = new Mesh { name = "Crude Short Stick Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Its sheet: the cut logs' (the log's or the birch pine log's).</summary>
        public static Texture2D Texture(bool birch) => CutLogModel.Texture(birch);
        /// <summary>Its one-slot picture (64 x 64), from the bark side.</summary>
        public static Texture2D Icon(bool birch) => birch ? (birchIcon != null ? birchIcon : (birchIcon = Load("Crude Birch Short Stick Icon", BirchIconPng))) : (plankIcon != null ? plankIcon : (plankIcon = Load("Crude Short Stick Icon", PlankIconPng)));

        static Texture2D Load(string name, string png) => ModelKit.LoadPng(name, png);

        // (stick2/render.py 64 64 icon_*.png <sheet> y:200, over S/boxes.json)
        const string PlankIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAEMklEQVR42u1Zy24cRRQ91a+ZsTMBBQWUhxysKOCQRCQCJB4BWcoShECsWeQ/2IQdH8AHsIINkEisIxQiIlYgkAkSipCCeNmYjD3ume6uri4WdndX9WOmauTgONyz6pG7q/uee+65t8oAgUAgEAgEAoFAIBAIBALh/wX2sAf41sXTUv199eZtLWbvYQn07VefKQKVUho/t+8IeOe1M0V0IsuaZc2YRsKzJ4+oCtgfJVCVbg7XcdBGwAtLx4vrKEmLa4fpYV756Dp7YBTw+otPSwDwPcf4mdMnDgMABllidH8mJRIu9tYE3798SY6VrADA93f+LK6bCLhw6igAIBVlpqv1rZIwn7m1Uiif09f+4OMb7L4o4L13l6X6Yt8tA+sFHqokAMDLZxdqgba2LcYwisqg59wyaDkho4wBw1G8ewq4cvmSxilPRSPzVRJUAg70Au2+SQSMY974LgBwlfUZgMFWVLq8215aH179hk1VwBsvLclysTKwb3/+vZDorNgaJwUJMU81g5sE33Pxx/qw+N0NzIS8vjmG47B6G3zzFd1xRUsmUiELEs4uPtH6IillTQUAsLUj3cArZRvzVHP1Kgm/rm4oHaBZsFGSaiSoUs+kwRxw57d1nDz2WOMNF04dQazINvDd1qzk0kxFho7vKYFJjBPe7NCZhOMw/PXPVlHHJugGXkEoAGyEsdL2YD8InXnycf0P7nQ5jiIO1vKymKcaCTlW74W19dXMsgYSctPzPXemUksUzwgqaxRf+OV3v2D5/GLjAqrJiEwiy6bnaW0Qas8BaO3FIpNwHYZRxCdOeNOx/V1cSG3tqQrIP1TtsdWPdVp09ffGqFb/qpe4DUriQrT6jAlGOx1BTYTNINXreNP3Aozpw8PaIDTbXipzeMRTiEgqSrLrurxCErckzfdc9CtlKCsF5gFAv9fBOOa4dvO2VgaqyQBorOncdVVzzCx2YwVRSjZdx46o/lwHqRCKWrE7u8ED3UAjQZ3ARGYXZMxTdJWxIxHC6vlu4NUGoPluYLXG6iCsmbZGwKGDc/h65S6WFg431rRJZ4iSVMtgzO0CfXS+q2VTzuAR6tS4GcbTFZBJiUGcoNfxjV9SHVttZV/NoMPsp/JNZeBRO4fNWlNnSM392Wxbh3zcZQZ+MinQXmC/d/vi1k/MiICFQ32sDcLtWlOyGxi2l4NzncbNiunwMggjZTrMrEvgWuWsz0oBt1busuXzi0bv8nYU4Xb9mdQwHCczSx4APrn+w66eYXhNJrbdAfyGQwXzOg93prpZvKHp9Bb/xbH4xXMn5L3hGM89dbTlVEXWpJnXp9fSfNsIyBXw6Y2VPT2XNHaV4SjW6tE2s59/9SPbF/8Yef7ccXnskX45lakKmEBAroC9zuh9U8Buue6+I+CzB1S6BAKBQCAQCAQCgUAgEAgEwmz4F/m0u4qXTGkPAAAAAElFTkSuQmCC";
        const string BirchIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAEgUlEQVR42u2ZS2gcdRzHvzM7m31N9v1INhsasEI9qBfBUyu0Jy9eLFg9CIqoIDRSlPbgQYWCBy1a6sFqpbSXhgqevIs3QYRaxMSahrWbd9I8mt3sYx4edmfm/5/5T/a/27Q16f9zmmVndub3/X9/j/8sIBAIBAKBQCAQCAQCgUAgeLyQ9nuAH7x9wiQ/f37xGhWzsl8C/fCdV+1ADdOJ2eyyyntOgNPvvmZH19J15jmyJFEijA7n914KuK1rEZBl+Anw5FjJPq5t151VDgSo88Y/OS/9bxxw8o2XTQAYCAa5r8lnUwCAZkvjOl/TdeTSyUfrgAufvm9WiVUBgNmFZfuYJcCBkULXQMnvioUMnQqEW0yDNtTrp85KD8QBX3z0nkneOKg49otFwnCLAABPHRxrW5oIRtphaeJqzBFugC8ESZYowe/bAec/HqckbWkaU3m3CKQAZCB+AowM5TzX1etN6jq3COXKIpdAZz77Ruoq3/ibx+1AFcU5vTy3iAPFwn25ZXOraouQTSc8xco0mXUQ4fAA/pyacZwVDXPdb7o8B8llLQUATr31ikkXDXbOaZpmizCcS/veyDAMjwsAQI1FoMYiiIRCjlsCMlWs3CLc+Gva6QABmXm/aq1OiVAhrO4nIiXAzclpPH3oCeYJY6Vh1BtNpp1pmyt2GuSzKSpIANiq1dhi6QbkgIzJf8qdB+ZzTzQaxtziiv15ZW3DNwXBMwgVcik6rzjaUjKheixlsd1oeEQAgKnpO53cDBJ9WqZy3y2CFWg4NNBXqpEtMBQKsgX47Y9JPPfMIeYPjBbzHot34+/bd6C43OIuXo71DSgBGfNLq52CqvcVaGm4XTB13Xk+8tjXAaPFAu5VqygWssy+admUxa2ZCuUCUhxN0z0iAMDa5j1P+5Ek/oYUH4x5npG3HQJAclDtvheQZIm6wa2ZCleFlmXZFmH57jo0YjUVn/rhx5Cr0Bq8BaJDJByCGo3s+NyK1cMNw8TliWs4dvio/eXG5par/YSYN6rMLyFE5HSvD5pNJ9FstojVDPaW45kkGs0m4UKz9yLIIhFXKRGsHG3nVm95mknGESNWgxyceBhUo5RI7f4f6ek3pm7/y54DLFKpEn6/OYVEXGWqGQx2z7NMKkH16+3tRk8POTKUQ6PV4u7jLJZX15n7DV8H1BuNnooQABSydH76DSk7kU7GmdtcXirzS9QQ5bwPkHcnBcgdmdsB1VqdP8cz3q3oYCDKff3sQnsOUDlHXpKvr/wocQmwtLqG0lAed9c3cJB4scC9R884g1SdKEi8eVqeXXDqC9FKeTPgq+9/6GtjpwDA9Z9+lo48/yzXrawKzVMPWMwvrnbaZX8b0bMXru7qOwxPFNbklEknPLmpc0yAtqNW1rgmMT++vHT9obyssQX45dcb0vEXXzDJ4Pnyc9neDPUz1blfUz9suH1ccbWTXueAc99NSHvij5ETLx0zC9kU0d7Y46tbAMsBj3pFH5gDdqvq7jkBzn07se//PhMIBAKBQCAQCAQCgUAgEDxO/AeIg4wR6pdKlQAAAABJRU5ErkJggg==";
    }
}
