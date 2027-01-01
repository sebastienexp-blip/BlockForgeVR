using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>Onglet « Succès » de la montre : progression de tous les objectifs, par catégorie.</summary>
    public sealed partial class WatchMenu
    {
        void BuildAchievements()
        {
            float y = S / 2f - 0.078f;
            var cats = new string[Achievements.Cats.Length + 1]; cats[0] = "Missions"; Achievements.Cats.CopyTo(cats, 1);
            float bw = (S - 0.02f - Gap * (cats.Length - 1)) / cats.Length;
            for (int i = 0; i < cats.Length; i++)
            {
                int idx = i;
                VRUI.Button(_root, cats[i], new Vector2(-S / 2f + 0.01f + bw / 2f + i * (bw + Gap), y), new Vector2(bw, 0.034f),
                    () => { _sub = idx; _page = 0; Rebuild(); }, i == _sub ? VRUI.Accent : TabOff, 0.0018f);
            }
            y -= 0.034f;
            if (_sub <= 0) { BuildMissions(y); return; }
            VRUI.Label(_root, Achievements.DoneCount + " / " + Achievements.All.Count + " succès débloqués", new Vector2(0, y), 0.0024f, Gold, TextAnchor.MiddleCenter);
            y -= 0.03f;
            var list = new System.Collections.Generic.List<Achievements.Def>();
            foreach (var d in Achievements.All) if (d.Cat == cats[Mathf.Clamp(_sub, 0, cats.Length - 1)]) list.Add(d);
            const int per = 7;
            int pages = Mathf.Max(1, (list.Count + per - 1) / per);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            float rowH = 0.0395f, w = S - 0.03f;
            for (int k = 0; k < per; k++)
            {
                int i = _page * per + k; if (i >= list.Count) break;
                var d = list[i];
                bool done = Achievements.Done(d.Id);
                int pr = Mathf.Min(Achievements.Progress(d), d.Goal);
                var c = new Vector2(0, y - k * rowH);
                VRUI.Quad(_root, "Ligne", c, new Vector2(w, rowH - 0.005f), done ? new Color(0.25f, 0.2f, 0.06f) : new Color(0.1f, 0.11f, 0.15f), 0.2f);
                VRUI.Label(_root, done ? "★" : "☆", new Vector2(-w / 2f + 0.014f, c.y), 0.0036f, done ? Gold : VRUI.TextDim, TextAnchor.MiddleCenter);
                VRUI.Label(_root, d.Name, new Vector2(-w / 2f + 0.03f, c.y + 0.008f), 0.0022f, done ? Gold : VRUI.Text);
                VRUI.Label(_root, d.Info, new Vector2(-w / 2f + 0.03f, c.y - 0.009f), 0.0016f, VRUI.TextDim);
                // barre de progression
                float bwid = 0.1f, bx = w / 2f - 0.01f - bwid / 2f;
                VRUI.Quad(_root, "Barre", new Vector2(bx, c.y - 0.006f), new Vector2(bwid, 0.008f), new Color(0.05f, 0.05f, 0.07f), 0.4f);
                float f = (float)pr / d.Goal;
                if (f > 0f) VRUI.Quad(_root, "Plein", new Vector2(bx - bwid / 2f + bwid * f / 2f, c.y - 0.006f), new Vector2(bwid * f, 0.008f), done ? Gold : VRUI.Accent, 0.6f);
                VRUI.Label(_root, pr + " / " + d.Goal, new Vector2(bx, c.y + 0.009f), 0.0017f, VRUI.TextDim, TextAnchor.MiddleCenter);
            }
            Footer(null, pages, list.Count);
        }

        void BuildMissions(float y)
        {
            float w = S - 0.03f; VRUI.Label(_root, Credits.Value + " ◆ crédits   ·   " + Scanner.Count + " espèces dans l'encyclopédie", new Vector2(0, y), 0.0026f, new Color(0.55f, 0.95f, 1f), TextAnchor.MiddleCenter); y -= 0.026f;
            void Row(float cy, float h, Missions.M m, int pr, bool done, Color c)
            {
                VRUI.Quad(_root, "Ligne", new Vector2(0, cy), new Vector2(w, h), done ? new Color(0.08f, 0.22f, 0.15f) : new Color(0.1f, 0.11f, 0.15f), 0.2f); VRUI.Quad(_root, "Bord", new Vector2(-w / 2f + 0.003f, cy), new Vector2(0.004f, h - 0.006f), c, 0.5f);
                VRUI.Label(_root, (done ? "✓ " : "") + m.Title, new Vector2(-w / 2f + 0.014f, cy + h * 0.22f), 0.0025f, done ? new Color(0.5f, 1f, 0.7f) : VRUI.Text); VRUI.Label(_root, m.Info, new Vector2(-w / 2f + 0.014f, cy - h * 0.2f), 0.0017f, VRUI.TextDim);
                float bw2 = 0.075f, bx = w / 2f - 0.012f - bw2 / 2f, f = Mathf.Clamp01(pr / (float)m.Goal); VRUI.Label(_root, "+" + m.Pay + " ◆", new Vector2(bx, cy + h * 0.24f), 0.0023f, Gold, TextAnchor.MiddleCenter); VRUI.Quad(_root, "Barre", new Vector2(bx, cy - h * 0.16f), new Vector2(bw2, 0.007f), new Color(0.05f, 0.05f, 0.07f), 0.4f); if (f > 0.02f) VRUI.Quad(_root, "Plein", new Vector2(bx - bw2 / 2f + bw2 * f / 2f, cy - h * 0.16f), new Vector2(bw2 * f, 0.007f), c, 0.6f); VRUI.Label(_root, pr + " / " + m.Goal, new Vector2(bx, cy - h * 0.36f), 0.0015f, VRUI.TextDim, TextAnchor.MiddleCenter);
            }
            VRUI.Label(_root, "AVENTURE  ·  étape " + Mathf.Min(Missions.Step + 1, Missions.Story.Length) + " sur " + Missions.Story.Length, new Vector2(-w / 2f, y), 0.002f, Gold); y -= 0.036f;
            var cur = Missions.Current; var blue = new Color(0.35f, 0.75f, 1f); if (cur != null) Row(y, 0.05f, cur, Missions.Progress, false, Gold); else VRUI.Label(_root, "Aventure terminée, bravo !", new Vector2(0, y), 0.003f, Gold, TextAnchor.MiddleCenter);
            y -= 0.037f; if (Missions.Step + 1 < Missions.Story.Length) VRUI.Label(_root, "Ensuite : " + Missions.Story[Missions.Step + 1].Title, new Vector2(-w / 2f, y), 0.0018f, VRUI.TextDim); y -= 0.026f;
            VRUI.Label(_root, "MISSIONS DU JOUR  ·  renouvelées à minuit", new Vector2(-w / 2f, y), 0.002f, blue); y -= 0.034f;
            for (int i = 0; i < 3; i++) { var m = Missions.Daily(i, out int p, out bool done); Row(y - i * 0.05f, 0.045f, m, p, done, blue); }
        }
    }
}
