using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace BlockForge.Live
{
    /// <summary>Spectateur à l'origine d'une interaction : pseudo, identifiant et photo de profil.</summary>
    public struct Viewer
    {
        public string Name, Id, Avatar;
        public Viewer(string name, string id, string av) { Name = name ?? ""; Id = string.IsNullOrEmpty(id) ? name ?? "" : id; Avatar = av ?? ""; }
        public static Viewer From(LiveMsg m) => new Viewer(string.IsNullOrEmpty(m.n) ? m.u : m.n, m.u, m.av);
        public static readonly Viewer Test = new Viewer("Test", "test", "");
    }

    /// <summary>
    /// Photos de profil des spectateurs : téléchargées sur le pont (qui convertit le WebP de TikTok en PNG),
    /// découpées en rond avec un liseré, mises en cache. Sans photo : pastille colorée avec l'initiale.
    /// Fond carré (couleur du panneau) pour rester opaque et léger sur le Quest.
    /// </summary>
    public sealed class LiveAvatars : MonoBehaviour
    {
        const int Size = 96;
        static LiveAvatars _inst;
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, List<Action<Material>>> Waiting = new Dictionary<string, List<Action<Material>>>();
        static readonly Queue<string> Order = new Queue<string>();
        public static Color Background = new Color(0.02f, 0.025f, 0.04f);

        static LiveAvatars Inst
        {
            get
            {
                if (_inst == null) _inst = new GameObject("Photos du live").AddComponent<LiveAvatars>();
                return _inst;
            }
        }

        /// <summary>Matériau de la photo (immédiat : pastille, puis remplacé par la vraie photo à l'arrivée).</summary>
        public static Material Get(Viewer v, Action<Material> onPhoto)
        {
            string key = string.IsNullOrEmpty(v.Avatar) ? "gen:" + v.Id : v.Avatar;
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            var gen = Generated(v);
            if (string.IsNullOrEmpty(v.Avatar) || string.IsNullOrEmpty(LiveLink.BridgeHost)) return gen;
            if (Waiting.TryGetValue(key, out var list)) { if (onPhoto != null) list.Add(onPhoto); return gen; }
            Waiting[key] = new List<Action<Material>>();
            if (onPhoto != null) Waiting[key].Add(onPhoto);
            Inst.StartCoroutine(Inst.Download(key, "http://" + LiveLink.BridgeHost + ":" + LiveLink.WsPort + v.Avatar));
            return gen;
        }

        IEnumerator Download(string key, string url)
        {
            Material result = null;
            using (var req = UnityWebRequestTexture.GetTexture(url, true))
            {
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var raw = DownloadHandlerTexture.GetContent(req);
                    if (raw != null) { result = MakeMat(Round(raw, null)); Destroy(raw); }
                }
            }
            if (result != null) Store(key, result);
            if (Waiting.TryGetValue(key, out var list))
            {
                Waiting.Remove(key);
                if (result != null) foreach (var cb in list) { try { cb(result); } catch { } }
            }
        }

        static void Store(string key, Material m)
        {
            Mats[key] = m; Order.Enqueue(key);
            while (Order.Count > 300)
            {
                var old = Order.Dequeue();
                if (Mats.TryGetValue(old, out var om)) { Mats.Remove(old); if (om != null) { Destroy(om.mainTexture); Destroy(om); } }
            }
        }

        static Material MakeMat(Texture2D t)
        {
            var m = new Material(BlockForge.Mats.Unlit(Color.white));
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            m.mainTexture = t;
            return m;
        }

        public static Material Generated(Viewer v)
        {
            string key = "gen:" + v.Id;
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            int h = 0; foreach (var ch in v.Id ?? "") h = h * 31 + ch;
            var col = Color.HSVToRGB(Mathf.Abs(h % 360) / 360f, 0.55f, 0.85f);
            var px = new Color32[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = col;
            // initiale en gros (police intégrée dessinée en blocs simples)
            DrawInitial(px, string.IsNullOrEmpty(v.Name) ? '?' : char.ToUpperInvariant(v.Name[0]));
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply();
            var r = Round(t, null); Destroy(t);
            m = MakeMat(r);
            Store(key, m);
            return m;
        }

        /// <summary>Recadre en carré, réduit à 96 px, découpe en rond avec un liseré blanc, fond = couleur du panneau.</summary>
        static Texture2D Round(Texture2D src, Color? ring)
        {
            int s = Mathf.Min(src.width, src.height);
            int ox = (src.width - s) / 2, oy = (src.height - s) / 2;
            var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt, new Vector2(s / (float)src.width, s / (float)src.height), new Vector2(ox / (float)src.width, oy / (float)src.height));
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            t.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            var bg = (Color32)Background;
            var rc = (Color32)(ring ?? new Color(1f, 1f, 1f));
            float c = (Size - 1) / 2f, R = Size / 2f - 1f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    int i = y * Size + x;
                    if (d > R) { float a = Mathf.Clamp01(d - R); px[i] = Color32.Lerp(rc, bg, a); }
                    else if (d > R - 3.5f) px[i] = Color32.Lerp(px[i], rc, Mathf.Clamp01(d - (R - 3.5f)));
                }
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        // Petite police 5×7 pour l'initiale des pastilles
        static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            {'A',"01110100011000111111100011000110001"},{'B',"11110100011000111110100011000111110"},{'C',"01110100011000010000100001000101110"},
            {'D',"11110100011000110001100011000111110"},{'E',"11111100001000011110100001000011111"},{'F',"11111100001000011110100001000010000"},
            {'G',"01110100011000010111100011000101111"},{'H',"10001100011000111111100011000110001"},{'I',"01110001000010000100001000010001110"},
            {'J',"00111000100001000010000101001001100"},{'K',"10001100101010011000101001001010001"},{'L',"10000100001000010000100001000011111"},
            {'M',"10001110111010110101100011000110001"},{'N',"10001110011010110011100011000110001"},{'O',"01110100011000110001100011000101110"},
            {'P',"11110100011000111110100001000010000"},{'Q',"01110100011000110001101011001001101"},{'R',"11110100011000111110101001001010001"},
            {'S',"01111100001000001110000010000111110"},{'T',"11111001000010000100001000010000100"},{'U',"10001100011000110001100011000101110"},
            {'V',"10001100011000110001100010101000100"},{'W',"10001100011000110101101011010101010"},{'X',"10001100010101000100010101000110001"},
            {'Y',"10001100010101000100001000010000100"},{'Z',"11111000010001000100010001000011111"},{'?',"01110100010000100010001000000000100"}
        };

        static void DrawInitial(Color32[] px, char ch)
        {
            if (!Glyphs.TryGetValue(ch, out var g)) { ch = (char)('A' + (ch % 26)); if (!Glyphs.TryGetValue(ch, out g)) g = Glyphs['?']; }
            int cell = 9, w = 5 * cell, h = 7 * cell, x0 = (Size - w) / 2, y0 = (Size - h) / 2;
            for (int gy = 0; gy < 7; gy++)
                for (int gx = 0; gx < 5; gx++)
                {
                    if (g[gy * 5 + gx] != '1') continue;
                    for (int yy = 0; yy < cell; yy++)
                        for (int xx = 0; xx < cell; xx++)
                        {
                            int x = x0 + gx * cell + xx, y = y0 + (6 - gy) * cell + yy;
                            px[y * Size + x] = new Color32(255, 255, 255, 255);
                        }
                }
        }
    }
}
