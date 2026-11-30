using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Crude Large Sticks (2026-10-26 21:22, user: "let's use a knife to cut a plank into 3 crude large sticks"; chose a new item,
    /// each wood its own): a strip cut along a crude plank - 14 sixteenths long, 2 by 2 across - drawn in the plank's sheet places:
    /// end grain on its ends, split wood on its four long faces (cut from the plank's middle: no bark). In the cut logs' sheets
    /// (CutLogModel.Texture). Pictures baked from the same box and sheets (Claude's cstick/ folder - plank/render.py with both
    /// edges split wood).
    /// </summary>
    public static class CrudeStickModel
    {
        static readonly float[] Boxes =
        {
            -10f, -8f, -1f, 0f, -6f, 1f,   // (20 long since 21:32 - user: "let's make them match the regular stick in model length":
            0f, -8f, -1f, 10f, -6f, 1f     //  the Large Stick shows 1.25 blocks long dropped; was 14. Two boxes, so the grain stays on the sheet)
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
            mesh = new Mesh { name = "Crude Large Stick Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Its sheet: the cut logs' (the log's or the birch pine log's).</summary>
        public static Texture2D Texture(bool birch) => CutLogModel.Texture(birch);
        /// <summary>Its one-slot picture (64 x 64), from the bark side.</summary>
        public static Texture2D Icon(bool birch) => birch ? (birchIcon != null ? birchIcon : (birchIcon = Load("Crude Birch Large Stick Icon", BirchIconPng))) : (plankIcon != null ? plankIcon : (plankIcon = Load("Crude Large Stick Icon", PlankIconPng)));
        /// <summary>Its picture over its four slots in the pack (one across, four down - 2026-10-26 21:26, user: "let's make those new sticks 1x4"): stood on end (64 x 256).</summary>
        public static Texture2D TallIcon(bool birch) => birch ? (birchTall != null ? birchTall : (birchTall = Load("Crude Birch Large Stick Tall Icon", BirchTallPng))) : (plankTall != null ? plankTall : (plankTall = Load("Crude Large Stick Tall Icon", PlankTallPng)));

        static Texture2D Load(string name, string png) => ModelKit.LoadPng(name, png);

        // (stick2/render.py 64 64 icon_*.png <sheet> y:200; 64 256 tall_*.png <sheet> z:90 y:140 cam:-0.9,0.9,-2)
        const string PlankIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADf0lEQVR42u2Yy24jRRSGv7p02x7IlgiEgEEgJUyQYMGCEBaILSOFF0DiQVjAO/AAPMCMRmLPAhASWyQuG5ZIWQwBJ3Hc3XVj4a5K2zMkmcAkgTnfqi1Xu+s///lP2QZBEARBEARBEARBEARBEARBeGJQT4LID999LaWUyut73/6s/pcF2N3ZLCqN1gCEGHlr43kAms6j1ULyp198pQDsf1HoZx+/n+adB+CHX/cAqKzmzVefA8CHSHb8z9gxnTUoQPXiB81wvTtgd2czZVHOhyKgMgt3553n6UldRGfmrSv3GKOZHjXlPdvfC/D5ve/VlXfA7e2NpJUimxJ6Ibdeeoa6MjgfqKzpnUsopQgxMe8ctTXMW4fWCqM1v90/IMbUR0DRdB4fIyEkdG91TKD1ie/2KvI5zOjrL68X90JMxSEfIiEmYkxL7u4fzgHoXCiOGq04bhwhnqyrrMEPXrvBM+q+oI+lAJ989F6qjGY1o7mVVzM6bxfrYowYo3E+kBL8fnD8wGenlGicJ4SEMWqpY1aFuhBLN1RWl6KsVZZE+ucF+ODtjWSNYpjRIZPaMu8821svPJDRvNb5wKxxZVoDWK05ajrazmONJvQi6soQB9Mri+tCKGtM39rj2uJ84Klxng8BfRJ97k+Pzz8Ez8pormwWlVs7ZxQWmdvbP1ra+DCjKYHv71dKle6wRtP2rb7I+WK7rQuMa0tlNFrrcrT5EMo+nQ90Ppbi5jXOR5SCL7/7RS0V4Pb2RrJGF6fyw9545dm/zWgWpAZlvEhGvY/F3UVGdS9a03aeG+OKelDkNNj4rHFFdIyxXE9qS+cjd7/+8VSTbe9m2rq5XrIyris65//1jLqV69wNuaiT2pYuyJ9nxtXiPB8cZcMoZGfPEnpqAYxZtFEIiRBjce/GqGI6ax45o63zjPsT9jwZ7Xxg1L83PW4xuQADsbaP1p0LCj21AAB7+4dLrV1XhkNr+ONwjjH6oRlFKXwIxRWjl/dWGc2osg/NKMDBcVuKa4ZTCrj7zU/q0n4MvbP1Yjqat9y6uV42uzrZryqjjxubxVmjCSHieqFaqSJaK1XyeZGMXrXIc/0czoMwpsTaZIQLJ9+9fYjYc2T0zjUWeuYMmKzVTEZVicCscSXTnQ9LGb2sfF76HyK7O5upzIBr3rqCIAiCIAiCIAiCIAiCIAiCIDwyfwF4hUmGpDLFzwAAAABJRU5ErkJggg==";
        const string BirchIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAD50lEQVR42u2YzU8cZRyAn/ne2V1gYVmWgpbGaIyJ3rjZa/8DSepVknoyJVETTyZ6MqnWxPRSPXlSL/4zprERA4JQCqRILezOzsf7epiZl4UipRRDsb/ntDs7H+/v4/nNzIIgCIIgCIIgCIIgCIIgCIIgvDBYL0KQH7//rlZam4C//PZH63+ZgI+uXdXlZ8e2AUiyjNcuvQRApxvhOg4A1z/7xgJwz2Ogtz6f07vdCIDV+5sA+J7H1GQbgDhJzb5xklINAwDqtRAArfT5UODDa1f11EQeVJKm2EVVPTev4m43YrBeA2C8NZIHpzVlcqIoxvddllfXKQzA9/dq/skXt60z74C52RltW7b5nmZ59S6MjeK5DnGS4HseAEopbNtmvNVkp9OhNdIAwHby43+5u0CmVK6AY9PpRGw/2iFNM5M8rTWWtVd39yz87Hd0crxFkqZF8JkJttVsmKD7F7ywfI8784tEUVxU1MN1bNY2HpCkmdmvEvjmvADt0WEAskwRBN5/l4CvP/1Ae67DQUcvTrQp4+h3tDFYN8F7nmscnV9cMRUDsCwLpRSbW9ukaYZbaGAVv5WUKiitjeu+75JlirASUK+G5pzPlIDr772jXdel39F+amGF3W7EG69eOtLRP9c28gQU1fM8l4d/77DxYBvPc8myfHvge6i+hU+MjZrrxnFiugFgoF4ljhNq1Xzo9eIY1Tf45v9YOf4QfJKj5QQuEzA1OQ7ATqdDGATG0V/nl/IWPMRRpTRJ0RW2bZnFep7L6PCQ2d8pXO92e9SqIWEY4DqO0amXJKa6cZzw18NHprvKGOIkwbIsbn3/s7UvAXOzM9pzXVOJcrBMTbSf2tGyusd1dKw5bBaeJCmVwDcJ2O1ENIbqhEFAFMePFWh9c8scmyllpn29WiHqxXz13U9HFtkFuHJ5Wl8Ya5rgKoFv2uo0HS01OOhoyeBAbd+AzJQy11xavW/Ok2XKHGPb+bYnBXpkAl6eaHOxcDktnKMWMlCrcue3xad2tNkYNP71O1py0NGoF5uEraxt4BRPa3mwxXXdPBE3bv9wqs8uZgiWgZbZrQQ+QeCxsHwPx3EOdXRqss1uJzrUUYAwDBhwqoc62o16fY4qM09Kbp6woidKQJKm3P19iZHhIdNSpY9l6x7mqLmVHXC0rGx5G/w3R5+ldU81AVGvx06ny5uvv7I3pW2bJMse8/Mkjp51kMd6Hb5yeVq/Pf0WmVK0RhpEcWxuHUmaHsvR/tfM84KZAc2RIYYG66a665tb5tUxipN9jt58jiv6TH+IzM3O6PKlwXoO/BQEQRAEQRAEQRAEQRAEQRAE4VT5BxTkGe0RBS2UAAAAAElFTkSuQmCC";
        const string PlankTallPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAAEACAYAAAADRnAGAAAKlklEQVR42u1dzY4kxRGOzMrqHmbw7sKyQggh2RdL+GTBwbIQd+AAsp/A8gP4nfwCRkgIyZyQbAkhH4w4mB8h78ECFi0sYnZmdrqrMtOHpZrq7MysrqqIqsiqSmmk2e3Znf6+rozI+PsSYFnLWtayZrzEEL/kjd/92tb//N5HX4jZEOCCr687t872/vzXv/9bTIqAN195cQe+LHUUfH198+Dh7vv3//WlSJKAOnh3rfMMAABO13kUvLueqP38O//8VLAk4M+vv2wBAL47vwoC960bp+vd9/+7/2MQuLu0NvDuh593xqEowAMAPHPjdO+1z+6fw/MBAurgAQBeuHNz9/351QYAALbOFqrA912KAry7Prt/DgAAX11sDl67KcUBAS54AICV2ifv0aZAed+9CfjTay9ZAABjD/GfrnP4+KsHwX97Uz5+cr/+7nDfCwFw9sTK++8urraQZWJ8AirwvlUZuN8+//TBa3e/+SFslGq4Lh9t916zFt9Y9yLge4+hu33j1Gvdq3W9LeG527/wvnYv4gHWKwXXm5IXASFSvi0PjdOvnnsKrrdhAA+FgbPbh2eDy+8vYb1SkSdG8CIgtL794eLQBpydwEMRtuQP7p3vPn0K8IMS4Fs/Xl7Ds089efD394vtDrxvGWtBCYnyHiQwXHfyVRQ85upFgMqG5c8QuIHeW8BHgtYG3WVh7PdBbYD7fm3HwENKQQZ+cCNoO4CnXqN6gZgdiYGXiE8ESy8QfcPI26EXAXkmIR/QE0gCW4CyBVwStkKARXQDJULcP4IX2P+01E97ujS4/rEsTVpGUDnGrat77AuclRG0nq+hToTJeQHs47DCMk5DxAUsYwEfGbl6TEaBtU9FoifBiggAAF2z/lkLRDHfj5EYHeUoXCej4sLnHanBs4gFQo95DPwSC7DxAs5zqwitVakN31jAJcQYXPcYiwX6xgnkNqB6g25scOynWWi9502wgyQ19onu8vrnIufZSb4HfIgIkY0XcMloIg/LHLAiILmjsEBIfB6fIJUAgJ8YkSk0HT0GH/p9iRRHfbn9Y9JmGSH40W2AEGLP8tcNYQw4FniWRtAlJGQIsU6FcvECvcJaA6kvki3QtH8BNaFqE/ECBE+YRTh1jG4EfUVQY2wUfJ5JNHvA0gjGKsPYtche/1s2cIsMRSG29xbwkWCMxS9ji8TS4u4elVKA6VAYzaSMgu/rcRSXvd0FHIa7Hd0LhKpHMXBSChBWzDQtLhm1yGRCQCZEsuDRtoBLQqE1qos0FtIrjrrzPFVBVLdE05Q0McamZQTdyvA6V7ApytbgDdJjwSIhss5VK/DbQqNFnMl5gW2heWeFUwJPRsDJSsHJSs03I1QnwvfprSIjtG3zgG3+LzZGsE5GdYTw4YyB7wucXVrcPVDGwIs5t8gITi0yWyeSWylJmg3aEMQdqO94W5oDUrimwpLpD4j1GGFkhkcn4KrWFXLq1AWpwbN7AupkxMBncsZeIJOMvIAbsVEOOBbaoINH3wIVIS4RfQeoikhLnNYJzAx1bY+BllmnpIxgRUo9d9gGkJ5io+SxidRtqQ9kdWbRKOkTUxqVAF9ISpG1SSohssqzgwKGIUzs960/qDErOscQE/sZjOKL4lrnayIHq/KUlBEE8NcQZhMLYIPv/QQUAbc0tLwOw0ZJER2W5NSer1INY7FmE0Y3gr4zfZOFL7WBtcymawQ14Zxg0lpiFGIqJFpiRWmCw46cbAipDfC1v3UhRUpBBn5wI+gj5WSlglKbs9ASc8voR8UJi4oMEy8ghSCZ6U9ORcYlodrTWG0yyQoq1o1bVzKaPnSdWqOku6omSX+vIB1wdgkRt1s0Bn5RkeFiA7pWdSapIlMnI689vxh6YkkqSvY5/w9VU2BhBPNajc/NMVKDZ5cWr5MxBPgkvQAv/QB3LCaT89YPqAhxrTZl6qxv07TknsuLaQRgdIwrTk0P9a6PJnGEybXLU3WALF6A1At4QjaqUdqS6OlA3wLaWtDaoirAxsD3jRPkMKWu7qe6k0hPQNKKkqFhiKot9qShGWKSipLHTIdYsPP1AhaYpcWHrAmsVwrK620a4TB2TS923V7frnPFWf6iMohrIvAsjGBoliA2JJEJiXaLjUxtOjQTjLTEtLFk7W9DgEfbAi4JQuDfEFukEguEpsGrk1vb7JA2Jgq+1IldtOS+4YtHW3gycMFyTFRxUkfhi0fbVuAxxdWXi5awenXtnFtkqETVD8XVTbqlsfrhps0pbpLi6nUyKi1x3+0S1OBZJURcUfUYeGPtPMXV2XkB11dTa4qz9gJ1QupEUCvQsxdXr8gQHS9jiRGYtLi68GSK3K4QavDs0uJ1MoZSl09qdJaduLqvJYaqYTIZcfUskwd7ue+hJXlxdWNt8CaJPrFA8uLqUoqDVtqqs3QIZXmWRrCpt7h6krAOhXLOyvL9vUDAuBmC/BBV+UENPfyMDT4ZcfUuogrUyvKjG8FMCu+w1KYoBwHP9igcE0uplKpmqS6fjLg6zP26Pd+U6LbQnRqcJyWu3vYRpgbPpEWmPXghBFq7/OzF1SVHLfEhx+gVlqg6pcp8lQrbzHFgoqmlpm9yVHLSE2+rLD8JdfkQCYu4emri6mKAznHW4uo+MrD6eYtU9QNCTwUWMcmKq9eJqapLbcFMTly9zeQ5prh6etftITdNo4qrUwurs1OXDxESa3qYnbh6H2H1SYurH1PmogbP2gjGwGNqjKtFXB15jidH8s/JpsWLUsPacY+Uk2VJiKuHori+xCQvrp5J0VmMSUzVCDYFOdW0WCZnGAuwE1cfUl0+KXH1UOsbN/CD2YBQ69sxxFALrKuxewLdUnolxjyEsjxLL9CkQM1KXD31gamkVGSo6g6KWlS9r7h6E/jkxdVhRGV5VurybtzfJK6OFWGyNII+UqjsjhwzI8vB6CqKtHRuLYqo+hAC64qrqHo9OUqpLi856YkPrSzPxg36SFjE1VPQFdbakF+tkcQWcEnoKps1mXZ5n+vqOuFBrTHORlzd1/FBrSzPKhhymx8sLF4gLXH1jDg5wl5cvU5GXUu8r7A6JfhBbMCOjBxYiqtLDrogIW0QavCsvIBLQgw8podIzguwUpevLl0d4vLV9UrxU5cPpaywGyVj4uqau6xuRYZb6zuWmEKboLi6TvmKjYqQkNRm05CEnuIVG8eWvxSibmFSjZJKMtMS842+UBUxk0mLW4/sdd+qdgx8X8LVUCPywnuo6acoifG0jWoDhEc/oHpamrRIxVRldYUIiypQ3GqRVCxA0XStKBsYgHl/EJkNwC5rxcAnc9ESRT/AJC5a8t1FmGXx8NpYO+2LlmIXNLJqlByqnZW1uLqPBCEE2iNa7xxLSkxNCLH31fVpKbWJjsv1fQrV2NOiNjL/0xQBYmxBxSPT2w58nkk0+5NcWhxbYF0u6vKE8ldoWRzCoEMNpQN2tXnc/3u6xv2V7374uUjKCFZEuBOgdmDg7IKhNmje++gLMdviKCb43k/A2//4z+7N/OHV35CmR/5W+12cxu8b11uvvGhje/yXz97y/v0n/723+/6Dj+8KrvoDndabP5FyDAGU4EcjILT+8sff2zoB1OCXtaxlLWv26//L23FFPNMtGwAAAABJRU5ErkJggg==";
        const string BirchTallPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAAEACAYAAAADRnAGAAALo0lEQVR42u2dz4skSRXHX0ZG/qjqmdlldGBbZ8QRBMW/R8WTBxU9iS6IP8CbIupBEBVZRA8LwgoehL0Je/A/UGFVcJadtekd9sf86O6prspf4WE6a6IiIyMzK9/LjMisWBpqpna68vsq4kXEi/c+AXBoh3Zohzbj5g3xId/+6heE/Odf/O5P3mwMoIqX20u3bu78+bs/+a03KQP8/uff24r/53/eMoqX2zsnb25f//rVv3lOGkAWr7YH7z8EAADfZ0bxavv48We2r3/ws1c8Kw3wmx+9LAAA4iisFa59EO/5o5yc/qtWuNr+/uZ/4bXX39hbB6cQDwCw3iQ7751dPG0lHgDg9sc+u3394aMn8PDxGdx88YZWfN/GKcSrrRTPWPWLWkQRrNYb7b/78NGT7euHj8923vvf6Xsoz93bAD/9/jcEAMD501XlvXv3T+FTnziu/beLKAIAgGUcVd57++SB1kfoetdoBijF69q9+6cAAPDWO+9W3vvcpz9Z+zvfPnmwfZ3nxc57aZahO+teBjh59/3K390+vrUVr2t37xzXdvn3PnhU31viCNILywxQZ5QwqP7aJM3g7p364RAGHG4f39L+voVmiGDNY+gGqGsfefEGnJ3vzgQ3rh9pjVW2f/z73rNpML5FNokPZgDt7HCunxo/evOFrXhdK4oCbQXDbNyhffDwiVk8YutlgLppiqphi0cZAjoj5HkBQgjcTQvRroXMB6jLW7Gnz2IeIxM/uBMUHR058+iH2KizAAAA535n8YwxO5zgGA1TfG8DxFEEcRQ5Kx5tCKhGWF1eAuYkkKaZez5A9dzB1VhPsxz1c9Qdo/VOMFCcnhCiMmUOIdyaWaA0Qjfx+XxnAUzxvXtAkqbSfj5wTjzqEJCNUcb6LjcbkmW1MyvBhTQ9yk6ryy7S9P/6COsCPs44rhpD5wipxVszC+i6uVG87893FsAU37sHqEvUIKDrUGmeo4tHHwKlQUQhdsLdGOLbzD5W+oDkyiiB4uQ4b/fRSZKSiR/VCWZXx1zrzfMZ4WgZtxKOJd6qWQAA4OlqDUNHh60ygHNhcd0SFTscvp1hfB/W4MBS2PM8EEr81+t5jhUYpr++UyMfJhwutA/aZndXFzXGWhTxsVd1i0W883fnF6tG4ZgrQuuc4PVrSwAAeHx2rl8UIccUndoLYIvv3QOympydMAycMSqnifxyZ2KEfKz9PkaXx4gR8vEDIbowuVl8FAZoAVIrnaCps0TI/qWXAYJgWGcXETjX3kNAZ4RCCGDIoWyPMbfC4oWyKWLMg6LovlHivm8U3zcMx4dNbvA6izf3Pu7+LFB39m8Sz7mPFoB1LizetEkaPFFyyGRJbPFoQ0A1wmaTQKSpGbIpFEbuAzZKVcf1o8XVBipHjhMKt5yg2o19xvYqgekr3KqASNxxuFyuNzDbw1FM8c4ZAFs82RC4tnzm8C5Wl4CURuZmikxpCACA9fq5o4vj9mM+a9j3O7UX0Bnj2tX0qDtRMonHWgpbmyJjEu/POV3eR44L9EuUVM7wKcPhURSCj+VUqYZAaZAQOSyOua9wLj8gMOwAMTZJoxvg/OllZcM0lHjreoBsDJP4Q9GULT5A7YaM0dlzk6T2Fk2pBlEftO943RhS5pyoGdJ9c22NYjpUxagb4mOPZTmemEgh8qbT5EkVTXXNK7aGIjP4LhJROIoBojDUOKwEnDpowT/CDitngFgRXAqKBR/zULSNYUzODuNUio+7qvMqkaDS+zd5eawjOeuWwkIIY8L1chHBchHNcy+AKRxlCNR5fLnyY5aJkrpj7IwgzRWjrJaPfbbfxzAYNcWjrwR1BmhKhMiyHK2g2konaOoVmU3p8uHAiZJZZiE/QGeEJMkgDHFHFycomyX1AUmSaeoI+F6rRZN4Z2aBOqMsFzGsLtedEyuxnCC3Y4UXdxKPWTrjXFjcqqIp5jNgAyZKppmlFBnVCBer1VWGyHKUJGtrfEBpCACAo8ViL+fVlB7Ud23Ax8ZmlYFOXa6gSTzWoojbGvE1iQ/4jCkyAbeIIiOXtad5DtSFFQG3mCIjG0N+jcETc5IoCRqeGOxVfFXApLG6csKj+k1Ti7fubFA2xhDinZwFrOoBidJlQ0KWGBWdhlNgs1SKTNQzdGYS39fogwyBTZoCY97OT2vxBZ34kVNkvEq+sZxrLBpOjsOppcu3AahR+AOnUmQoHCHHfiAqBO4GCZ9H3gOEEJVqj741vybxmQsUmSzLtfv7Np1lsYjJxI/uA4So9o4y0mMSjiXeSifYNFwKZEfo1F6gIJgFWO8bS3U/BK2MKjuxHcamShjFC0d8wD5GaVwZigk4wbpaApP4gHMU8dY6QVNpDDaqj/W9JwCrcAFG4hRyirt+uO+jx/TWRGn4ZD5AvSytpMp0LYPN89wo3nq6fBNeJ8uLLUm2CzFyUnD1kiXcVjwmWMm5sDg2VQoNri4IQSdWX7qqNcbVKsVD2hiUh61r147G5PMBmQXehQg7Sbi6/OBl4EPnCKnFWxUQUafCOrg6wCFR0l64OidmilubKKka5EhCaKVZBrOGq5c7uMpV3C3XDaZv3Wm4emkQ2S6qTajFWxcWl43RRJef5eGodXB1HVg9JTrEdAauHgRBFaze88TYebh6IYQ2LaYNP8BUMOU8XJ0xr/bWyiHI8lY6waa8YKvg6uA4Wb53DxiSLE8FWOdDRH6fZY2HJOKdgatTQBUw8Dx87DGto8S2IUZNii4PHWjzB7j6bOsFXEiXBw1UXeaJd4Gq76TDGcQ7BVeXoerQgjlETZa35Lo9r7N4n7H5XrSEDVdnffP72+b42ygebQhUKPNEcPULAro8c71Yuu8midnEE+9Klp8EXb7OCAe4umtwdUqwOuVncIqITfmgWFGcDeFUy8f4xroYZpJwddkwZVwx0USDqcVbFRBRS2FN4jEZ487NAtiAdVS4OjVY3Tq6fJ1B5HNASrC6E3D1PmD1ScPVS8PIuUKq46MWb50TLMHqQgijeEzGOD/A1ZHh6rprN6zeXAH6jVAJcO7v/MAIQVWrhgAFWH0ScHXO/cpZQdseMymucJdeYRVc3TbjDN4DhqTLOwVXVxnifUnzzsPVdVD1toahBqzzcdFZWQWsXpLmm4Brk50Flg34nHTOs4B1NUNDkuWpAOucGqoO27SZJYl4Z+Dq+xRXU5PlrXCCukBnHIWNcHWsVSFzLfQd2JQuH/g+uEyWRxkCOiMEvo8CVR8CsM5thaqDhNimpMszm3jiQ5PlrVkK64xwgKu7EBVO0kx7rg9zu3laNUIJT4mQIkaUiB5ODVWHLRUy3uu0mJoxzsc6FFXTbENNZTg1Wd6qgIiab2wSjzkknJsFsP0BGlydCqou+xPr6PJ1xpCrPTAOR6nI8oP4gHLfLn95XTrLJOHqsjHKHqILcFCLt2oWUIeKSXwx51nALrr8AFB1mS9e2DwLbA0CuylsGEnNJrh639/Ph4Kqq3l9bR/cVJbnbLq8bBA5dV6uI2iqR5xcunyXkhhMxjh368JV2+Dqot4Rou8WXblo6ZlRPNSrIEzi+54aD7QQ2v8hTUtejCNzbhNEUd4nNK31sfIFrHOCTTtFbKIUmzNZvn/pbM3anCI6RFV7xF34pgpjgHTCC6EmRyemcNGSbk3v+8ycGJUXaFwlK52gaaOT5RbNAj4b1n4ZwaVODANto/5QHBEs4tCt/ADP2/3Zt9AxTXOjeOZCuryp2jPL8tp1Q5o2LIc9bxpLYd2Rl0l8HAUo4p0Mi8dRYI8PEFf/uSoebQioRijLZ6mBCtZvh+U64rOre4RuXFuifsZrr7/hOeUEz5QLlcrcoa5n/32FW7cZ6rKF/uUf/uzN9nAUUzxqEPtbX/m8MMXv85oYwVHNMfi9+6fb13fvvAQ//tWrnl3h2pbtO1//kuhrgD/+5a+effHqHu3lr31RtDUApfjRDFDXfvjNLwvZANTiD+3QDu3QZt/+D4DHym11C2B2AAAAAElFTkSuQmCC";
    }
}
