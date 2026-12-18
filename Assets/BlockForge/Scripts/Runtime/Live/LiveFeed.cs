using System.Collections.Generic;
using System.Text;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>
    /// Fil du live : commentaires, cadeaux, likes, abonnements, arrivées. Affiché sur un écran au-dessus de la montre
    /// (lever le poignet pour lire), ou devant les yeux, ou masqué — réglable depuis Termux et depuis la montre.
    /// Les remerciements et alertes apparaissent en grand devant le joueur (visibles par les spectateurs du live).
    /// </summary>
    public sealed class LiveFeed : MonoBehaviour
    {
        public static LiveFeed Instance { get; private set; }

        public struct Line { public string Who, Text; public Color Col; public float Time; public bool Gift; }
        public static readonly List<Line> Lines = new List<Line>();
        public static int Version;

        // configuration (envoyée par le pont, sinon valeurs locales)
        public static int Mode;            // 0 montre, 1 devant les yeux, 2 masqué
        public static int MaxLines = 9;
        public static bool ShowLikes = false, ShowJoins = true, ShowGifts = true, ShowFollows = true, Alerts = true, Tags = true;
        public static float Size = 1f;
        public static int LikeTotal, GiftCount, CommentCount;

        static readonly Color CName = new Color(0.45f, 0.8f, 1f);
        static readonly Color CGift = new Color(1f, 0.8f, 0.25f);
        static readonly Color CFollow = new Color(1f, 0.45f, 0.7f);
        static readonly Color CJoin = new Color(0.6f, 0.65f, 0.75f);
        static readonly Color CAct = new Color(0.55f, 1f, 0.55f);

        Transform _panel, _hud;
        TextMesh _txt, _hudTxt, _head, _hudHead;
        int _shown = -1;
        // alerte plein écran
        Transform _alert;
        TextMesh _alertTxt, _alertSub;
        float _alertUntil;
        readonly Queue<(string big, string small, Color c)> _alerts = new Queue<(string, string, Color)>();

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Fil du live").AddComponent<LiveFeed>();
            LiveLink.OnMessage += Instance.Handle;
            Mode = Settings.LiveFeedMode;
        }

        public static void Add(string who, string text, Color c, bool gift = false)
        {
            Lines.Add(new Line { Who = who ?? "", Text = text ?? "", Col = c, Time = Time.time, Gift = gift });
            while (Lines.Count > 60) Lines.RemoveAt(0);
            Version++;
        }

        public static void Alert(string big, string small, Color c)
        {
            if (!Alerts || Instance == null) return;
            if (Instance._alerts.Count < 6) Instance._alerts.Enqueue((big, small, c));
        }

        void Handle(LiveMsg m)
        {
            string who = string.IsNullOrEmpty(m.n) ? m.u : m.n;
            switch (m.t)
            {
                case "chat":
                    CommentCount++;
                    Add(who, m.m, Color.white);
                    break;
                case "gift":
                    GiftCount += Mathf.Max(1, m.c);
                    if (ShowGifts) Add(who, "★ " + m.g + (m.c > 1 ? " x" + m.c : ""), CGift, true);
                    break;
                case "like":
                    LikeTotal = Mathf.Max(LikeTotal + Mathf.Max(1, m.c), m.total);
                    if (ShowLikes) Add(who, "♥ " + Mathf.Max(1, m.c) + " like" + (m.c > 1 ? "s" : ""), CFollow);
                    break;
                case "follow":
                    if (ShowFollows) Add(who, "s'abonne !", CFollow);
                    break;
                case "share":
                    if (ShowFollows) Add(who, "partage le live !", CFollow);
                    break;
                case "join":
                    if (ShowJoins) Add(who, "arrive", CJoin);
                    break;
                case "sub":
                    Add(who, "★ abonné(e) au fan club", CGift, true);
                    break;
                case "msg":
                    Add(string.IsNullOrEmpty(who) ? "Live" : who, m.x, ParseCol(m.col, CAct));
                    break;
                case "cfg":
                    Mode = Mathf.Clamp(m.feed, 0, 2);
                    MaxLines = Mathf.Clamp(m.lines <= 0 ? 9 : m.lines, 3, 16);
                    ShowLikes = m.likes; ShowJoins = m.joins; ShowGifts = m.gifts; ShowFollows = m.follows;
                    Tags = m.tags; Alerts = m.alerts;
                    Size = m.size <= 0f ? 1f : Mathf.Clamp(m.size, 0.6f, 2f);
                    LiveActions.Paused = m.paused;
                    LiveActions.MaxNpc = m.maxNpc <= 0 ? 25 : m.maxNpc;
                    _shown = -1;
                    break;
            }
        }

        public static Color ParseCol(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c)) return c;
            return fallback;
        }

        // ───────────── affichage ─────────────
        void Build()
        {
            // Écran au-dessus de la montre
            _panel = new GameObject("Écran live (montre)").transform;
            UI.VRUI.Quad(_panel, "Fond", Vector2.zero, new Vector2(0.15f, 0.105f), new Color(0.02f, 0.025f, 0.04f, 1f), 0f);
            UI.VRUI.Quad(_panel, "Bord", Vector2.zero, new Vector2(0.154f, 0.109f), new Color(1f, 0.2f, 0.45f), -0.3f);
            _head = UI.VRUI.Label(_panel, "", new Vector2(-0.071f, 0.046f), 0.0011f, new Color(1f, 0.35f, 0.55f));
            _txt = UI.VRUI.Label(_panel, "", new Vector2(-0.071f, 0.039f), 0.00105f, Color.white, TextAnchor.UpperLeft);
            _txt.richText = true; _txt.lineSpacing = 1.05f;
            // Version « devant les yeux »
            _hud = new GameObject("Écran live (vue)").transform;
            UI.VRUI.Quad(_hud, "Fond", Vector2.zero, new Vector2(0.36f, 0.25f), new Color(0.02f, 0.025f, 0.04f, 0.85f), 0f);
            _hudHead = UI.VRUI.Label(_hud, "", new Vector2(-0.17f, 0.11f), 0.0024f, new Color(1f, 0.35f, 0.55f));
            _hudTxt = UI.VRUI.Label(_hud, "", new Vector2(-0.17f, 0.094f), 0.0023f, Color.white, TextAnchor.UpperLeft);
            _hudTxt.richText = true;
            // Alerte (remerciement en grand)
            _alert = new GameObject("Alerte live").transform;
            _alertTxt = WristDisplay.MakeText(_alert, "Titre", 0.012f, CGift, TextAnchor.MiddleCenter);
            _alertTxt.alignment = TextAlignment.Center;
            _alertSub = WristDisplay.MakeText(_alert, "Sous-titre", 0.007f, Color.white, TextAnchor.MiddleCenter);
            _alertSub.alignment = TextAlignment.Center;
            _alertSub.transform.localPosition = new Vector3(0f, -0.11f, 0f);
            _alert.gameObject.SetActive(false);
        }

        string Compose(int maxLines, int wrap)
        {
            var sb = new StringBuilder();
            int start = Mathf.Max(0, Lines.Count - maxLines);
            for (int i = start; i < Lines.Count; i++)
            {
                var l = Lines[i];
                string who = Short(l.Who, 16);
                string txt = Short(l.Text, wrap);
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(l.Gift ? CGift : CName)).Append('>').Append(Clean(who)).Append("</color> ");
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(l.Col)).Append('>').Append(Clean(txt)).Append("</color>");
                if (i < Lines.Count - 1) sb.Append('\n');
            }
            if (Lines.Count == 0) sb.Append("<color=#8890a0>En attente des commentaires…</color>");
            return sb.ToString();
        }

        static string Clean(string s) => (s ?? "").Replace("<", "‹").Replace(">", "›");
        static string Short(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length > n ? s.Substring(0, n - 1) + "…" : s;

        void LateUpdate()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            if (_panel == null) Build();
            bool active = Settings.LiveEnabled && (LiveLink.Connected || Lines.Count > 0);
            string head = (LiveLink.Connected ? "● LIVE" : "○ hors ligne") + "   ♥ " + LikeTotal + "   ★ " + GiftCount + (LiveActions.Paused ? "   ⏸ actions en pause" : "");

            // Montre
            var wd = WristDisplay.Instance;
            bool onWrist = active && Mode == 0 && wd != null && wd.Screen != null && Settings.ShowWrist;
            if (_panel.gameObject.activeSelf != onWrist) _panel.gameObject.SetActive(onWrist);
            if (onWrist)
            {
                var s = wd.Screen;
                // Au-dessus de l'écran de la montre, légèrement incliné vers les yeux
                var up = s.up;
                var pos = s.position + up * (0.029f + 0.06f * Size) + (rig.Head.position - s.position).normalized * 0.01f;
                _panel.position = pos;
                var toEye = rig.Head.position - pos;
                var fwd = -toEye.normalized;
                _panel.rotation = Quaternion.LookRotation(fwd, Vector3.ProjectOnPlane(up, fwd).sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(up, fwd) : Vector3.up);
                _panel.localScale = Vector3.one * Size;
                if (_shown != Version) { _txt.text = Compose(MaxLines, 34); _shown = Version; }
                if (_head.text != head) _head.text = head;
            }

            // Devant les yeux (bas gauche du champ de vision, suit la tête en douceur)
            bool hud = active && Mode == 1;
            if (_hud.gameObject.activeSelf != hud) _hud.gameObject.SetActive(hud);
            if (hud)
            {
                var h = rig.Head;
                var target = h.position + h.forward * 0.9f - h.right * 0.32f - h.up * 0.2f;
                _hud.position = Vector3.Lerp(_hud.position, target, Time.unscaledDeltaTime * 5f);
                _hud.rotation = Quaternion.Slerp(_hud.rotation, Quaternion.LookRotation(_hud.position - h.position, Vector3.up), Time.unscaledDeltaTime * 6f);
                _hud.localScale = Vector3.one * Size;
                if (_shown != Version + 100000) { _hudTxt.text = Compose(MaxLines, 40); _shown = Version + 100000; }
                if (_hudHead.text != head) _hudHead.text = head;
            }

            // Alertes
            if (Time.unscaledTime > _alertUntil && _alerts.Count > 0)
            {
                var a = _alerts.Dequeue();
                _alertTxt.text = Short(a.big, 34); _alertTxt.color = a.c;
                _alertSub.text = Short(a.small, 48);
                _alertUntil = Time.unscaledTime + 3.2f;
                var h = rig.Head;
                var f = h.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                _alert.position = h.position + f * 2.2f + Vector3.up * 0.35f;
                _alert.rotation = Quaternion.LookRotation(f, Vector3.up);
                _alert.gameObject.SetActive(true);
                Sfx.Play2D("ui/open", 0.5f, 1.3f);
            }
            if (_alert.gameObject.activeSelf)
            {
                float left = _alertUntil - Time.unscaledTime;
                if (left <= 0f) _alert.gameObject.SetActive(false);
                else
                {
                    float k = Mathf.Clamp01((3.2f - left) / 0.25f);
                    _alert.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, k) * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.02f);
                }
            }
        }
    }
}
