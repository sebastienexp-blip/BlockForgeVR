using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>Statistiques de la session de live : meilleurs soutiens, cadeaux, likes, actions (onglet Stats de la montre).</summary>
    public static class LiveStats
    {
        public sealed class Fan { public Viewer V; public int Gifts, Likes, Comments, Value, Actions; }

        public static readonly Dictionary<string, Fan> Fans = new Dictionary<string, Fan>();
        public static readonly Dictionary<string, int> GiftsByName = new Dictionary<string, int>();
        public static readonly int[] ActionsByType = new int[(int)LiveAct.Count];
        public static float SessionStart = -1f;
        public static int Follows, Shares, Joins;

        static Fan Get(Viewer v)
        {
            if (string.IsNullOrEmpty(v.Id)) return null;
            if (!Fans.TryGetValue(v.Id, out var f)) { f = new Fan { V = v }; Fans[v.Id] = f; }
            else if (!string.IsNullOrEmpty(v.Avatar)) f.V = v;
            return f;
        }

        public static void Count(LiveMsg m)
        {
            if (SessionStart < 0f) SessionStart = Time.unscaledTime;
            var f = Get(Viewer.From(m));
            switch (m.t)
            {
                case "chat": if (f != null) f.Comments++; break;
                case "gift":
                    if (f != null) { f.Gifts += Mathf.Max(1, m.c); f.Value += Mathf.Max(1, m.c) * Mathf.Max(1, m.d); }
                    Achievements.Add("gift", Mathf.Max(1, m.c)); Achievements.Add("coins10k", Mathf.Max(1, m.c) * Mathf.Max(1, m.d));
                    GiftsByName.TryGetValue(m.g ?? "?", out var g); GiftsByName[m.g ?? "?"] = g + Mathf.Max(1, m.c);
                    break;
                case "like": if (f != null) f.Likes += Mathf.Max(1, m.c); Achievements.Add("likes10k", Mathf.Max(1, m.c)); break;
                case "follow": Follows++; break;
                case "share": Shares++; break;
                case "join": Joins++; break;
            }
        }

        public static void Action(Viewer v, LiveAct a)
        {
            ActionsByType[(int)a]++;
            var f = Get(v); if (f != null) f.Actions++;
        }

        /// <summary>Classement des soutiens : valeur des cadeaux d'abord, puis likes et commentaires (la valeur n'est jamais affichée).</summary>
        public static List<Fan> Top(int n)
        {
            var l = new List<Fan>(Fans.Values);
            l.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : (b.Likes + b.Comments * 20).CompareTo(a.Likes + a.Comments * 20));
            if (l.Count > n) l.RemoveRange(n, l.Count - n);
            return l;
        }

        public static void Reset()
        {
            Fans.Clear(); GiftsByName.Clear(); System.Array.Clear(ActionsByType, 0, ActionsByType.Length);
            SessionStart = Time.unscaledTime; Follows = Shares = Joins = 0;
            LiveFeed.LikeTotal = LiveFeed.GiftCount = LiveFeed.CommentCount = 0;
        }

        public static string Duration()
        {
            if (SessionStart < 0f) return "—";
            int s = (int)(Time.unscaledTime - SessionStart);
            return (s / 3600 > 0 ? (s / 3600) + " h " : "") + (s / 60 % 60) + " min";
        }
    }
}
