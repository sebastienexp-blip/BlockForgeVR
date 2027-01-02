using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.UI;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Encyclopédie vivante : en regardant un animal ou une créature extraterrestre pendant un instant, on l'analyse.
    /// Chaque nouvelle espèce est ajoutée à la collection et rapporte des crédits (davantage sur les autres planètes).
    /// </summary>
    public sealed class Scanner : MonoBehaviour
    {
        Animal _a; float _t, _next, _cool; TextMesh _m;
        public static int Count => PlayerPrefs.GetInt("bfe.n", 0);
        static bool Known(string n) => PlayerPrefs.GetInt("bfe." + n, 0) == 1;
        public static void Create() => new GameObject("Encyclopédie").AddComponent<Scanner>();

        static Vector3 Mid(Animal a) => a.transform.position + Vector3.up * (a.Sp.LegHeight + a.Sp.Body.y * 0.5f);

        void Update()
        {
            var rig = VRRig.Instance; if (rig == null || !Settings.Scan) { Hide(); return; } var h = rig.Head;
            if (Time.time > _next)
            {
                _next = Time.time + 0.12f; Animal best = null; float bk = 0.972f;
                if (!GameMenu.AnyOpen && Time.time > _cool && !rig.LeftHand.Busy && !rig.RightHand.Busy)
                    foreach (var a in Animal.All) { if (a == null || a.IsDead || a.Sp == null) continue; var d = Mid(a) - h.position; float m = d.magnitude; if (m > 16f || m < 0.5f) continue; float k = Vector3.Dot(d / m, h.forward) + a.Sp.Body.magnitude * 0.02f / Mathf.Max(1f, m * 0.3f); if (k > bk && !Known(a.Sp.Name) && !Physics.Linecast(h.position, Mid(a), Layers.WorldMask, QueryTriggerInteraction.Ignore)) { bk = k; best = a; } }
                if (best != _a) { if (best != null || _t <= 0f) { _a = best; _t = 0f; } }
                if (best == null) _t = Mathf.Max(0f, _t - 0.3f); if (best == null && _t <= 0f) _a = null;
            }
            if (_a == null || _a.IsDead) { Hide(); return; }
            float was = _t; _t += Time.deltaTime; if (_t < 0.25f) return; if (was < 0.25f) Sfx.Play2D("ui/scan", 0.22f, 1f);
            if (_m == null) { _m = WristDisplay.MakeText(null, "Analyse", 0.02f, new Color(0.5f, 0.95f, 1f), TextAnchor.MiddleCenter); _m.alignment = TextAlignment.Center; }
            float f = Mathf.Clamp01((_t - 0.25f) / 1.3f); int n = Mathf.RoundToInt(f * 12f); _m.gameObject.SetActive(true); _m.text = "<size=70>ANALYSE</size>\n" + new string('█', n) + "<color=#3a5a66>" + new string('█', 12 - n) + "</color>";
            var p = Mid(_a) + Vector3.up * (_a.Sp.Body.y * 0.5f + 0.45f + _a.Sp.Neck * 0.6f); var v = p - h.position; _m.transform.position = p; _m.transform.rotation = Quaternion.LookRotation(v); _m.transform.localScale = Vector3.one * Mathf.Clamp(v.magnitude * 0.11f, 0.3f, 1.8f);
            if (f >= 1f) { Done(_a); _a = null; _t = 0f; _cool = Time.time + 1.2f; Hide(); }
        }

        void Hide() { if (_m != null && _m.gameObject.activeSelf) _m.gameObject.SetActive(false); }

        void Done(Animal a)
        {
            var s = a.Sp; PlayerPrefs.SetInt("bfe." + s.Name, 1); PlayerPrefs.SetInt("bfe.n", Count + 1); bool alien = !Cosmos.StarSystem.Here.Home; int pay = alien ? 15 : 5; Credits.Add(pay, Mid(a) + Vector3.up * 0.6f); Achievements.Add("scan");
            string t = s.Temper == Temper.Hostile ? "Hostile" : s.Temper == Temper.Neutral ? "Méfiant" : "Paisible", hab = s.Habitat == Habitat.Air ? "volant" : s.Habitat == Habitat.Water ? "aquatique" : "terrestre"; float size = s.LegHeight + s.Body.y + s.Neck * 0.7f;
            Toast.Show(alien ? "NOUVELLE ESPÈCE EXTRATERRESTRE" : "NOUVELLE ESPÈCE", s.Name, t + ", " + hab + "  ·  hauteur " + size.ToString("0.0") + " m  ·  " + Mathf.RoundToInt(s.Weight * 45f) + " kg\nEncyclopédie : " + Count + " espèces   +" + pay + " ◆", new Color(0.5f, 0.95f, 0.85f), 4f, "●", "ui/scan_done");
        }
    }
}
