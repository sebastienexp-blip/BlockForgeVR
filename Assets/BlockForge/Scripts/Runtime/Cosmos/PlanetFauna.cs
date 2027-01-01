using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>Créatures extraterrestres : espèces inventées à partir de la graine de la planète (corps, pattes, cou, cornes, ailes, couleurs).</summary>
    public static class PlanetFauna
    {
        static readonly string[] A = { "Glo", "Xe", "Mor", "Pli", "Zu", "Kra", "Fen", "Ubo", "Tri", "Osk", "Dru", "Vil", "Nok", "Qua", "Rho", "Syn" };
        static readonly string[] B = { "ra", "mi", "pho", "lu", "go", "ve", "ta", "ni", "ro", "ka" };
        static readonly string[] E = { "pode", "don", "saure", "lope", "morphe", "nax", "lisk", "th", "ptère", "rhin", "gus", "vore" };

        static readonly Dictionary<int, List<Species>> Cache = new Dictionary<int, List<Species>>();

        public static List<Species> For(PlanetDef p)
        {
            if (Cache.TryGetValue(p.Seed, out var l)) return l;
            l = new List<Species>();
            var r = new System.Random(p.Seed * 17 + 3);
            int n = p.Creatures <= 0 ? 0 : 4 + r.Next(3);
            for (int i = 0; i < n; i++) l.Add(Make(p, r, i));
            if (p.Liquid == Liquid.Eau || p.Liquid == Liquid.Acide) { l.Add(Swimmer(p, r)); l.Add(Swimmer(p, r)); }
            Cache[p.Seed] = l;
            return l;
        }

        static string Name(System.Random r) => A[r.Next(A.Length)] + (r.Next(2) == 0 ? B[r.Next(B.Length)] : "") + E[r.Next(E.Length)];

        static Species Make(PlanetDef p, System.Random r, int i)
        {
            float R() => (float)r.NextDouble();
            float G(float a, float b) => a + (b - a) * R();
            Color.RGBToHSV(p.FloraCol.maxColorComponent > 0.01f ? p.FloraCol : p.ColB, out float h0, out _, out _);
            float h = Mathf.Repeat(h0 + new[] { 0.5f, 0.33f, 0.66f, 0.12f, 0.42f }[r.Next(5)] + G(-0.06f, 0.06f), 1f);
            if (p.Type == PlanetType.Glace) h = G(0.5f, 0.68f);
            Color body = Color.HSVToRGB(h, G(0.25f, 0.7f), G(0.35f, 0.9f));
            Color mark = Color.HSVToRGB(Mathf.Repeat(h + G(0.25f, 0.6f), 1f), G(0.4f, 0.85f), G(0.5f, 1f));
            var s = new Species { Name = Name(r), BodyColor = body, MarkColor = mark, Biome = Biome.Any, EyeColor = Color.HSVToRGB(R(), 0.8f, 1f) };
            s.Temper = R() < p.Danger * 0.55f ? Temper.Hostile : R() < 0.35f ? Temper.Neutral : Temper.Passive;
            int plan = i == 0 ? 0 : i == 1 ? 3 : r.Next(7);
            float sz = Mathf.Lerp(0.55f, 1.7f, Mathf.Pow(R(), 1.6f));
            switch (plan)
            {
                case 0:   // quadrupède
                    s.Body = new Vector3(G(0.35f, 0.6f), G(0.35f, 0.65f), G(0.7f, 1.2f)) * sz; s.Legs = 4; s.LegHeight = G(0.25f, 0.8f) * sz; s.LegWidth = G(0.08f, 0.17f) * sz;
                    s.Head = new Vector3(G(0.22f, 0.45f), G(0.2f, 0.4f), G(0.25f, 0.55f)) * sz; s.Tail = G(0.1f, 0.8f) * sz; s.Speed = G(1f, 2.8f);
                    if (R() < 0.35f) { s.Neck = G(0.4f, 1.3f) * sz; s.NeckTilt = G(5f, 45f); }
                    break;
                case 1:   // bipède sauteur
                    s.Body = new Vector3(G(0.3f, 0.5f), G(0.45f, 0.75f), G(0.35f, 0.5f)) * sz; s.Legs = 2; s.LegHeight = G(0.35f, 0.75f) * sz; s.LegWidth = G(0.08f, 0.14f) * sz; s.Hops = true;
                    s.Head = new Vector3(0.26f, 0.26f, 0.32f) * sz; s.HeadUp = 0.2f * sz; s.Tail = G(0.3f, 0.9f) * sz; s.Speed = G(1.8f, 3f);
                    break;
                case 2:   // crabe à six pattes
                    s.Body = new Vector3(G(0.6f, 1f), G(0.2f, 0.4f), G(0.5f, 0.8f)) * sz; s.Legs = 6; s.LegHeight = G(0.2f, 0.45f) * sz; s.LegWidth = 0.06f * sz; s.Head = new Vector3(0.18f, 0.14f, 0.14f) * sz; s.Claws = R() < 0.6f; s.Shell = R() < 0.6f; s.Speed = G(0.7f, 1.6f);
                    break;
                case 3:   // volant
                    s.Habitat = Habitat.Air; s.Body = new Vector3(G(0.18f, 0.4f), G(0.16f, 0.35f), G(0.35f, 0.8f)) * sz; s.Legs = 0; s.Wings = G(0.45f, 1.2f) * sz; s.WingColor = Color.Lerp(mark, Color.white, 0.25f); s.Head = new Vector3(0.18f, 0.18f, 0.24f) * sz; s.Tail = G(0.2f, 0.8f) * sz; s.Speed = G(2f, 4.5f); s.Beak = R() < 0.5f; s.Temper = Temper.Passive;
                    break;
                case 4:   // méduse volante
                    s.Habitat = Habitat.Air; s.Body = new Vector3(0.6f, 0.38f, 0.6f) * sz; s.Translucent = true; s.Head = new Vector3(0.01f, 0.01f, 0.01f); s.Legs = 0; s.Tentacles = 6 + r.Next(4); s.TentacleLength = G(0.6f, 1.3f) * sz; s.Speed = 0.6f; s.Temper = Temper.Passive; s.Wings = 0.05f;
                    break;
                case 5:   // géant paisible
                    sz = G(1.6f, 2.4f); s.Body = new Vector3(0.9f, 0.95f, 1.6f) * sz; s.Legs = 4; s.LegHeight = G(0.6f, 1.3f) * sz; s.LegWidth = 0.26f * sz; s.Head = new Vector3(0.45f, 0.42f, 0.65f) * sz; s.Neck = G(0.5f, 1.6f) * sz; s.NeckTilt = G(5f, 40f); s.Tail = 0.9f * sz; s.Speed = 0.9f; s.Temper = Temper.Passive; s.Health = 260f; s.Weight = 7f;
                    break;
                default:  // petit trapu
                    sz = G(0.45f, 0.8f); s.Body = new Vector3(0.5f, 0.5f, 0.55f) * sz; s.Legs = 4; s.LegHeight = 0.14f * sz; s.LegWidth = 0.14f * sz; s.Head = new Vector3(0.42f, 0.36f, 0.3f) * sz; s.BigEars = R() < 0.4f; s.Hops = R() < 0.5f; s.FluffyTail = true; s.Tail = 0.18f * sz; s.Speed = G(1.2f, 2.2f);
                    break;
            }
            if (s.Habitat == Habitat.Land)
            {
                int d = r.Next(7);
                if (d == 0) s.Horns = true; else if (d == 1) s.CurvedHorns = true; else if (d == 2) s.Antlers = true; else if (d == 3) s.Horn = true; else if (d == 4) s.Ossicones = true; else if (d == 5) s.Trunk = true;
                if (r.Next(3) == 0) s.Snout = true; if (r.Next(4) == 0) s.Hump = true; if (r.Next(5) == 0) s.DorsalFin = true; if (r.Next(5) == 0) s.Mane = true; if (r.Next(3) == 0) s.LongEars = true;
                if (s.Temper == Temper.Hostile) { s.Tusks = true; s.Damage = G(12f, 28f); s.Speed = Mathf.Max(s.Speed, 2.4f); }
            }
            int pat = r.Next(4);
            if (pat == 0) s.Stripes = 4 + r.Next(5); else if (pat == 1) s.Spots = 6 + r.Next(9); else if (pat == 2) s.BellyColor = Color.Lerp(body, Color.white, 0.55f);
            s.LegColor = r.Next(2) == 0 ? body * 0.72f : mark; s.LegColor.a = 1f;
            if (r.Next(3) == 0) s.HeadColor = mark;
            s.Health = Mathf.Max(s.Health == 30f ? 18f + 50f * s.Body.magnitude : s.Health, 12f);
            if (s.Weight == 1f) s.Weight = Mathf.Clamp(s.Body.magnitude * 1.6f, 0.5f, 6f);
            return s;
        }

        static Species Swimmer(PlanetDef p, System.Random r)
        {
            float R() => (float)r.NextDouble();
            float sz = 0.5f + R() * 2.2f;
            var c = Color.HSVToRGB(R(), 0.5f + R() * 0.4f, 0.5f + R() * 0.5f);
            var s = new Species { Name = Name(r), Habitat = Habitat.Water, Biome = Biome.Water, BodyColor = c, MarkColor = Color.HSVToRGB(R(), 0.8f, 1f), Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, Speed = 1f + R() * 2.5f, Body = new Vector3(0.2f, 0.26f, 0.6f) * sz, Health = 10f + 20f * sz };
            if (r.Next(3) == 0) { s.Translucent = true; s.Tentacles = 7; s.TentacleLength = 0.6f * sz; s.Body = new Vector3(0.45f, 0.32f, 0.45f) * sz; s.Speed = 0.5f; }
            else { s.TailFin = true; s.DorsalFin = true; s.SideFins = r.Next(2) == 0; s.VerticalTailFin = true; s.Stripes = r.Next(4); if (R() < p.Danger * 0.6f && sz > 1.2f) { s.Temper = Temper.Hostile; s.Damage = 20f; } }
            return s;
        }

        /// <summary>Peuple la zone d'atterrissage.</summary>
        public static int Populate(PlanetDef p)
        {
            var w = VoxelWorld.Instance; if (w == null) return 0;
            var list = For(p); if (list.Count == 0) return 0;
            var c = w.SpawnPoint(); int placed = 0;
            for (int t = 0; t < p.Creatures * 14 && placed < p.Creatures; t++)
            {
                var s = list[Random.Range(0, list.Count)];
                float rad = s.Temper == Temper.Hostile ? Random.Range(26f, 55f) : Random.Range(7f, 50f);
                var q = c + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * rad;
                int x = Mathf.Clamp(Mathf.FloorToInt(q.x), 3, VoxelWorld.SizeX - 4), z = Mathf.Clamp(Mathf.FloorToInt(q.z), 3, VoxelWorld.SizeZ - 4);
                if (s.Habitat == Habitat.Water)
                {
                    int f = w.SurfaceY(x, z); float d = VoxelWorld.SeaLevel + 1 - f;
                    if (d < s.Body.y + 0.6f || w.Get(x, f, z) != Block.Water) continue;
                    Animal.Spawn(s, new Vector3(x + 0.5f, f + d * 0.5f, z + 0.5f)); placed++; continue;
                }
                float y = w.GroundNear(x, z, c.y, 3);
                if (y < 2f || w.Get(x, Mathf.FloorToInt(y), z) == Block.Water) continue;
                if (s.Habitat == Habitat.Air) { Animal.Spawn(s, new Vector3(x + 0.5f, y + Random.Range(3f, 9f), z + 0.5f)); placed++; continue; }
                var ground = w.Get(x, Mathf.FloorToInt(y) - 1, z);
                if (ground == Blocks.Find("Magma")) continue;
                int herd = s.Temper == Temper.Passive && Random.value < 0.4f ? 2 + Random.Range(0, 2) : 1;
                for (int k = 0; k < herd; k++) { Animal.Spawn(s, new Vector3(x + 0.5f + k * (0.6f + s.Body.x), y + 0.05f, z + 0.5f)); placed++; }
            }
            return placed;
        }
    }
}
