using System;
using System.Collections.Generic;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    public enum PlanetType { Terre, Lune, Mars, Gazeuse, Glace, Volcan, Luxuriante, Desert, Toxique, Exotique, Ocean, Champignon, Cristal, Morte }
    public enum Liquid { Aucun, Eau, Lave, Acide, Glace }
    public enum Flora { Arbre, Pin, Palmier, Champignon, Cristal, Cactus, Tentacule, Corail, Bulle, Pilier }
    public enum AirFx { Aucun, Spores, Poussiere, Cendres, Neige, Braises, Gouttes }

    /// <summary>
    /// Une planète : son apparence vue de l'espace, son ciel, sa gravité, son relief, ses blocs, sa flore et sa faune.
    /// Tout est calculé à partir d'une graine : la même planète est toujours identique.
    /// </summary>
    public sealed class PlanetDef
    {
        public int Index, Seed;
        public string Name, Climate, FloraText, FaunaText, Resource;
        public PlanetType Type;
        public bool Home => Type == PlanetType.Terre;

        // Vue de l'espace
        public Vector3 Pos;                 // dans le repère du système
        public float VisR = 1200f;
        public string Map = "Mars";
        public bool Palette;
        public Color ColA, ColB, ColC, Sea, CloudCol = Color.white, Atmo = new Color(0.4f, 0.65f, 1f);
        public float SeaT = -1f, Clouds, AtmoK = 0.9f, Lava, Spin, Tilt;
        public bool Ring; public Color RingCol = new Color(0.85f, 0.75f, 0.6f);

        // Ciel et ambiance au sol
        public bool Airless;
        public Color Zen, Hor, Dusk = new Color(1f, 0.45f, 0.16f), CloudTint = Color.white, SunTint = Color.white;
        public float Cover = 0.45f, FogMul = 1f, SunSize = 1f;
        public AirFx Air; public Color AirCol = Color.white;
        public float Gravity = 1f;

        // Relief et blocs
        public float Amp = 6f, Mount = 10f, Mesa, Dune, Crater, FarMount = 60f, Freq = 1f;
        public Liquid Liquid = Liquid.Eau;
        public Color LiquidCol = new Color(0.03f, 0.30f, 0.36f);
        public string Top = "Herbe", Sub = "Terre", Rock = "Pierre", Beach = "Sable", Peak = "Neige", Ore = "Minerai de cuivre", Glow = "Cristal sombre";
        public Color FloraCol = new Color(0.25f, 0.5f, 0.15f); public float FloraTint;   // recolore l'herbe et les feuillages
        public Color GroundTint = Color.white;
        public Color FarGround, FarForest, FarRock, FarPeak;
        public readonly List<(Flora kind, string stem, string cap, int min, int max)> Plants = new List<(Flora, string, string, int, int)>();
        public int PlantCount = 70, Creatures = 14;
        public bool Islands;                // îles flottantes
        public float Danger;                // 0 paisible … 1 créatures hostiles

        public string TypeName
        {
            get
            {
                switch (Type)
                {
                    case PlanetType.Terre: return "Planète mère";
                    case PlanetType.Lune: return "Lune";
                    case PlanetType.Mars: return "Désert rouge";
                    case PlanetType.Gazeuse: return "Géante gazeuse";
                    case PlanetType.Glace: return "Monde glacé";
                    case PlanetType.Volcan: return "Monde volcanique";
                    case PlanetType.Luxuriante: return "Monde luxuriant";
                    case PlanetType.Desert: return "Monde désertique";
                    case PlanetType.Toxique: return "Monde toxique";
                    case PlanetType.Exotique: return "Monde exotique";
                    case PlanetType.Ocean: return "Monde océan";
                    case PlanetType.Champignon: return "Forêt fongique";
                    case PlanetType.Cristal: return "Monde de cristal";
                    default: return "Monde mort";
                }
            }
        }
    }

    /// <summary>Un système solaire généré : son étoile et ses planètes. Le système n° 0 est le nôtre.</summary>
    public sealed class StarSystem
    {
        public int Id;
        public string Name;
        public Color Sun = new Color(1f, 0.97f, 0.9f);
        public readonly List<PlanetDef> Planets = new List<PlanetDef>();

        static StarSystem _cur;
        public static StarSystem Current
        {
            get
            {
                int id = Mathf.Max(0, Settings.SystemId);
                if (_cur == null || _cur.Id != id) _cur = Generate(id);
                return _cur;
            }
        }
        public static void Invalidate() => _cur = null;

        /// <summary>Planète sous les pieds du joueur : la Terre pour toutes les maps classiques, sinon la planète explorée.</summary>
        public static PlanetDef Here
        {
            get
            {
                var w = VoxelWorld.Instance;
                var s = Current;
                if (w != null && w.CurrentMap == VoxelWorld.PlanetMap) return s.Planets[Mathf.Clamp(Settings.PlanetIndex, 0, s.Planets.Count - 1)];
                return HomeEarth;
            }
        }

        static PlanetDef _earth;
        public static PlanetDef HomeEarth
        {
            get
            {
                if (_earth == null) _earth = Earth();
                return _earth;
            }
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        // ───────────────────────── Génération ─────────────────────────
        public static StarSystem Generate(int id)
        {
            var s = new StarSystem { Id = id };
            var rng = new System.Random(id * 7919 + 13);
            if (id == 0)
            {
                s.Name = "Système solaire";
                s.Planets.Add(HomeEarth);
                s.Planets.Add(Moon());
                s.Planets.Add(Mars());
                s.Planets.Add(Make(PlanetType.Luxuriante, 4101, "Viridia"));
                s.Planets.Add(Make(PlanetType.Gazeuse, 4207, "Kronos"));
                s.Planets.Add(Make(PlanetType.Glace, 4303, "Nivalis"));
                s.Planets.Add(Make(PlanetType.Volcan, 4409, "Pyros"));
                s.Planets.Add(Make(PlanetType.Exotique, 4517, "Amaranthe"));
                s.Planets.Add(Make(PlanetType.Champignon, 4621, "Mycelia"));
            }
            else
            {
                s.Name = MakeName(rng, false);
                var suns = new[] { C(1f, 0.97f, 0.9f), C(1f, 0.82f, 0.6f), C(1f, 0.6f, 0.42f), C(0.78f, 0.87f, 1f), C(1f, 0.93f, 0.75f) };
                s.Sun = suns[rng.Next(suns.Length)];
                int n = 6 + rng.Next(4);
                var types = new List<PlanetType> { PlanetType.Luxuriante, PlanetType.Desert, PlanetType.Toxique, PlanetType.Exotique, PlanetType.Ocean, PlanetType.Champignon, PlanetType.Cristal, PlanetType.Morte, PlanetType.Glace, PlanetType.Volcan, PlanetType.Gazeuse, PlanetType.Luxuriante };
                for (int i = 0; i < n; i++)
                {
                    int k = rng.Next(types.Count);
                    var t = types[k]; types.RemoveAt(k);
                    s.Planets.Add(Make(t, id * 1000 + i * 37 + 5, MakeName(rng, true)));
                }
            }
            // Positions : sommets d'un icosaèdre (toutes les planètes restent à distance de voyage les unes des autres)
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>();
            foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -g, g }) { v.Add(new Vector3(0, a, b)); v.Add(new Vector3(a, b, 0)); v.Add(new Vector3(b, 0, a)); }
            for (int i = 0; i < s.Planets.Count; i++)
            {
                int k = id == 0 && i == 0 ? 0 : rng.Next(v.Count);
                // la Lune reste voisine de la Terre
                if (id == 0 && i == 1) { k = 0; float best = -9f; var e = s.Planets[0].Pos.normalized; for (int q = 0; q < v.Count; q++) { float d = Vector3.Dot(v[q].normalized, e); if (d > best) { best = d; k = q; } } }
                var jit = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 500f;
                s.Planets[i].Pos = v[k].normalized * 9600f + jit;
                s.Planets[i].Index = i;
                v.RemoveAt(k);
            }
            return s;
        }

        static readonly string[] Syl1 = { "Xy", "Zor", "Nhe", "Vor", "Kae", "Lu", "Thal", "Oru", "Eri", "Syl", "Dra", "Ash", "Ulo", "Mir", "Ceph", "Aqua", "Hel", "Ony", "Pax", "Rig", "Tau", "Umbr", "Ves", "Ygg", "Cor", "Bel" };
        static readonly string[] Syl2 = { "lo", "ra", "mi", "the", "ni", "va", "do", "ry", "ka", "li", "sa", "no", "re", "phe", "ta" };
        static readonly string[] Syl3 = { "ra", "s", "nis", "x", "ria", "th", "ne", "ron", "lis", "dor", "mar", "ia", "um", "nox", "vane" };
        static string MakeName(System.Random r, bool planet)
        {
            string n = Syl1[r.Next(Syl1.Length)] + (r.Next(3) == 0 ? "" : Syl2[r.Next(Syl2.Length)]) + Syl3[r.Next(Syl3.Length)];
            if (!planet) return n + new[] { " Prime", " Majeur", "", " Alpha", " du Cygne", " d'Orion" }[r.Next(6)];
            int k = r.Next(5);
            return k == 0 ? n + "-" + (2 + r.Next(96)) : k == 1 ? n + new[] { " II", " III", " IV", " V", " VII" }[r.Next(5)] : n;
        }

        static PlanetDef Earth() => new PlanetDef
        {
            Type = PlanetType.Terre, Name = "Terre", Seed = 1, Map = "Earth", VisR = 1900f, SeaT = 1f, Clouds = 1f, Atmo = C(0.35f, 0.62f, 1f), AtmoK = 1f, Tilt = 15f,
            Zen = C(0.15f, 0.37f, 0.74f), Hor = C(0.72f, 0.82f, 0.93f), Cover = 0.47f,
            Climate = "Tempéré", FloraText = "Abondante", FaunaText = "Variée", Resource = "Tout ce que tu as construit",
            FarGround = C(0.36f, 0.58f, 0.22f), FarForest = C(0.17f, 0.36f, 0.14f), FarRock = C(0.5f, 0.48f, 0.45f), FarPeak = C(0.93f, 0.94f, 0.97f)
        };

        static PlanetDef Moon()
        {
            var p = new PlanetDef
            {
                Type = PlanetType.Lune, Name = "Lune", Seed = 77, Map = "Moon", VisR = 560f, AtmoK = 0f, Airless = true, Gravity = 0.166f,
                Zen = C(0.01f, 0.01f, 0.015f), Hor = C(0.02f, 0.02f, 0.025f), Cover = 0f,
                Amp = 5f, Mount = 7f, Crater = 9f, FarMount = 45f, Liquid = Liquid.Aucun,
                Top = "Pierre lunaire", Sub = "Pierre lunaire", Rock = "Basalte", Beach = "Pierre lunaire", Peak = "Pierre lunaire", Ore = "Minerai de titane", Glow = "Bloc céleste",
                FarGround = C(0.56f, 0.56f, 0.57f), FarForest = C(0.42f, 0.42f, 0.44f), FarRock = C(0.36f, 0.36f, 0.38f), FarPeak = C(0.74f, 0.74f, 0.76f),
                PlantCount = 0, Creatures = 0, Climate = "Vide spatial, −120 °C", FloraText = "Aucune", FaunaText = "Aucune", Resource = "Titane"
            };
            p.Plants.Add((Flora.Pilier, "Basalte", "Pierre lunaire", 2, 5)); p.PlantCount = 10;
            return p;
        }

        static PlanetDef Mars()
        {
            var p = Make(PlanetType.Mars, 99, "Mars");
            p.Map = "Mars"; p.Palette = false; p.VisR = 980f;
            return p;
        }

        /// <summary>Fabrique une planète d'un type donné : couleurs, relief et vie tirés au hasard (mais toujours pareils pour une même graine).</summary>
        public static PlanetDef Make(PlanetType t, int seed, string name)
        {
            var r = new System.Random(seed);
            float R() => (float)r.NextDouble();
            float Rg(float a, float b) => a + (b - a) * R();
            Color Hsv(float h, float s, float v) => Color.HSVToRGB(Mathf.Repeat(h, 1f), Mathf.Clamp01(s), Mathf.Clamp01(v));
            string Pick(params string[] a) => a[r.Next(a.Length)];
            var p = new PlanetDef { Type = t, Seed = seed, Name = name, Palette = true, VisR = Rg(900f, 1700f), Tilt = Rg(-35f, 35f), Spin = Rg(0f, 360f), Gravity = Rg(0.6f, 1.25f), Freq = Rg(0.8f, 1.35f) };
            p.Ring = r.Next(4) == 0;
            p.RingCol = Hsv(R(), Rg(0.1f, 0.4f), Rg(0.7f, 0.95f));
            float hue = R();
            switch (t)
            {
                case PlanetType.Luxuriante:
                {
                    p.Map = "Earth"; p.SeaT = 0.34f; p.Clouds = 0.9f;
                    float fh = r.Next(3) == 0 ? Rg(0.22f, 0.36f) : Rg(0.36f, 1.08f);              // verte, ou bleue, violette, rose, rouge, orange
                    p.FloraCol = Hsv(fh, Rg(0.5f, 0.75f), Rg(0.42f, 0.62f)); p.FloraTint = 1f;
                    p.ColA = p.FloraCol * 0.45f; p.ColB = p.FloraCol; p.ColC = Color.Lerp(p.FloraCol, Color.white, 0.55f);
                    float sh = Rg(0.42f, 0.72f); p.Sea = Hsv(sh, 0.75f, 0.32f); p.LiquidCol = Hsv(sh, 0.8f, 0.45f);
                    float kh = Rg(0.48f, 0.68f); p.Zen = Hsv(kh, 0.72f, 0.7f); p.Hor = Hsv(kh + Rg(-0.05f, 0.05f), 0.25f, 0.93f); p.Atmo = Hsv(kh, 0.6f, 1f);
                    p.Amp = Rg(6f, 10f); p.Mount = Rg(8f, 20f); p.FarMount = Rg(60f, 160f); p.Cover = Rg(0.4f, 0.6f);
                    p.Top = "Herbe"; p.Sub = "Terre"; p.Rock = Pick("Pierre", "Granite", "Andésite"); p.Peak = p.Rock;
                    p.Plants.Add((Flora.Arbre, Pick("Bois de jungle", "Bois de chêne noir", "Bois de bouleau"), "Feuilles de chêne", 5, 9));
                    p.Plants.Add((Flora.Arbre, "Bois de chêne noir", "Feuilles de jungle", 8, 14));
                    p.Plants.Add((Pick("a", "b") == "a" ? Flora.Tentacule : Flora.Bulle, "Bois de jungle", Pick("Bloc céleste", "Lanterne marine", "Corail rose"), 3, 7));
                    p.PlantCount = 120; p.Creatures = 24; p.Air = AirFx.Spores; p.AirCol = Color.Lerp(p.FloraCol, Color.white, 0.6f);
                    p.Climate = Pick("Doux et humide, 24 °C", "Brises tièdes, 27 °C", "Averses légères, 21 °C"); p.FloraText = "Luxuriante"; p.FaunaText = "Abondante"; p.Ore = "Minerai d'émeraude"; p.Resource = "Émeraude"; p.Danger = Rg(0f, 0.3f);
                    break;
                }
                case PlanetType.Desert:
                case PlanetType.Mars:
                {
                    bool mars = t == PlanetType.Mars;
                    p.Map = "Mars"; p.Clouds = 0.12f;
                    float h = mars ? 0.055f : Rg(0.02f, 0.14f);
                    p.ColA = Hsv(h - 0.02f, 0.75f, 0.35f); p.ColB = Hsv(h, 0.65f, 0.68f); p.ColC = Hsv(h + 0.03f, 0.35f, 0.92f);
                    p.Zen = mars ? C(0.52f, 0.38f, 0.30f) : Hsv(Rg(0.05f, 0.62f), 0.45f, 0.72f); p.Hor = mars ? C(0.86f, 0.66f, 0.50f) : Color.Lerp(p.ColC, p.Zen, 0.35f); p.Atmo = mars ? C(0.95f, 0.6f, 0.4f) : p.Hor;
                    if (mars) p.Dusk = C(0.35f, 0.55f, 0.95f);                                       // couchers de soleil bleus
                    p.Cover = Rg(0.05f, 0.25f); p.CloudTint = p.Hor; p.AtmoK = 0.7f;
                    p.Amp = 5f; p.Mount = Rg(4f, 9f); p.Mesa = Rg(9f, 17f); p.Dune = mars ? 1.2f : Rg(1.5f, 3.5f); p.Crater = mars ? 5f : 0f; p.FarMount = Rg(60f, 130f); p.Liquid = Liquid.Aucun;
                    p.Top = mars || h < 0.07f ? "Sable rouge" : "Sable"; p.Sub = p.Top == "Sable" ? "Grès" : "Grès rouge"; p.Rock = p.Top == "Sable" ? Pick("Grès", "Calcaire") : Pick("Terre cuite orange", "Grès rouge"); p.Beach = p.Top; p.Peak = p.Rock;
                    p.Plants.Add((Flora.Pilier, p.Rock, p.Rock, 4, 12));
                    if (!mars) { p.Plants.Add((Flora.Cactus, "Cactus", "Corail rose", 3, 6)); p.FloraCol = Hsv(Rg(0.2f, 0.9f), 0.5f, 0.5f); p.FloraTint = 0.8f; }
                    p.PlantCount = mars ? 22 : 45; p.Creatures = mars ? 4 : 12; p.Air = AirFx.Poussiere; p.AirCol = p.ColC; p.FogMul = 0.8f; if (mars) p.Gravity = 0.38f;
                    p.Climate = mars ? "Poussière fine, −60 °C" : Pick("Aride, 51 °C", "Vents de sable, 46 °C"); p.FloraText = mars ? "Aucune" : "Rare"; p.FaunaText = mars ? "Traces de vie" : "Adaptée à la chaleur"; p.Ore = "Minerai de cuivre"; p.Resource = mars ? "Fer et cuivre" : "Cuivre"; p.Danger = 0.35f;
                    break;
                }
                case PlanetType.Glace:
                {
                    p.Map = "Ice"; p.Clouds = 0.5f;
                    float h = Rg(0.5f, 0.68f);
                    p.ColA = Hsv(h, 0.6f, 0.45f); p.ColB = Hsv(h, 0.3f, 0.8f); p.ColC = C(0.96f, 0.98f, 1f);
                    p.Zen = Hsv(h, 0.55f, 0.72f); p.Hor = Hsv(h, 0.14f, 0.96f); p.Atmo = Hsv(h, 0.45f, 1f); p.Cover = Rg(0.5f, 0.75f);
                    p.Amp = 7f; p.Mount = Rg(12f, 24f); p.FarMount = Rg(120f, 200f); p.Liquid = Liquid.Glace; p.LiquidCol = Hsv(h, 0.5f, 0.6f);
                    p.Top = "Neige"; p.Sub = "Glace compacte"; p.Rock = Pick("Ardoise des profondeurs", "Pierre", "Argile"); p.Beach = "Neige poudreuse"; p.Peak = "Glace compacte";
                    p.Plants.Add((Flora.Cristal, "Glace compacte", "Glace", 3, 11)); p.Plants.Add((Flora.Pin, "Bois de sapin", "Feuilles de sapin", 6, 11));
                    p.FloraCol = Hsv(h, 0.45f, 0.55f); p.FloraTint = 0.7f; p.PlantCount = 75; p.Creatures = 12; p.Air = AirFx.Neige; p.AirCol = Color.white; p.FogMul = 0.8f;
                    p.Climate = Pick("Blizzards, −74 °C", "Froid polaire, −58 °C"); p.FloraText = "Clairsemée"; p.FaunaText = "Résistante au froid"; p.Ore = "Minerai de platine"; p.Resource = "Platine"; p.Danger = 0.3f;
                    break;
                }
                case PlanetType.Volcan:
                {
                    p.Map = "Lava"; p.Palette = false; p.Lava = 1f; p.Clouds = 0.35f; p.CloudCol = C(0.35f, 0.28f, 0.27f);
                    p.ColA = C(0.1f, 0.08f, 0.08f); p.ColB = C(0.22f, 0.17f, 0.16f); p.ColC = C(0.4f, 0.3f, 0.27f);
                    p.Zen = C(0.20f, 0.10f, 0.10f); p.Hor = C(0.62f, 0.30f, 0.18f); p.Atmo = C(1f, 0.42f, 0.18f); p.Cover = 0.72f; p.CloudTint = C(0.55f, 0.40f, 0.37f);
                    p.Amp = 8f; p.Mount = Rg(16f, 26f); p.FarMount = Rg(140f, 220f); p.Liquid = Liquid.Lave;
                    p.Top = "Basalte"; p.Sub = "Basalte"; p.Rock = "Pierre noire"; p.Beach = "Obsidienne"; p.Peak = "Basalte";
                    p.Plants.Add((Flora.Pilier, "Basalte", "Magma", 4, 13)); p.Plants.Add((Flora.Cristal, "Obsidienne", "Bloc de rubis", 2, 7));
                    p.PlantCount = 55; p.Creatures = 8; p.Air = AirFx.Braises; p.AirCol = C(1f, 0.5f, 0.15f); p.FogMul = 0.65f;
                    p.Climate = "Pluies de cendres, 212 °C"; p.FloraText = "Aucune"; p.FaunaText = "Féroce"; p.Ore = "Minerai de rubis"; p.Resource = "Rubis"; p.Danger = 0.8f;
                    break;
                }
                case PlanetType.Toxique:
                {
                    p.Map = "Ice"; p.SeaT = 0.55f; p.Clouds = 0.85f;
                    float h = Rg(0.14f, 0.3f);
                    p.ColA = Hsv(h + 0.05f, 0.7f, 0.25f); p.ColB = Hsv(h, 0.6f, 0.5f); p.ColC = Hsv(h - 0.03f, 0.45f, 0.82f); p.Sea = Hsv(h + 0.06f, 0.85f, 0.4f); p.CloudCol = Hsv(h, 0.3f, 0.9f);
                    p.Zen = Hsv(h + 0.05f, 0.55f, 0.42f); p.Hor = Hsv(h, 0.5f, 0.75f); p.Atmo = Hsv(h, 0.65f, 0.9f); p.Cover = 0.7f; p.CloudTint = Hsv(h, 0.35f, 0.95f);
                    p.Amp = 6f; p.Mount = Rg(6f, 14f); p.FarMount = Rg(60f, 120f); p.Liquid = Liquid.Acide; p.LiquidCol = Hsv(h + 0.08f, 0.9f, 0.6f);
                    p.Top = "Mousse"; p.Sub = "Boue"; p.Rock = "Tuf"; p.Beach = "Boue"; p.Peak = "Tuf"; p.FloraCol = Hsv(h + Rg(-0.1f, 0.15f), 0.65f, 0.45f); p.FloraTint = 1f;
                    p.Plants.Add((Flora.Champignon, "Bloc d'os", "Bloc de slime", 4, 9)); p.Plants.Add((Flora.Bulle, "Mousse", "Verre vert clair", 3, 8)); p.Plants.Add((Flora.Tentacule, "Boue", "Bloc radioactif", 3, 8));
                    p.PlantCount = 90; p.Creatures = 16; p.Air = AirFx.Gouttes; p.AirCol = Hsv(h, 0.5f, 0.95f); p.FogMul = 0.55f;
                    p.Climate = "Pluies acides, 38 °C"; p.FloraText = "Mutante"; p.FaunaText = "Étrange"; p.Ore = "Minerai d'uranium"; p.Resource = "Uranium"; p.Danger = 0.6f;
                    break;
                }
                case PlanetType.Exotique:
                {
                    p.Map = "Gas"; p.Clouds = 0.55f;
                    float h = hue, h2 = hue + Rg(0.3f, 0.6f);
                    p.ColA = Hsv(h, 0.7f, 0.3f); p.ColB = Hsv(h + 0.05f, 0.55f, 0.65f); p.ColC = Hsv(h2, 0.35f, 0.95f);
                    p.FloraCol = Hsv(h, 0.65f, 0.6f); p.FloraTint = 1f; p.LiquidCol = Hsv(h2, 0.75f, 0.5f); p.Sea = p.LiquidCol * 0.7f;
                    p.Zen = Hsv(h2, 0.6f, 0.55f); p.Hor = Hsv(h2 + 0.08f, 0.35f, 0.95f); p.Atmo = Hsv(h2, 0.55f, 1f); p.Cover = 0.4f; p.CloudTint = Hsv(h2 + 0.1f, 0.18f, 1f); p.SunSize = 1.9f; p.Dusk = Hsv(h2 + 0.45f, 0.8f, 1f);
                    p.Amp = 9f; p.Mount = 10f; p.FarMount = 130f; p.Islands = true; p.Gravity = Rg(0.35f, 0.7f); p.Ring = true;
                    p.Top = "Herbe"; p.Sub = Pick("Terre cuite violet", "Terre cuite rose", "Terre cuite cyan"); p.Rock = Pick("Bloc pourpre", "Prisme marin", "Marbre"); p.Beach = Pick("Argile", "Pierre du vide"); p.Peak = p.Rock;
                    p.Plants.Add((Flora.Bulle, "Bloc d'os", Pick("Verre violet", "Verre bleu clair", "Verre rose"), 4, 10)); p.Plants.Add((Flora.Tentacule, "Terre cuite violet", "Bloc céleste", 5, 11)); p.Plants.Add((Flora.Arbre, "Bois de cerisier", "Feuilles de cerisier", 6, 10));
                    p.PlantCount = 100; p.Creatures = 20; p.Air = AirFx.Spores; p.AirCol = p.ColC;
                    p.Climate = "Anomalie gravitationnelle, 19 °C"; p.FloraText = "Inclassable"; p.FaunaText = "Jamais vue"; p.Ore = "Bloc d'améthyste"; p.Resource = "Améthyste"; p.Danger = 0.2f;
                    break;
                }
                case PlanetType.Ocean:
                {
                    p.Map = "Ice"; p.SeaT = 0.86f; p.Clouds = 1f;
                    float h = Rg(0.44f, 0.64f);
                    p.Sea = Hsv(h, 0.8f, 0.38f); p.ColA = p.Sea; p.ColB = Hsv(h - 0.05f, 0.5f, 0.6f); p.ColC = C(0.9f, 0.86f, 0.68f); p.LiquidCol = Hsv(h, 0.85f, 0.5f);
                    p.Zen = Hsv(h + 0.05f, 0.7f, 0.68f); p.Hor = Hsv(h, 0.22f, 0.95f); p.Atmo = Hsv(h, 0.6f, 1f); p.Cover = 0.55f;
                    p.Amp = 8f; p.Mount = 5f; p.FarMount = 18f; p.Top = "Herbe"; p.Sub = "Sable"; p.Rock = "Calcaire"; p.Beach = "Sable"; p.Peak = "Herbe"; p.FloraCol = Hsv(Rg(0.2f, 0.5f), 0.6f, 0.5f); p.FloraTint = 0.9f;
                    p.Plants.Add((Flora.Palmier, "Bois de palmier", "Feuilles de jungle", 5, 9)); p.Plants.Add((Flora.Corail, "Corail rouge", "Corail rose", 2, 7)); p.Plants.Add((Flora.Corail, "Corail bleu", "Lanterne marine", 2, 8));
                    p.PlantCount = 130; p.Creatures = 22; p.Climate = "Marées géantes, 23 °C"; p.FloraText = "Sous-marine"; p.FaunaText = "Aquatique"; p.Ore = "Minerai de lapis"; p.Resource = "Lapis"; p.Danger = 0.4f;
                    break;
                }
                case PlanetType.Champignon:
                {
                    p.Map = "Moon"; p.Clouds = 0.6f;
                    float h = Rg(0.75f, 1.02f);
                    p.ColA = Hsv(h, 0.5f, 0.28f); p.ColB = Hsv(h + 0.03f, 0.4f, 0.55f); p.ColC = Hsv(h + 0.08f, 0.3f, 0.85f);
                    p.Zen = Hsv(h - 0.1f, 0.5f, 0.45f); p.Hor = Hsv(h, 0.3f, 0.85f); p.Atmo = Hsv(h - 0.05f, 0.5f, 1f); p.Cover = 0.5f; p.CloudTint = Hsv(h, 0.15f, 1f);
                    p.Amp = 8f; p.Mount = 9f; p.FarMount = 90f; p.Top = "Mycélium"; p.Sub = "Terre"; p.Rock = "Tuf"; p.Beach = "Argile"; p.Peak = "Mycélium"; p.LiquidCol = Hsv(h - 0.3f, 0.6f, 0.45f); p.FloraCol = Hsv(h, 0.5f, 0.5f); p.FloraTint = 0.7f;
                    p.Plants.Add((Flora.Champignon, "Bloc d'os", "Champignon rouge", 5, 13)); p.Plants.Add((Flora.Champignon, "Laine blanche", Pick("Laine violet", "Laine cyan", "Laine orange"), 4, 10)); p.Plants.Add((Flora.Champignon, "Bloc d'os", "Lampe", 2, 5));
                    p.PlantCount = 95; p.Creatures = 18; p.Air = AirFx.Spores; p.AirCol = Hsv(h + 0.1f, 0.3f, 1f); p.FogMul = 0.7f;
                    p.Climate = "Brume de spores, 17 °C"; p.FloraText = "Champignons géants"; p.FaunaText = "Curieuse"; p.Ore = "Minerai d'argent"; p.Resource = "Argent"; p.Danger = 0.15f;
                    break;
                }
                case PlanetType.Cristal:
                {
                    p.Map = "Moon"; p.Clouds = 0.25f;
                    float h = Rg(0.45f, 0.9f);
                    p.ColA = Hsv(h, 0.6f, 0.2f); p.ColB = Hsv(h, 0.45f, 0.5f); p.ColC = Hsv(h + 0.1f, 0.3f, 0.95f);
                    p.Zen = Hsv(h, 0.7f, 0.28f); p.Hor = Hsv(h + 0.08f, 0.45f, 0.72f); p.Atmo = Hsv(h, 0.6f, 1f); p.Cover = 0.25f;
                    p.Amp = 7f; p.Mount = 18f; p.FarMount = 190f; p.Liquid = Liquid.Aucun; p.Top = Pick("Argile", "Marbre", "Terre cuite cyan"); p.Sub = "Pierre noire"; p.Rock = "Pierre noire"; p.Beach = p.Top; p.Peak = "Bloc d'améthyste";
                    p.Plants.Add((Flora.Cristal, "Bloc d'améthyste", "Verre violet", 4, 15)); p.Plants.Add((Flora.Cristal, "Bloc de saphir", "Bloc céleste", 3, 10)); p.Plants.Add((Flora.Cristal, "Bloc de mana", "Verre cyan", 2, 7));
                    p.PlantCount = 95; p.Creatures = 7; p.Air = AirFx.Spores; p.AirCol = p.ColC; p.Gravity = Rg(0.5f, 0.9f);
                    p.Climate = "Orages magnétiques, 2 °C"; p.FloraText = "Minérale"; p.FaunaText = "Rare"; p.Ore = "Minerai de saphir"; p.Resource = "Saphir"; p.Danger = 0.3f;
                    break;
                }
                case PlanetType.Gazeuse:
                {
                    p.Map = "Gas"; p.Palette = r.Next(2) == 0; p.VisR = Rg(2100f, 2600f); p.Ring = true; p.RingCol = C(0.86f, 0.78f, 0.64f); p.AtmoK = 1f;
                    p.ColA = Hsv(hue, 0.5f, 0.4f); p.ColB = Hsv(hue + 0.05f, 0.4f, 0.7f); p.ColC = Hsv(hue + 0.1f, 0.2f, 0.95f);
                    if (!p.Palette) { p.ColA = C(0.6f, 0.4f, 0.28f); p.ColB = C(0.85f, 0.7f, 0.5f); p.ColC = C(0.96f, 0.9f, 0.8f); }
                    p.Zen = Color.Lerp(p.ColA, p.ColB, 0.35f); p.Hor = p.ColC; p.Atmo = p.ColC; p.Cover = 0.75f; p.CloudTint = p.ColC; p.SunSize = 0.7f;
                    p.Islands = true; p.Liquid = Liquid.Aucun; p.Amp = 4f; p.Mount = 0f; p.FarMount = 0f; p.Gravity = 0.7f;
                    p.Top = "Herbe"; p.Sub = "Calcaire"; p.Rock = "Marbre"; p.Beach = "Calcaire"; p.Peak = "Marbre"; p.FloraCol = Hsv(hue + 0.3f, 0.45f, 0.6f); p.FloraTint = 0.9f;
                    p.Plants.Add((Flora.Arbre, "Bois de bouleau", "Feuilles de bouleau", 5, 8)); p.Plants.Add((Flora.Bulle, "Bloc de quartz", "Verre jaune", 3, 7)); p.PlantCount = 60; p.Creatures = 14; p.Air = AirFx.Spores; p.AirCol = p.ColC;
                    p.Climate = "Vents de 400 km/h en dessous"; p.FloraText = "Aérienne"; p.FaunaText = "Volante"; p.Ore = "Minerai d'osmium"; p.Resource = "Osmium"; p.Danger = 0.1f;
                    break;
                }
                default:   // Morte
                {
                    p.Map = "Moon"; p.Airless = r.Next(2) == 0; p.AtmoK = p.Airless ? 0f : 0.3f; p.VisR = Rg(600f, 1000f);
                    p.ColA = Hsv(hue, 0.15f, 0.22f); p.ColB = Hsv(hue, 0.14f, 0.45f); p.ColC = Hsv(hue, 0.1f, 0.75f);
                    p.Zen = p.Airless ? C(0.01f, 0.01f, 0.015f) : Hsv(hue, 0.2f, 0.2f); p.Hor = p.Airless ? C(0.02f, 0.02f, 0.03f) : Hsv(hue, 0.15f, 0.4f); p.Atmo = Hsv(hue, 0.2f, 0.6f); p.Cover = 0f;
                    p.Amp = 7f; p.Mount = 14f; p.Crater = 10f; p.FarMount = 150f; p.Liquid = Liquid.Aucun; p.Gravity = Rg(0.15f, 0.45f);
                    p.Top = Pick("Tuf", "Andésite", "Gravier"); p.Sub = p.Top; p.Rock = Pick("Pierre noire", "Basalte"); p.Beach = p.Top; p.Peak = p.Rock;
                    p.Plants.Add((Flora.Pilier, p.Rock, p.Rock, 3, 10)); p.PlantCount = 30; p.Creatures = 0;
                    p.Climate = "Silence absolu, −180 °C"; p.FloraText = "Éteinte"; p.FaunaText = "Aucune"; p.Ore = "Minerai de titane"; p.Resource = "Titane, ruines anciennes"; p.Danger = 0f;
                    break;
                }
            }
            p.FarGround = p.Top == "Herbe" || p.Top == "Mousse" ? p.FloraCol * 1.05f : Blocks.Get(Blocks.Find(p.Top)).Debris * 0.92f;
            p.FarForest = p.PlantCount > 60 && p.FloraTint > 0f ? p.FloraCol * 0.62f : p.FarGround * 0.82f;
            p.FarRock = Blocks.Get(Blocks.Find(p.Rock)).Debris * 0.9f;
            p.FarPeak = Blocks.Get(Blocks.Find(p.Peak)).Debris;
            p.FarGround.a = p.FarForest.a = p.FarRock.a = p.FarPeak.a = 1f;
            return p;
        }
    }
}
