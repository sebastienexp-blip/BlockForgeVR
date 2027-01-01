using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>Onglet « Succès » de la montre : progression de tous les objectifs, par catégorie.</summary>
    public sealed partial class WatchMenu
    {
        void BuildAchievements()
        {
            float y = S / 2f - 0.078f;
            var cats = Achievements.Cats;
            float bw = (S - 0.02f - Gap * (cats.Length - 1)) / cats.Length;
            for (int i = 0; i < cats.Length; i++)
            {
                int idx = i;
                VRUI.Button(_root, cats[i], new Vector2(-S / 2f + 0.01f + bw / 2f + i * (bw + Gap), y), new Vector2(bw, 0.034f),
                    () => { _sub = idx; _page = 0; Rebuild(); }, i == _sub ? VRUI.Accent : TabOff, 0.0018f);
            }
            y -= 0.034f;
            VRUI.Label(_root, Achievements.DoneCount + " / " + Achievements.All.Count + " succès débloqués", new Vector2(0, y), 0.0024f, Gold, TextAnchor.MiddleCenter);
            y -= 0.03f;
            var list = new System.Collections.Generic.List<Achievements.Def>();
            foreach (var d in Achievements.All) if (d.Cat == cats[Mathf.Clamp(_sub, 0, cats.Length - 1)]) list.Add(d);
            const int per = 7;
            int pages = Mathf.Max(1, (list.Count + per - 1) / per);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            float rowH = 0.043f, w = S - 0.03f;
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
    }
}
