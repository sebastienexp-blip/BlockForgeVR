using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.UI;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>
    /// Événements du live, affichés sur un grand écran flottant bien visible dans le stream :
    /// • VOTE DU CHAT : 3 actions au hasard, les spectateurs écrivent 1, 2 ou 3 ; la gagnante se déclenche.
    ///   Lancé depuis la montre, ou automatiquement toutes les N minutes.
    /// • OBJECTIF DE PIÈCES : une barre qui se remplit avec les cadeaux ; au bout, une grosse action pour tout le monde.
    /// </summary>
    public sealed class LiveEvents : MonoBehaviour
    {
        public static LiveEvents Instance { get; private set; }

        // Vote en cours
        public static bool Voting => Instance != null && Instance._voteEnd > 0f;
        readonly LiveAct[] _options = new LiveAct[4];
        readonly int[] _votes = new int[4];
        readonly HashSet<string> _voters = new HashSet<string>();
        int _optCount;
        float _voteEnd, _nextAuto = -1f;

        // Objectif de pièces
        public static long GoalCoins;   // pièces accumulées vers l'objectif en cours
        static int _goalsReached;

        Transform _screen;
        TextMesh _title, _sub;
        readonly TextMesh[] _optText = new TextMesh[4];
        readonly Transform[] _bars = new Transform[4];
        readonly GameObject[] _rows = new GameObject[4];
        float _nextText;
        Transform _goalFill;
        TextMesh _goalText;
        GameObject _votePart, _goalPart;
        Vector3 _pos; bool _placed;

        /// <summary>Actions proposées au vote (spectaculaires, sans rien casser de grave).</summary>
        static readonly LiveAct[] VotePool =
        {
            LiveAct.Tornade, LiveAct.PluieOr, LiveAct.Fete, LiveAct.Zoo, LiveAct.Invasion, LiveAct.GraviteInversee, LiveAct.Levitation,
            LiveAct.Maison, LiveAct.Pyramide, LiveAct.ArbreGeant, LiveAct.PluieBallons, LiveAct.Confettis, LiveAct.Eclipse, LiveAct.Boss,
            LiveAct.Meteores, LiveAct.FeuArtifice, LiveAct.PluieZombies, LiveAct.Troupeau, LiveAct.SuperSaut, LiveAct.Vitesse, LiveAct.Glissade,
            LiveAct.Coffre, LiveAct.PluieNourriture, LiveAct.TrouNoir, LiveAct.Seisme, LiveAct.ArmeeAllies, LiveAct.Piscine, LiveAct.FrappeAerienne
        };

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Événements du live").AddComponent<LiveEvents>();
        }

        void Start() { BuildScreen(); }

        // ───────── Vote ─────────
        public static void StartVote()
        {
            if (Instance == null) return;
            Instance.BeginVote();
        }

        void BeginVote()
        {
            var cfg = LiveRules.Cfg;
            _optCount = Mathf.Clamp(cfg.voteOptions, 2, 4);
            var pool = new List<LiveAct>(VotePool);
            for (int i = 0; i < _optCount; i++) { int k = Random.Range(0, pool.Count); _options[i] = pool[k]; pool.RemoveAt(k); _votes[i] = 0; }
            _voters.Clear();
            _voteEnd = Time.unscaledTime + Mathf.Clamp(cfg.voteSeconds, 10f, 120f);
            LiveFeed.Add(new Viewer("Vote", "vote", ""), "VOTE ! Écrivez 1, 2" + (_optCount > 2 ? ", 3" : "") + (_optCount > 3 ? " ou 4" : "") + " dans le chat", new Color(1f, 0.8f, 0.3f));
            Sfx.Play2D("ui/open", 0.8f, 0.9f);
            _placed = false;
        }

        public static void StopVote() { if (Instance != null) Instance._voteEnd = 0f; }

        /// <summary>Un commentaire : compte le vote (une voix par spectateur).</summary>
        public static bool OnChat(Viewer who, string text)
        {
            if (!Voting || string.IsNullOrEmpty(text)) return false;
            var t = text.Trim().TrimStart('!', '#').Trim();
            if (t.Length == 0 || t.Length > 3) return false;
            if (!int.TryParse(t, out int n) || n < 1 || n > Instance._optCount) return false;
            string id = string.IsNullOrEmpty(who.Id) ? who.Name : who.Id;
            if (!Instance._voters.Add(id ?? "?")) return true;
            Instance._votes[n - 1]++;
            return true;
        }

        void EndVote()
        {
            _voteEnd = 0f;
            int best = 0, total = 0;
            for (int i = 0; i < _optCount; i++) { total += _votes[i]; if (_votes[i] > _votes[best] || (_votes[i] == _votes[best] && Random.value < 0.5f)) best = i; }
            var act = _options[best];
            var r = new LiveRule { act = act, count = act == LiveAct.Boss ? 1 : 3, power = 1.2f, duration = 20f, announce = true, tag = true };
            var chat = new Viewer("Le chat a voté", "vote", "");
            LiveActions.Enqueue(r, chat, 1, total + " voix");
            LiveFeed.Add(chat, LiveRules.ActNames[(int)act] + " gagne (" + _votes[best] + "/" + total + " voix)", new Color(1f, 0.8f, 0.3f));
            Sfx.Cheer();
            Achievements.Add("vote");
            _nextAuto = LiveRules.Cfg.voteEvery > 0 ? Time.unscaledTime + LiveRules.Cfg.voteEvery * 60f : -1f;
        }

        // ───────── Objectif de pièces ─────────
        public static void OnGift(Viewer who, int coins)
        {
            var cfg = LiveRules.Cfg;
            if (cfg.goalCoins <= 0 || coins <= 0) return;
            GoalCoins += coins;
            for (int guard = 0; guard < 5 && cfg.goalCoins > 0 && GoalCoins >= cfg.goalCoins; guard++)
            {
                GoalCoins -= cfg.goalCoins;
                _goalsReached++;
                var act = (LiveAct)Mathf.Clamp(cfg.goalAct, 0, (int)LiveAct.Count - 1);
                var r = new LiveRule { act = act, count = 5, power = 1.5f, duration = 30f, announce = true, tag = true };
                var all = new Viewer("OBJECTIF ATTEINT", "goal", "");
                LiveActions.Enqueue(r, all, 1, "objectif de " + cfg.goalCoins + " pièces");
                LiveFeed.Add(all, "Objectif n°" + _goalsReached + " atteint ! → " + LiveRules.ActNames[(int)act], new Color(1f, 0.85f, 0.2f));
                Sfx.Cheer();
                for (int i = 0; i < 6; i++) Items.Rocket.Launch(VRRig.Instance.transform.position + Random.insideUnitSphere * 4f + Vector3.up, Vector3.up + Random.insideUnitSphere * 0.3f, Color.HSVToRGB(Random.value, 0.8f, 1f));
                if (!cfg.goalRepeat) { cfg.goalCoins = 0; LiveRules.Save(); }
            }
        }

        // ───────── Écran ─────────
        void BuildScreen()
        {
            _screen = new GameObject("Écran géant").transform;
            _screen.SetParent(transform, false);
            _votePart = new GameObject("Vote"); _votePart.transform.SetParent(_screen, false);
            var vp = _votePart.transform;
            VRUI.Quad(vp, "Cadre", Vector2.zero, new Vector2(1.66f, 0.98f), new Color(0.95f, 0.75f, 0.2f), -2f);
            VRUI.Quad(vp, "Fond", Vector2.zero, new Vector2(1.63f, 0.95f), new Color(0.05f, 0.05f, 0.09f), 0f);
            _title = VRUI.Label(vp, "VOTE DU CHAT", new Vector2(0, 0.385f), 0.015f, new Color(1f, 0.82f, 0.3f), TextAnchor.MiddleCenter);
            _sub = VRUI.Label(vp, "", new Vector2(0, 0.295f), 0.0092f, new Color(0.85f, 0.88f, 1f), TextAnchor.MiddleCenter);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.17f - i * 0.15f;
                _rows[i] = new GameObject("Ligne " + (i + 1)); _rows[i].transform.SetParent(vp, false); var rw = _rows[i].transform;
                VRUI.Quad(rw, "Case", new Vector2(0, y), new Vector2(1.5f, 0.12f), new Color(0.14f, 0.13f, 0.2f), 0.2f);
                _bars[i] = VRUI.Quad(rw, "Barre", new Vector2(-0.75f, y), new Vector2(0.01f, 0.12f), Color.HSVToRGB(i * 0.22f + 0.55f, 0.6f, 0.75f), 0.4f).transform;
                VRUI.Label(rw, (i + 1).ToString(), new Vector2(-0.69f, y), 0.015f, Color.white, TextAnchor.MiddleCenter, 2f);
                _optText[i] = VRUI.Label(rw, "", new Vector2(-0.61f, y), 0.0115f, Color.white, TextAnchor.MiddleLeft, 2f);
            }
            _goalPart = new GameObject("Objectif"); _goalPart.transform.SetParent(_screen, false);
            var gp = _goalPart.transform;
            VRUI.Quad(gp, "Fond", new Vector2(0, -0.58f), new Vector2(1.66f, 0.2f), new Color(0.06f, 0.05f, 0.1f), 0f);
            VRUI.Quad(gp, "Cadre", new Vector2(0, -0.58f), new Vector2(1.72f, 0.26f), new Color(0.95f, 0.75f, 0.2f), -0.5f);
            VRUI.Quad(gp, "Rail", new Vector2(0, -0.61f), new Vector2(1.5f, 0.07f), new Color(0.15f, 0.13f, 0.08f), 0.2f);
            _goalFill = VRUI.Quad(gp, "Rempli", new Vector2(-0.75f, -0.61f), new Vector2(0.01f, 0.07f), new Color(1f, 0.75f, 0.15f), 0.4f).transform;
            _goalText = VRUI.Label(gp, "", new Vector2(0.02f, -0.535f), 0.0098f, Color.white, TextAnchor.MiddleCenter, 2f);
            var coin = VRUI.Quad(gp, "Pièce", new Vector2(-0.765f, -0.535f), new Vector2(0.08f, 0.08f), Color.white, 2f);
            coin.sharedMaterial = LiveBoard.CoinMat();
        }

        void Update()
        {
            var cfg = LiveRules.Cfg;
            if (_nextAuto < 0f && cfg.voteEvery > 0) _nextAuto = Time.unscaledTime + cfg.voteEvery * 60f;
            if (cfg.voteEvery <= 0) _nextAuto = -1f;
            if (!Voting && _nextAuto > 0f && Time.unscaledTime > _nextAuto && LiveLink.Connected) BeginVote();
            if (Voting && Time.unscaledTime >= _voteEnd) EndVote();

            bool goal = cfg.goalCoins > 0;
            bool show = (Voting || goal) && Settings.LiveEnabled;
            if (_screen == null) return;
            if (_screen.gameObject.activeSelf != show) _screen.gameObject.SetActive(show);
            if (!show) return;
            _votePart.SetActive(Voting);
            _goalPart.SetActive(goal);

            var rig = VRRig.Instance;
            if (rig != null)
            {
                // flotte devant, un peu à gauche et en hauteur : dans le champ du stream sans gêner
                var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                var want = rig.Head.position + Quaternion.Euler(0, -28f, 0) * f * 3.4f + Vector3.up * (Voting ? 0.9f : 1.25f);
                if (!_placed || (want - _pos).sqrMagnitude > 2.5f * 2.5f) { _pos = want; _placed = true; }
                _screen.position = Vector3.Lerp(_screen.position, _pos, Time.unscaledDeltaTime * 3f);
                var look = _screen.position - rig.Head.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f) _screen.rotation = Quaternion.Slerp(_screen.rotation, Quaternion.LookRotation(look), Time.unscaledDeltaTime * 4f);
                _screen.localScale = Vector3.one * (Voting ? 1f : 0.8f);
            }

            if (Time.unscaledTime < _nextText) return;      // textes et barres : 5 fois par seconde suffisent
            _nextText = Time.unscaledTime + 0.2f;
            if (Voting)
            {
                int total = 0; for (int i = 0; i < _optCount; i++) total += _votes[i];
                int left = Mathf.CeilToInt(_voteEnd - Time.unscaledTime);
                _sub.text = "Écris le numéro dans le chat  ·  " + left + " s  ·  " + total + " voix";
                for (int i = 0; i < 4; i++)
                {
                    bool on = i < _optCount;
                    if (_rows[i].activeSelf != on) _rows[i].SetActive(on);
                    if (!on) continue;
                    float frac = total > 0 ? (float)_votes[i] / total : 0f;
                    _optText[i].text = LiveRules.ActNames[(int)_options[i]] + "   " + Mathf.RoundToInt(frac * 100f) + "%  (" + _votes[i] + ")";
                    float wdt = Mathf.Max(0.01f, 1.5f * frac);
                    _bars[i].localScale = new Vector3(wdt, _bars[i].localScale.y, 1f);
                    _bars[i].localPosition = new Vector3(-0.75f + wdt / 2f, _bars[i].localPosition.y, _bars[i].localPosition.z);
                }
            }
            if (goal)
            {
                float frac = Mathf.Clamp01((float)GoalCoins / cfg.goalCoins);
                float wdt = Mathf.Max(0.01f, 1.5f * frac);
                _goalFill.localScale = new Vector3(wdt, _goalFill.localScale.y, 1f);
                _goalFill.localPosition = new Vector3(-0.75f + wdt / 2f, _goalFill.localPosition.y, _goalFill.localPosition.z);
                _goalText.text = "OBJECTIF  " + GoalCoins + " / " + cfg.goalCoins + " pièces  →  " + LiveRules.ActNames[Mathf.Clamp(cfg.goalAct, 0, (int)LiveAct.Count - 1)];
            }
        }
    }
}
