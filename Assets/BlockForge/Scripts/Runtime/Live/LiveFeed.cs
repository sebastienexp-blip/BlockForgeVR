using System.Collections.Generic;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>
    /// Fil du live : commentaires, cadeaux, likes, abonnements, arrivées — chaque ligne avec la photo de profil et le pseudo.
    /// Affiché sur un écran au-dessus de la montre (lever le poignet), ou devant les yeux, ou masqué (onglet Live).
    /// Les remerciements apparaissent en grand devant le joueur avec la photo du spectateur (visibles sur le live).
    /// </summary>
    public sealed class LiveFeed : MonoBehaviour
    {
        public static LiveFeed Instance { get; private set; }

        public struct Line { public Viewer V; public string Who, Text; public Color Col; public float Time; public bool Gift; }
        public static readonly List<Line> Lines = new List<Line>();
        public static int Version;

        public static int Mode;            // 0 montre, 1 devant les yeux, 2 masqué
        public static int MaxLines = 9;
        public static bool ShowLikes, ShowJoins = true, ShowGifts = true, ShowFollows = true, Alerts = true, Tags = true;
        public static float Size = 1f;
        public static int LikeTotal, GiftCount, CommentCount;

        public static readonly Color CName = new Color(0.45f, 0.8f, 1f);
        public static readonly Color CGift = new Color(1f, 0.8f, 0.25f);
        static readonly Color CFollow = new Color(1f, 0.45f, 0.7f);
        static readonly Color CJoin = new Color(0.6f, 0.65f, 0.75f);

        sealed class Panel
        {
            public Transform Root;
            public TextMesh Head;
            public readonly List<(Renderer photo, TextMesh name, TextMesh text, Renderer bar)> Rows = new List<(Renderer, TextMesh, TextMesh, Renderer)>();
            public int Shown = -1;
            public float RowH, Width;
        }

        Panel _wrist, _hud;
        Transform _alert;
        TextMesh _alertTxt, _alertSub;
        Renderer _alertPhoto;
        float _alertUntil, _alertLen = 3.2f;

        /// <summary>Prochain objectif de likes (la règle « tous les N likes » la plus proche).</summary>
        static string LikeGoal()
        {
            if (!LiveRules.Cfg.likeGoal) return "";
            LiveRule best = null; long left = long.MaxValue;
            foreach (var r in LiveRules.Cfg.rules)
            {
                if (!r.on || r.trig != LiveTrigger.Likes || r.likeEvery <= 0) continue;
                long next = (LikeTotal / r.likeEvery + 1) * (long)r.likeEvery;
                if (next - LikeTotal < left) { left = next - LikeTotal; best = r; }
            }
            return best == null ? "" : "\n♥ encore " + left + " → " + LiveRules.ActNames[(int)best.act];
        }
        readonly Queue<(Viewer v, string big, string small, Color c)> _alerts = new Queue<(Viewer, string, string, Color)>();

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Fil du live").AddComponent<LiveFeed>();
            LiveLink.OnMessage += Instance.Handle;
            Mode = Settings.LiveFeedMode;
        }

        public static void Add(Viewer v, string text, Color c, bool gift = false)
        {
            Lines.Add(new Line { V = v, Who = v.Name, Text = text ?? "", Col = c, Time = Time.time, Gift = gift });
            while (Lines.Count > 60) Lines.RemoveAt(0);
            Version++;
        }

        public static void Alert(Viewer v, string big, string small, Color c)
        {
            if (!Alerts || Instance == null) return;
            if (Instance._alerts.Count < 6) Instance._alerts.Enqueue((v, big, small, c));
        }

        void Handle(LiveMsg m)
        {
            var v = Viewer.From(m);
            switch (m.t)
            {
                case "chat": CommentCount++; Add(v, m.m, Color.white); break;
                case "gift":
                    GiftCount += Mathf.Max(1, m.c);
                    if (ShowGifts) Add(v, "★ " + m.g + (m.c > 1 ? " x" + m.c : ""), CGift, true);
                    break;
                case "like":
                    LikeTotal = Mathf.Max(LikeTotal + Mathf.Max(1, m.c), m.total);
                    if (ShowLikes) Add(v, "♥ " + Mathf.Max(1, m.c) + " like" + (m.c > 1 ? "s" : ""), CFollow);
                    break;
                case "follow": if (ShowFollows) Add(v, "s'abonne !", CFollow); break;
                case "share": if (ShowFollows) Add(v, "partage le live !", CFollow); break;
                case "join": if (ShowJoins) Add(v, "arrive", CJoin); break;
                case "sub": Add(v, "★ rejoint le fan club", CGift, true); break;
            }
        }

        // ───────────── affichage ─────────────
        Panel BuildPanel(string name, float width, float rowH, int rows, float text)
        {
            var p = new Panel { Root = new GameObject(name).transform, RowH = rowH, Width = width };
            float h = rowH * rows + rowH * 1.9f;
            UI.VRUI.Quad(p.Root, "Bord", Vector2.zero, new Vector2(width + 0.004f, h + 0.004f), new Color(1f, 0.2f, 0.45f), -0.3f);
            UI.VRUI.Quad(p.Root, "Fond", Vector2.zero, new Vector2(width, h), LiveAvatars.Background, 0f);
            float top = h / 2f - rowH * 0.6f;
            p.Head = UI.VRUI.Label(p.Root, "", new Vector2(-width / 2f + rowH * 0.3f, top), text * 0.95f, new Color(1f, 0.35f, 0.55f));
            for (int i = 0; i < rows; i++)
            {
                float y = top - rowH * (i + 1.7f);
                var bar = UI.VRUI.Quad(p.Root, "Ligne", new Vector2(0f, y), new Vector2(width - rowH * 0.3f, rowH * 0.92f), new Color(0.35f, 0.27f, 0.08f), 0.2f);
                var photo = UI.VRUI.Quad(p.Root, "Photo", new Vector2(-width / 2f + rowH * 0.62f, y), new Vector2(rowH * 0.86f, rowH * 0.86f), Color.white, 1f);
                var nm = UI.VRUI.Label(p.Root, "", new Vector2(-width / 2f + rowH * 1.2f, y + rowH * 0.2f), text * 0.85f, CName);
                var tx = UI.VRUI.Label(p.Root, "", new Vector2(-width / 2f + rowH * 1.2f, y - rowH * 0.2f), text, Color.white);
                p.Rows.Add((photo, nm, tx, bar));
            }
            return p;
        }

        void Fill(Panel p, int maxLines, int wrap)
        {
            int n = Mathf.Min(Mathf.Min(maxLines, p.Rows.Count), Lines.Count);
            int start = Lines.Count - n;
            for (int i = 0; i < p.Rows.Count; i++)
            {
                var row = p.Rows[i];
                bool on = i < n;
                if (row.photo.gameObject.activeSelf != on) { row.photo.gameObject.SetActive(on); row.name.gameObject.SetActive(on); row.text.gameObject.SetActive(on); }
                row.bar.gameObject.SetActive(on && Lines[start + i].Gift);
                if (!on) continue;
                var l = Lines[start + i];
                var photo = row.photo;
                photo.enabled = LiveRules.Cfg.showPhotos;
                photo.sharedMaterial = LiveAvatars.Get(l.V, m => { if (photo != null) photo.sharedMaterial = m; });
                row.name.text = Short(l.Who, 22);
                row.name.color = l.Gift ? CGift : CName;
                row.text.text = Short(l.Text, wrap);
                row.text.color = l.Col;
            }
            if (Lines.Count == 0 && p.Rows.Count > 0)
            {
                var r0 = p.Rows[0];
                r0.text.gameObject.SetActive(true); r0.text.text = "En attente des commentaires…"; r0.text.color = new Color(0.55f, 0.6f, 0.7f);
            }
        }

        static string Short(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length > n ? s.Substring(0, n - 1) + "…" : s;

        void Build()
        {
            _wrist = BuildPanel("Écran live (montre)", 0.16f, 0.0145f, 9, 0.00095f);
            _hud = BuildPanel("Écran live (vue)", 0.38f, 0.031f, 8, 0.0021f);
            _alert = new GameObject("Alerte live").transform;
            UI.VRUI.Quad(_alert, "Fond", new Vector2(0.12f, -0.02f), new Vector2(1.3f, 0.4f), new Color(0.02f, 0.025f, 0.04f, 1f), -0.2f);
            UI.VRUI.Quad(_alert, "Liseré", new Vector2(0.12f, -0.225f), new Vector2(1.3f, 0.012f), new Color(1f, 0.2f, 0.45f), -0.1f);
            _alertPhoto = UI.VRUI.Quad(_alert, "Photo", new Vector2(-0.38f, -0.02f), new Vector2(0.32f, 0.32f), Color.white, 0.5f);
            _alertTxt = WristDisplay.MakeText(_alert, "Titre", 0.017f, CGift, TextAnchor.MiddleLeft);
            _alertTxt.transform.localPosition = new Vector3(-0.19f, 0.05f, -0.002f);
            _alertSub = WristDisplay.MakeText(_alert, "Sous-titre", 0.0095f, Color.white, TextAnchor.MiddleLeft);
            _alertSub.transform.localPosition = new Vector3(-0.19f, -0.09f, -0.002f);
            _alert.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            if (_wrist == null) Build();
            bool active = Settings.LiveEnabled && (LiveLink.Connected || Lines.Count > 0);
            string head = (LiveLink.Connected ? "● LIVE" : "○ hors ligne") + "   ♥ " + LikeTotal + "   ★ " + GiftCount + (LiveActions.Paused ? "   ⏸ pause" : "") + LikeGoal();

            var wd = WristDisplay.Instance;
            bool onWrist = active && Mode == 0 && wd != null && wd.Screen != null && Settings.ShowWrist;
            if (_wrist.Root.gameObject.activeSelf != onWrist) _wrist.Root.gameObject.SetActive(onWrist);
            if (onWrist)
            {
                var s = wd.Screen;
                var up = s.up;
                float h = (_wrist.RowH * 10.9f) * Size;
                var pos = s.position + up * (0.031f + h / 2f) + (rig.Head.position - s.position).normalized * 0.012f;
                _wrist.Root.position = pos;
                var fwd = (pos - rig.Head.position).normalized;
                var u = Vector3.ProjectOnPlane(up, fwd);
                _wrist.Root.rotation = Quaternion.LookRotation(fwd, u.sqrMagnitude > 0.01f ? u : Vector3.up);
                _wrist.Root.localScale = Vector3.one * Size;
                if (_wrist.Shown != Version) { Fill(_wrist, MaxLines, 40); _wrist.Shown = Version; }
                if (_wrist.Head.text != head) _wrist.Head.text = head;
            }

            bool hud = active && Mode == 1;
            if (_hud.Root.gameObject.activeSelf != hud) _hud.Root.gameObject.SetActive(hud);
            if (hud)
            {
                var hd = rig.Head;
                var target = hd.position + hd.forward * 0.9f - hd.right * 0.3f - hd.up * 0.16f;
                _hud.Root.position = Vector3.Lerp(_hud.Root.position, target, Time.unscaledDeltaTime * 5f);
                _hud.Root.rotation = Quaternion.Slerp(_hud.Root.rotation, Quaternion.LookRotation(_hud.Root.position - hd.position, Vector3.up), Time.unscaledDeltaTime * 6f);
                _hud.Root.localScale = Vector3.one * Size;
                if (_hud.Shown != Version) { Fill(_hud, MaxLines, 44); _hud.Shown = Version; }
                if (_hud.Head.text != head) _hud.Head.text = head;
            }

            // Alertes (remerciements) avec la photo du spectateur
            if (Time.unscaledTime > _alertUntil && _alerts.Count > 0)
            {
                var a = _alerts.Dequeue();
                _alertTxt.text = Short(a.big, 20); _alertTxt.color = a.c;
                _alertSub.text = Short(a.small, 38);
                var ph = _alertPhoto;
                ph.sharedMaterial = LiveAvatars.Get(a.v, m => { if (ph != null) ph.sharedMaterial = m; });
                _alertUntil = Time.unscaledTime + Mathf.Clamp(LiveRules.Cfg.alertSeconds, 1.5f, 10f);
                _alertLen = Mathf.Clamp(LiveRules.Cfg.alertSeconds, 1.5f, 10f);
                var hd = rig.Head;
                var f = hd.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                _alert.position = hd.position + f * 2.2f + Vector3.up * 0.4f;
                _alert.rotation = Quaternion.LookRotation(f, Vector3.up);
                _alert.gameObject.SetActive(true);
                if (LiveRules.Cfg.alertSound) Sfx.Play2D("ui/open", 0.5f, 1.3f);
            }
            if (_alert.gameObject.activeSelf)
            {
                float left = _alertUntil - Time.unscaledTime;
                if (left <= 0f) _alert.gameObject.SetActive(false);
                else _alert.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, Mathf.Clamp01((_alertLen - left) / 0.25f)) * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.015f);
            }
        }
    }
}
