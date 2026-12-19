using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>
    /// Grand panneau dans le monde qui montre aux spectateurs ce qu'ils peuvent faire : chaque cadeau avec son prix
    /// (pièce en pixel art façon Minecraft) et son effet, les commandes du chat, les objectifs de likes, l'abonnement.
    /// Affiché / caché, placé, agrandi depuis la montre (Live → Affichage) ; sa place est gardée d'un live à l'autre.
    /// Si la liste est longue, les pages défilent toutes seules.
    /// </summary>
    public sealed class LiveBoard : MonoBehaviour
    {
        public static LiveBoard Instance { get; private set; }
        const int Lines = 11;
        const float W = 2.6f, H = 2.1f, LineH = 0.15f;

        Transform _root;
        TextMesh _title, _page;
        readonly List<(Renderer coin, TextMesh price, TextMesh text)> _rows = new List<(Renderer, TextMesh, TextMesh)>();
        readonly List<(bool coin, int price, string text, Color c)> _items = new List<(bool, int, string, Color)>();
        int _pageIdx, _version = -1;
        float _nextPage;
        static Material _coinMat;

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Panneau des cadeaux").AddComponent<LiveBoard>();
        }

        /// <summary>Pièce façon Minecraft : 16×16 pixels, bord sombre, reflet clair, symbole gravé.</summary>
        public static Material CoinMat()
        {
            if (_coinMat != null) return _coinMat;
            const int N = 16;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var bg = (Color32)new Color(0.04f, 0.05f, 0.08f);
            Color32 dark = new Color32(150, 92, 18, 255), mid = new Color32(236, 170, 32, 255), light = new Color32(255, 222, 92, 255), shine = new Color32(255, 250, 200, 255);
            string[] art =
            {
                "................",
                ".....######.....",
                "...##oooooo##...",
                "..#oo++++++oo#..",
                "..#o+*+++++++o#.",
                ".#o+*++oooo++o#.",
                ".#o+++o++++o+o#.",
                ".#o++o+++++++o#.",
                ".#o++o+++++++o#.",
                ".#o+++o++++o+o#.",
                ".#o++++oooo++o#.",
                "..#o+++++++++o#.",
                "..#oo+++++++oo#.",
                "...##oooooo##...",
                ".....######.....",
                "................"
            };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    char ch = art[N - 1 - y][x];
                    px[y * N + x] = ch == '#' ? dark : ch == 'o' ? mid : ch == '+' ? light : ch == '*' ? shine : bg;
                }
            // le symbole « C » gravé en plus foncé
            t.SetPixels32(px); t.Apply(false, true);
            _coinMat = new Material(Mats.Unlit(Color.white));
            if (_coinMat.HasProperty("_BaseMap")) _coinMat.SetTexture("_BaseMap", t);
            _coinMat.mainTexture = t;
            return _coinMat;
        }

        void Build()
        {
            _root = new GameObject("Panneau").transform;
            var wood = new Color(0.36f, 0.24f, 0.13f);
            // cadre en bois (look bloc) + fond sombre
            UI.VRUI.Quad(_root, "Cadre", Vector2.zero, new Vector2(W + 0.12f, H + 0.12f), wood, -0.4f);
            UI.VRUI.Quad(_root, "Fond", Vector2.zero, new Vector2(W, H), new Color(0.04f, 0.05f, 0.08f), -0.2f);
            UI.VRUI.Quad(_root, "Bandeau", new Vector2(0f, H / 2f - 0.13f), new Vector2(W, 0.26f), new Color(0.75f, 0.15f, 0.35f), -0.1f);
            // poteaux
            var postL = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(postL.GetComponent<Collider>());
            postL.transform.SetParent(_root, false); postL.transform.localPosition = new Vector3(-W / 2f + 0.15f, -H / 2f - 0.9f, 0.05f); postL.transform.localScale = new Vector3(0.14f, 1.8f, 0.14f);
            postL.GetComponent<Renderer>().sharedMaterial = Mats.Lit(wood, 0.1f);
            var postR = Instantiate(postL, _root); postR.transform.localPosition = new Vector3(W / 2f - 0.15f, -H / 2f - 0.9f, 0.05f);
            _title = UI.VRUI.Label(_root, "Ce que tu peux faire dans mon jeu !", new Vector2(0f, H / 2f - 0.13f), 0.016f, Color.white, TextAnchor.MiddleCenter, 0.2f);
            for (int i = 0; i < Lines; i++)
            {
                float y = H / 2f - 0.36f - i * LineH;
                var coin = UI.VRUI.Quad(_root, "Pièce", new Vector2(-W / 2f + 0.14f, y), new Vector2(0.12f, 0.12f), Color.white, 0.2f);
                coin.sharedMaterial = CoinMat();
                var price = UI.VRUI.Label(_root, "", new Vector2(-W / 2f + 0.23f, y), 0.0115f, new Color(1f, 0.82f, 0.3f), TextAnchor.MiddleLeft, 0.2f);
                var text = UI.VRUI.Label(_root, "", new Vector2(-W / 2f + 0.55f, y), 0.0115f, Color.white, TextAnchor.MiddleLeft, 0.2f);
                _rows.Add((coin, price, text));
            }
            _page = UI.VRUI.Label(_root, "", new Vector2(W / 2f - 0.1f, -H / 2f + 0.08f), 0.009f, new Color(0.6f, 0.65f, 0.75f), TextAnchor.MiddleRight, 0.2f);
        }

        void Collect()
        {
            _items.Clear();
            var cfg = LiveRules.Cfg;
            var gifts = new List<LiveRule>();
            foreach (var r in cfg.rules) if (r.on && r.trig == LiveTrigger.Cadeau && !string.IsNullOrEmpty(r.gift) && r.act != LiveAct.Remerciement) gifts.Add(r);
            gifts.Sort((a, b) => LiveRules.PriceOf(a.gift).CompareTo(LiveRules.PriceOf(b.gift)));
            foreach (var r in gifts)
                _items.Add((cfg.boardCoins, LiveRules.PriceOf(r.gift), r.gift + "  →  " + Effect(r), new Color(1f, 0.92f, 0.75f)));
            if (cfg.boardCommands)
                foreach (var r in cfg.rules)
                    if (r.on && r.trig == LiveTrigger.Commentaire && !string.IsNullOrEmpty(r.word))
                        _items.Add((false, -1, "Écris « " + r.word + " »  →  " + Effect(r), new Color(0.6f, 0.85f, 1f)));
            if (cfg.boardLikes)
                foreach (var r in cfg.rules)
                    if (r.on && r.trig == LiveTrigger.Likes)
                        _items.Add((false, -2, "Tous les " + r.likeEvery + " ♥  →  " + Effect(r), new Color(1f, 0.55f, 0.7f)));
            foreach (var r in cfg.rules)
                if (r.on && (r.trig == LiveTrigger.Abonnement || r.trig == LiveTrigger.Partage))
                    _items.Add((false, -3, (r.trig == LiveTrigger.Abonnement ? "Abonne-toi" : "Partage le live") + "  →  " + Effect(r), new Color(1f, 0.7f, 0.85f)));
        }

        static string Effect(LiveRule r)
        {
            string a = LiveRules.ActNames[(int)r.act];
            if (r.act == LiveAct.Familier) a = "ton chien ou chat (gardé pour toujours)";
            else if (LiveRules.UsesWhat(r.act) && !string.IsNullOrEmpty(r.what)) a += " " + r.what;
            if (LiveRules.UsesCount(r.act) && r.count > 1) a += " x" + r.count;
            return a.Length > 42 ? a.Substring(0, 41) + "…" : a;
        }

        void Fill()
        {
            int pages = Mathf.Max(1, Mathf.CeilToInt(_items.Count / (float)Lines));
            _pageIdx %= pages;
            for (int i = 0; i < Lines; i++)
            {
                int k = _pageIdx * Lines + i;
                var row = _rows[i];
                bool on = k < _items.Count;
                row.text.gameObject.SetActive(on); row.price.gameObject.SetActive(on);
                row.coin.gameObject.SetActive(on && _items[k].coin && _items[k].price > 0);
                if (!on) continue;
                var it = _items[k];
                row.price.text = it.price > 0 && it.coin ? it.price.ToString("N0").Replace(",", " ").Replace("\u00a0", " ") : it.price == -1 ? "💬" : it.price == -2 ? "♥" : it.price == -3 ? "★" : "";
                if (it.price < 0) row.price.text = it.price == -1 ? "chat" : it.price == -2 ? "likes" : "bonus";
                row.text.text = it.text;
                row.text.color = it.c;
            }
            _page.text = pages > 1 ? (_pageIdx + 1) + " / " + pages : "";
        }

        /// <summary>Place le panneau devant le joueur, face à lui.</summary>
        public static void PlaceInFront()
        {
            var rig = VRRig.Instance; if (rig == null) return;
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var p = rig.transform.position + f * 4f;
            var w = VoxelWorld.Instance;
            if (w != null) p = w.FeetAt(p + Vector3.up * 2f, rig.transform.position.y, 4);
            var cfg = LiveRules.Cfg;
            cfg.boardX = p.x; cfg.boardY = p.y + 1.8f + H / 2f; cfg.boardZ = p.z;
            cfg.boardYaw = Quaternion.LookRotation(f).eulerAngles.y;
            LiveRules.Save();
        }

        void LateUpdate()
        {
            var cfg = LiveRules.Cfg;
            bool show = cfg.boardShow && Settings.LiveEnabled && VRRig.Instance != null;
            if (!show) { if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false); return; }
            if (_root == null) Build();
            if (cfg.boardY < -900f) PlaceInFront();
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            _root.position = new Vector3(cfg.boardX, cfg.boardY, cfg.boardZ);
            _root.rotation = Quaternion.Euler(0f, cfg.boardYaw, 0f);
            _root.localScale = Vector3.one * Mathf.Clamp(cfg.boardScale, 0.4f, 3f);
            if (_version != LiveFeed.Version + cfg.rules.Count * 7919 || Time.unscaledTime > _nextPage)
            {
                if (Time.unscaledTime > _nextPage) { _pageIdx++; _nextPage = Time.unscaledTime + 9f; }
                _version = LiveFeed.Version + cfg.rules.Count * 7919;
                Collect();
                Fill();
            }
        }
    }
}
