using System;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Crédits galactiques : gagnés en explorant, en minant des astéroïdes, en battant des pirates ou en mission ; dépensés à la station.</summary>
    public static class Credits
    {
        static int _v = -1;
        public static event Action<int> Changed;
        public static int Value { get { if (_v < 0) _v = PlayerPrefs.GetInt("bf_credits", 50); return _v; } }
        public static void Add(int n, Vector3? at = null)
        {
            if (n == 0) return;
            _v = Mathf.Max(0, Value + n); PlayerPrefs.SetInt("bf_credits", _v); Changed?.Invoke(n);
            if (n > 0) { Achievements.Add("credit", n); if (at.HasValue) UI.FloatText.Show(at.Value, "+" + n + " ◆", new Color(0.55f, 0.95f, 1f)); Sfx.Play2D("ui/pop", 0.5f, 1.5f); }
        }
        public static bool Spend(int n) { if (Value < n) { Sfx.Play2D("ui/close", 0.6f, 0.6f); return false; } Add(-n); return true; }
    }
}
