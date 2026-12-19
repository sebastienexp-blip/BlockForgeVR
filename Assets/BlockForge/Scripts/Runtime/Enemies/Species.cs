using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Enemies
{
    public enum Habitat { Land, Water, Air, Amphibious }
    public enum Temper { Passive, Neutral, Hostile, Companion }
    public enum Biome { Grass, Desert, Snow, Water, Any }

    /// <summary>Description d'une espèce animale (forme en cubes, couleurs, comportement). Toutes les formes sont originales.</summary>
    public sealed class Species
    {
        public string Name;
        public Habitat Habitat = Habitat.Land;
        public Temper Temper = Temper.Passive;
        public Biome Biome = Biome.Grass;
        public Vector3 Body = new Vector3(0.5f, 0.5f, 0.8f);
        public Color BodyColor = Color.white;
        public Color BellyColor = new Color(0, 0, 0, 0);
        public Vector3 Head = new Vector3(0.35f, 0.35f, 0.35f);
        public Color HeadColor = new Color(0, 0, 0, 0);
        public float HeadUp;             // décalage vertical de la tête
        public int Legs = 4;
        public float LegHeight = 0.4f;
        public float LegWidth = 0.14f;
        public Color LegColor = new Color(0, 0, 0, 0);
        public float Neck, NeckTilt = 20f;
        public Color NeckColor = new Color(0, 0, 0, 0);
        public float Speed = 1.2f;
        public float Health = 30f;
        public float Damage = 15f;
        public float Weight = 1f;
        public bool Hops;
        // Détails
        public bool Snout, Beak, Ears, LongEars, FloppyEars, Horns, CurvedHorns, Horn, Antlers, Ossicones, Trunk, Tusks, BigEars;
        public bool Mane, HorseMane, Hump, DoubleHump, Shell, Beard, Gills, Claws, Wattle;
        public Color MarkColor = new Color(0.1f, 0.1f, 0.1f);
        public int Stripes, Spots;
        public float Tail; public bool TailUp, TailTuft, FluffyTail;
        public Color TailColor = new Color(0, 0, 0, 0);
        public bool DorsalFin, TailFin, VerticalTailFin, SideFins;
        public float Wings; public Color WingColor = new Color(0, 0, 0, 0);
        public int Tentacles; public float TentacleLength = 0.4f;
        public bool Translucent, EyePatches, MaskFace;
        public Color EyeColor = new Color(0.06f, 0.06f, 0.06f);
        public string PetKind;           // « Chien » / « Chat » : familiers des spectateurs (mode Live)

        public static readonly List<Species> Dogs = new List<Species>(), Cats = new List<Species>();

        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static readonly List<Species> All = Build();

        static List<Species> Build()
        {
            var l = new List<Species>();
            // ── Animaux de la ferme
            l.Add(new Species { Name = "Vache", Body = new Vector3(0.7f, 0.65f, 1.25f), BodyColor = C(0.95f, 0.95f, 0.93f), MarkColor = C(0.2f, 0.15f, 0.12f), Spots = 7, Head = new Vector3(0.45f, 0.42f, 0.42f), Horns = true, Snout = true, Ears = true, LegHeight = 0.55f, LegWidth = 0.17f, Tail = 0.55f, TailTuft = true, Speed = 0.9f, Weight = 3f });
            l.Add(new Species { Name = "Cochon", Body = new Vector3(0.5f, 0.42f, 0.8f), BodyColor = C(0.93f, 0.62f, 0.62f), Head = new Vector3(0.4f, 0.38f, 0.34f), Snout = true, Ears = true, LegHeight = 0.24f, Tail = 0.12f, TailUp = true, Speed = 1.1f });
            l.Add(new Species { Name = "Mouton", Body = new Vector3(0.6f, 0.55f, 0.88f), BodyColor = C(0.93f, 0.93f, 0.9f), Head = new Vector3(0.3f, 0.34f, 0.32f), HeadColor = C(0.32f, 0.28f, 0.26f), LegColor = C(0.32f, 0.28f, 0.26f), Ears = true, LegHeight = 0.34f, Speed = 1f });
            l.Add(new Species { Name = "Poule", Body = new Vector3(0.26f, 0.26f, 0.32f), BodyColor = C(0.97f, 0.97f, 0.95f), Head = new Vector3(0.16f, 0.22f, 0.14f), HeadUp = 0.1f, Beak = true, Wattle = true, Legs = 2, LegHeight = 0.16f, LegWidth = 0.03f, LegColor = C(0.95f, 0.65f, 0.15f), Wings = 0.12f, Tail = 0.1f, TailUp = true, Speed = 1.3f, Health = 10f });
            l.Add(new Species { Name = "Cheval", Body = new Vector3(0.55f, 0.6f, 1.3f), BodyColor = C(0.55f, 0.35f, 0.2f), Neck = 0.6f, NeckTilt = 35f, Head = new Vector3(0.28f, 0.32f, 0.55f), HorseMane = true, MarkColor = C(0.18f, 0.12f, 0.08f), Ears = true, LegHeight = 0.85f, LegWidth = 0.15f, Tail = 0.6f, TailColor = C(0.18f, 0.12f, 0.08f), Speed = 2.6f, Health = 45f, Weight = 3f });
            l.Add(new Species { Name = "Âne", Body = new Vector3(0.45f, 0.5f, 1f), BodyColor = C(0.55f, 0.52f, 0.5f), BellyColor = C(0.8f, 0.78f, 0.75f), Neck = 0.4f, NeckTilt = 35f, Head = new Vector3(0.26f, 0.3f, 0.45f), LongEars = true, HorseMane = true, MarkColor = C(0.25f, 0.23f, 0.22f), LegHeight = 0.6f, Tail = 0.45f, Speed = 1.6f, Weight = 2f });
            l.Add(new Species { Name = "Chèvre", Body = new Vector3(0.4f, 0.45f, 0.7f), BodyColor = C(0.92f, 0.9f, 0.85f), Head = new Vector3(0.24f, 0.3f, 0.34f), HeadUp = 0.1f, CurvedHorns = true, Beard = true, Ears = true, LegHeight = 0.42f, LegWidth = 0.1f, Tail = 0.1f, TailUp = true, Speed = 1.4f, Biome = Biome.Snow });
            l.Add(new Species { Name = "Lapin", Body = new Vector3(0.22f, 0.22f, 0.3f), BodyColor = C(0.6f, 0.48f, 0.36f), Head = new Vector3(0.18f, 0.18f, 0.18f), LongEars = true, LegHeight = 0.08f, LegWidth = 0.06f, FluffyTail = true, Tail = 0.07f, TailColor = Color.white, Hops = true, Speed = 1.8f, Health = 8f });
            l.Add(new Species { Name = "Chien", Temper = Temper.Companion, Body = new Vector3(0.3f, 0.34f, 0.7f), BodyColor = C(0.78f, 0.6f, 0.38f), Head = new Vector3(0.28f, 0.28f, 0.3f), HeadUp = 0.12f, Snout = true, FloppyEars = true, LegHeight = 0.32f, LegWidth = 0.09f, Tail = 0.3f, TailUp = true, Speed = 2.6f, Health = 40f });
            l.Add(new Species { Name = "Chat", Body = new Vector3(0.22f, 0.25f, 0.5f), BodyColor = C(0.95f, 0.6f, 0.25f), Stripes = 4, MarkColor = C(0.75f, 0.4f, 0.15f), Head = new Vector3(0.22f, 0.2f, 0.2f), HeadUp = 0.08f, Ears = true, LegHeight = 0.22f, LegWidth = 0.07f, Tail = 0.4f, TailUp = true, Speed = 1.8f, Health = 15f });
            l.Add(new Species { Name = "Lama", Body = new Vector3(0.45f, 0.55f, 0.85f), BodyColor = C(0.88f, 0.8f, 0.66f), Neck = 0.55f, NeckTilt = 5f, Head = new Vector3(0.24f, 0.26f, 0.32f), LongEars = true, LegHeight = 0.62f, LegWidth = 0.12f, Tail = 0.15f, Speed = 1.3f, Weight = 2f, Biome = Biome.Snow });
            // ── Animaux sauvages
            l.Add(new Species { Name = "Cerf", Body = new Vector3(0.4f, 0.45f, 0.9f), BodyColor = C(0.6f, 0.42f, 0.25f), BellyColor = C(0.85f, 0.75f, 0.6f), Neck = 0.35f, NeckTilt = 25f, Head = new Vector3(0.22f, 0.24f, 0.36f), Antlers = true, Ears = true, LegHeight = 0.68f, LegWidth = 0.09f, Tail = 0.12f, TailColor = Color.white, Speed = 2.4f });
            l.Add(new Species { Name = "Renard", Body = new Vector3(0.24f, 0.26f, 0.6f), BodyColor = C(0.9f, 0.45f, 0.15f), BellyColor = C(0.95f, 0.92f, 0.88f), Head = new Vector3(0.24f, 0.22f, 0.24f), HeadUp = 0.06f, Snout = true, Ears = true, LegHeight = 0.24f, LegWidth = 0.07f, LegColor = C(0.2f, 0.15f, 0.12f), Tail = 0.4f, FluffyTail = true, Speed = 2.2f, Health = 15f });
            l.Add(new Species { Name = "Loup", Temper = Temper.Neutral, Body = new Vector3(0.34f, 0.4f, 0.85f), BodyColor = C(0.6f, 0.6f, 0.62f), BellyColor = C(0.85f, 0.85f, 0.85f), Head = new Vector3(0.3f, 0.3f, 0.32f), HeadUp = 0.1f, Snout = true, Ears = true, LegHeight = 0.42f, LegWidth = 0.1f, Tail = 0.4f, Speed = 2.6f, Damage = 12f, Health = 35f });
            l.Add(new Species { Name = "Ours brun", Temper = Temper.Neutral, Body = new Vector3(0.8f, 0.78f, 1.3f), BodyColor = C(0.42f, 0.28f, 0.18f), Head = new Vector3(0.5f, 0.46f, 0.45f), Snout = true, Ears = true, LegHeight = 0.42f, LegWidth = 0.22f, Tail = 0.08f, Speed = 1.8f, Damage = 22f, Health = 80f, Weight = 4f });
            l.Add(new Species { Name = "Ours polaire", Temper = Temper.Neutral, Biome = Biome.Snow, Body = new Vector3(0.85f, 0.8f, 1.4f), BodyColor = C(0.95f, 0.95f, 0.92f), Head = new Vector3(0.5f, 0.45f, 0.5f), Snout = true, Ears = true, LegHeight = 0.45f, LegWidth = 0.22f, Tail = 0.08f, Speed = 1.8f, Damage = 24f, Health = 90f, Weight = 4f });
            l.Add(new Species { Name = "Panda", Body = new Vector3(0.75f, 0.65f, 1.05f), BodyColor = C(0.95f, 0.95f, 0.93f), LegColor = C(0.1f, 0.1f, 0.1f), Head = new Vector3(0.5f, 0.45f, 0.42f), Ears = true, EyePatches = true, MarkColor = C(0.1f, 0.1f, 0.1f), LegHeight = 0.32f, LegWidth = 0.2f, Speed = 0.7f, Health = 60f, Weight = 3f });
            l.Add(new Species { Name = "Singe", Body = new Vector3(0.28f, 0.38f, 0.32f), BodyColor = C(0.45f, 0.32f, 0.2f), Head = new Vector3(0.26f, 0.26f, 0.24f), HeadColor = C(0.45f, 0.32f, 0.2f), MaskFace = true, Ears = true, HeadUp = 0.12f, LegHeight = 0.3f, LegWidth = 0.08f, Tail = 0.5f, TailUp = true, Hops = true, Speed = 2f, Health = 20f });
            l.Add(new Species { Name = "Lion", Temper = Temper.Hostile, Body = new Vector3(0.6f, 0.65f, 1.4f), BodyColor = C(0.85f, 0.65f, 0.35f), Head = new Vector3(0.42f, 0.42f, 0.42f), Mane = true, MarkColor = C(0.5f, 0.3f, 0.12f), Snout = true, Ears = true, LegHeight = 0.6f, LegWidth = 0.17f, Tail = 0.7f, TailTuft = true, Speed = 3.2f, Damage = 25f, Health = 90f, Weight = 3f, Biome = Biome.Desert });
            l.Add(new Species { Name = "Tigre", Temper = Temper.Hostile, Body = new Vector3(0.58f, 0.6f, 1.5f), BodyColor = C(0.95f, 0.52f, 0.15f), BellyColor = C(0.95f, 0.92f, 0.85f), Stripes = 7, MarkColor = C(0.1f, 0.08f, 0.06f), Head = new Vector3(0.42f, 0.4f, 0.4f), Snout = true, Ears = true, LegHeight = 0.58f, LegWidth = 0.17f, Tail = 0.8f, Speed = 3.3f, Damage = 27f, Health = 95f, Weight = 3f });
            l.Add(new Species { Name = "Zèbre", Body = new Vector3(0.55f, 0.6f, 1.25f), BodyColor = C(0.95f, 0.95f, 0.95f), Stripes = 9, MarkColor = C(0.08f, 0.08f, 0.08f), Neck = 0.55f, NeckTilt = 35f, Head = new Vector3(0.26f, 0.3f, 0.52f), HorseMane = true, Ears = true, LegHeight = 0.8f, LegWidth = 0.14f, Tail = 0.5f, TailColor = C(0.1f, 0.1f, 0.1f), Speed = 2.8f, Health = 45f, Weight = 3f, Biome = Biome.Desert });
            l.Add(new Species { Name = "Girafe", Body = new Vector3(0.6f, 0.7f, 1.15f), BodyColor = C(0.95f, 0.8f, 0.4f), Spots = 14, MarkColor = C(0.55f, 0.32f, 0.12f), Neck = 1.7f, NeckTilt = 15f, Head = new Vector3(0.22f, 0.24f, 0.48f), Ossicones = true, Ears = true, LegHeight = 1.45f, LegWidth = 0.13f, Tail = 0.6f, TailTuft = true, Speed = 1.6f, Health = 70f, Weight = 4f, Biome = Biome.Desert });
            l.Add(new Species { Name = "Éléphant", Temper = Temper.Neutral, Body = new Vector3(1.4f, 1.35f, 2.2f), BodyColor = C(0.55f, 0.55f, 0.58f), Head = new Vector3(0.95f, 0.95f, 0.75f), HeadUp = 0.35f, BigEars = true, Trunk = true, Tusks = true, LegHeight = 1.05f, LegWidth = 0.4f, Tail = 0.5f, Speed = 1f, Damage = 35f, Health = 200f, Weight = 6f, Biome = Biome.Desert });
            l.Add(new Species { Name = "Hippopotame", Temper = Temper.Neutral, Habitat = Habitat.Amphibious, Biome = Biome.Water, Body = new Vector3(1.1f, 0.9f, 1.9f), BodyColor = C(0.55f, 0.45f, 0.55f), BellyColor = C(0.85f, 0.6f, 0.62f), Head = new Vector3(0.8f, 0.65f, 0.8f), Ears = true, LegHeight = 0.32f, LegWidth = 0.3f, Tail = 0.12f, Speed = 1.2f, Damage = 30f, Health = 150f, Weight = 5f });
            l.Add(new Species { Name = "Rhinocéros", Temper = Temper.Neutral, Biome = Biome.Desert, Body = new Vector3(0.95f, 0.9f, 1.8f), BodyColor = C(0.58f, 0.56f, 0.55f), Head = new Vector3(0.55f, 0.5f, 0.75f), Horn = true, Ears = true, LegHeight = 0.5f, LegWidth = 0.26f, Tail = 0.2f, Speed = 2f, Damage = 32f, Health = 150f, Weight = 5f });
            l.Add(new Species { Name = "Chameau", Biome = Biome.Desert, Body = new Vector3(0.55f, 0.65f, 1.3f), BodyColor = C(0.85f, 0.68f, 0.42f), DoubleHump = true, Neck = 0.65f, NeckTilt = 55f, Head = new Vector3(0.24f, 0.26f, 0.46f), Ears = true, LegHeight = 0.95f, LegWidth = 0.13f, Tail = 0.3f, Speed = 1.4f, Health = 60f, Weight = 4f });
            l.Add(new Species { Name = "Kangourou", Biome = Biome.Desert, Body = new Vector3(0.38f, 0.62f, 0.45f), BodyColor = C(0.75f, 0.5f, 0.3f), BellyColor = C(0.9f, 0.75f, 0.55f), Head = new Vector3(0.22f, 0.26f, 0.3f), HeadUp = 0.25f, LongEars = true, Legs = 2, LegHeight = 0.45f, LegWidth = 0.14f, Tail = 0.7f, Hops = true, Speed = 2.6f, Health = 35f });
            l.Add(new Species { Name = "Autruche", Biome = Biome.Desert, Body = new Vector3(0.6f, 0.5f, 0.8f), BodyColor = C(0.12f, 0.1f, 0.1f), Neck = 0.85f, NeckTilt = 0f, NeckColor = C(0.85f, 0.65f, 0.6f), Head = new Vector3(0.14f, 0.15f, 0.2f), HeadColor = C(0.85f, 0.65f, 0.6f), Beak = true, Legs = 2, LegHeight = 1f, LegWidth = 0.07f, LegColor = C(0.85f, 0.65f, 0.6f), Wings = 0.35f, WingColor = C(0.95f, 0.95f, 0.95f), Tail = 0.2f, TailColor = Color.white, TailUp = true, Speed = 3.6f, Health = 40f });
            l.Add(new Species { Name = "Pingouin", Habitat = Habitat.Amphibious, Biome = Biome.Snow, Body = new Vector3(0.36f, 0.58f, 0.34f), BodyColor = C(0.1f, 0.1f, 0.12f), BellyColor = C(0.97f, 0.97f, 0.97f), Head = new Vector3(0.26f, 0.24f, 0.26f), HeadUp = 0.1f, Beak = true, Legs = 2, LegHeight = 0.08f, LegWidth = 0.08f, LegColor = C(0.95f, 0.6f, 0.15f), Wings = 0.25f, Speed = 0.8f, Health = 15f });
            l.Add(new Species { Name = "Tortue", Habitat = Habitat.Amphibious, Biome = Biome.Water, Body = new Vector3(0.5f, 0.2f, 0.6f), BodyColor = C(0.4f, 0.6f, 0.3f), Shell = true, MarkColor = C(0.3f, 0.42f, 0.2f), Head = new Vector3(0.16f, 0.14f, 0.2f), LegHeight = 0.08f, LegWidth = 0.1f, Speed = 0.5f, Health = 40f });
            l.Add(new Species { Name = "Grenouille", Habitat = Habitat.Amphibious, Biome = Biome.Water, Body = new Vector3(0.24f, 0.14f, 0.28f), BodyColor = C(0.4f, 0.7f, 0.25f), BellyColor = C(0.85f, 0.9f, 0.6f), Head = new Vector3(0.22f, 0.12f, 0.14f), LegHeight = 0.05f, LegWidth = 0.06f, Hops = true, Speed = 1.4f, Health = 6f });
            l.Add(new Species { Name = "Crabe", Habitat = Habitat.Amphibious, Biome = Biome.Water, Body = new Vector3(0.4f, 0.15f, 0.3f), BodyColor = C(0.85f, 0.3f, 0.15f), Head = new Vector3(0.01f, 0.01f, 0.01f), Claws = true, Legs = 6, LegHeight = 0.1f, LegWidth = 0.04f, Speed = 0.8f, Health = 10f });
            l.Add(new Species { Name = "Crocodile", Temper = Temper.Hostile, Habitat = Habitat.Amphibious, Biome = Biome.Water, Body = new Vector3(0.6f, 0.3f, 1.8f), BodyColor = C(0.25f, 0.38f, 0.2f), BellyColor = C(0.75f, 0.75f, 0.55f), Head = new Vector3(0.42f, 0.22f, 0.75f), HeadUp = -0.05f, LegHeight = 0.15f, LegWidth = 0.13f, Tail = 1.2f, Speed = 2f, Damage = 30f, Health = 100f, Weight = 3f });
            // ── Animaux volants
            l.Add(new Species { Name = "Perroquet", Habitat = Habitat.Air, Body = new Vector3(0.15f, 0.25f, 0.16f), BodyColor = C(0.9f, 0.15f, 0.12f), Head = new Vector3(0.13f, 0.13f, 0.13f), HeadUp = 0.1f, Beak = true, Legs = 2, LegHeight = 0.05f, LegWidth = 0.02f, LegColor = C(0.3f, 0.3f, 0.3f), Wings = 0.22f, WingColor = C(0.15f, 0.4f, 0.9f), Tail = 0.2f, TailColor = C(0.95f, 0.8f, 0.1f), Speed = 3f, Health = 8f });
            l.Add(new Species { Name = "Abeille", Habitat = Habitat.Air, Temper = Temper.Neutral, Body = new Vector3(0.2f, 0.18f, 0.28f), BodyColor = C(0.98f, 0.8f, 0.15f), Stripes = 3, MarkColor = C(0.1f, 0.08f, 0.05f), Head = new Vector3(0.14f, 0.14f, 0.1f), HeadColor = C(0.15f, 0.12f, 0.08f), Legs = 0, Wings = 0.16f, WingColor = new Color(0.9f, 0.95f, 1f), Translucent = true, Speed = 2.2f, Damage = 5f, Health = 5f });
            l.Add(new Species { Name = "Chauve-souris", Habitat = Habitat.Air, Body = new Vector3(0.14f, 0.16f, 0.14f), BodyColor = C(0.3f, 0.22f, 0.18f), Head = new Vector3(0.12f, 0.12f, 0.12f), Ears = true, Legs = 0, Wings = 0.3f, WingColor = C(0.18f, 0.13f, 0.1f), Speed = 3.5f, Health = 5f });
            l.Add(new Species { Name = "Aigle", Habitat = Habitat.Air, Body = new Vector3(0.3f, 0.3f, 0.6f), BodyColor = C(0.35f, 0.24f, 0.15f), Head = new Vector3(0.2f, 0.2f, 0.22f), HeadColor = Color.white, HeadUp = 0.08f, Beak = true, Legs = 2, LegHeight = 0.08f, LegWidth = 0.04f, LegColor = C(0.95f, 0.8f, 0.2f), Wings = 0.8f, Tail = 0.25f, TailColor = Color.white, Speed = 5f, Health = 20f });
            // ── Animaux marins
            l.Add(new Species { Name = "Poisson", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(0.14f, 0.22f, 0.45f), BodyColor = C(0.72f, 0.62f, 0.45f), BellyColor = C(0.9f, 0.88f, 0.8f), Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, TailFin = true, VerticalTailFin = true, DorsalFin = true, Speed = 1.6f, Health = 5f });
            l.Add(new Species { Name = "Saumon", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(0.15f, 0.24f, 0.6f), BodyColor = C(0.85f, 0.4f, 0.35f), BellyColor = C(0.9f, 0.75f, 0.65f), Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, TailFin = true, VerticalTailFin = true, DorsalFin = true, Speed = 2.2f, Health = 6f });
            l.Add(new Species { Name = "Poisson tropical", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(0.07f, 0.2f, 0.24f), BodyColor = C(1f, 0.5f, 0.1f), Stripes = 2, MarkColor = Color.white, Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, TailFin = true, VerticalTailFin = true, DorsalFin = true, Speed = 1.4f, Health = 3f });
            l.Add(new Species { Name = "Calamar", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(0.38f, 0.38f, 0.55f), BodyColor = C(0.2f, 0.3f, 0.5f), Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, Tentacles = 8, TentacleLength = 0.5f, Speed = 1f, Health = 15f });
            l.Add(new Species { Name = "Méduse", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(0.45f, 0.3f, 0.45f), BodyColor = new Color(0.95f, 0.5f, 0.8f), Translucent = true, Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, Tentacles = 6, TentacleLength = 0.6f, Speed = 0.4f, Health = 5f });
            l.Add(new Species { Name = "Axolotl", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(0.2f, 0.12f, 0.42f), BodyColor = C(0.98f, 0.65f, 0.75f), Head = new Vector3(0.22f, 0.12f, 0.16f), Gills = true, MarkColor = C(0.9f, 0.3f, 0.45f), LegHeight = 0.05f, LegWidth = 0.05f, Tail = 0.25f, Speed = 0.9f, Health = 10f });
            l.Add(new Species { Name = "Dauphin", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(0.45f, 0.45f, 1.8f), BodyColor = C(0.5f, 0.58f, 0.68f), BellyColor = C(0.88f, 0.9f, 0.92f), Head = new Vector3(0.18f, 0.16f, 0.3f), HeadUp = -0.08f, Legs = 0, DorsalFin = true, TailFin = true, SideFins = true, Speed = 4f, Health = 40f, Weight = 2f });
            l.Add(new Species { Name = "Requin", Habitat = Habitat.Water, Temper = Temper.Hostile, Biome = Biome.Water, Body = new Vector3(0.7f, 0.7f, 2.8f), BodyColor = C(0.45f, 0.5f, 0.55f), BellyColor = C(0.92f, 0.92f, 0.92f), Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, DorsalFin = true, TailFin = true, VerticalTailFin = true, SideFins = true, Speed = 3.6f, Damage = 35f, Health = 120f, Weight = 4f });
            l.Add(new Species { Name = "Orque", Habitat = Habitat.Water, Temper = Temper.Neutral, Biome = Biome.Water, Body = new Vector3(1f, 1.1f, 4.2f), BodyColor = C(0.08f, 0.08f, 0.1f), BellyColor = C(0.97f, 0.97f, 0.97f), Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, DorsalFin = true, TailFin = true, SideFins = true, Speed = 3.4f, Damage = 40f, Health = 250f, Weight = 6f });
            l.Add(new Species { Name = "Baleine", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(2.4f, 2.2f, 9f), BodyColor = C(0.32f, 0.42f, 0.55f), BellyColor = C(0.75f, 0.78f, 0.82f), Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, DorsalFin = true, TailFin = true, SideFins = true, Speed = 1.4f, Health = 600f, Weight = 10f });
            l.Add(new Species { Name = "Raie manta", Habitat = Habitat.Water, Biome = Biome.Water, Body = new Vector3(0.5f, 0.15f, 1f), BodyColor = C(0.15f, 0.18f, 0.25f), BellyColor = C(0.9f, 0.9f, 0.9f), Head = new Vector3(0.01f, 0.01f, 0.01f), Legs = 0, Wings = 0.9f, Tail = 0.7f, Speed = 1.6f, Health = 50f, Weight = 2f });
            // ── Familiers : chiens et chats de races et couleurs variées (mode Live : un par abonné)
            Species Dog(string n, Vector3 body, Color c, float leg, System.Action<Species> extra = null)
            {
                var d = new Species { Name = "Chien " + n, PetKind = "Chien", Temper = Temper.Companion, Body = body, BodyColor = c,
                    Head = new Vector3(body.x * 0.92f, body.x * 0.9f, body.x), HeadUp = 0.1f, Snout = true, FloppyEars = true, LegHeight = leg, LegWidth = Mathf.Max(0.05f, body.x * 0.3f),
                    Tail = body.z * 0.4f, TailUp = true, Speed = 2.6f, Health = 60f };
                extra?.Invoke(d); l.Add(d); Dogs.Add(d); return d;
            }
            Species Cat(string n, Color c, System.Action<Species> extra = null)
            {
                var k = new Species { Name = "Chat " + n, PetKind = "Chat", Temper = Temper.Companion, Body = new Vector3(0.22f, 0.25f, 0.5f), BodyColor = c,
                    Head = new Vector3(0.22f, 0.2f, 0.2f), HeadUp = 0.08f, Ears = true, LegHeight = 0.22f, LegWidth = 0.07f, Tail = 0.42f, TailUp = true, Speed = 2f, Health = 30f,
                    EyeColor = C(0.55f, 0.75f, 0.2f) };
                extra?.Invoke(k); l.Add(k); Cats.Add(k); return k;
            }
            Dog("labrador sable", new Vector3(0.32f, 0.36f, 0.75f), C(0.88f, 0.72f, 0.45f), 0.34f);
            Dog("labrador noir", new Vector3(0.32f, 0.36f, 0.75f), C(0.1f, 0.09f, 0.09f), 0.34f, d => d.EyeColor = C(0.35f, 0.2f, 0.08f));
            Dog("labrador chocolat", new Vector3(0.32f, 0.36f, 0.75f), C(0.38f, 0.22f, 0.12f), 0.34f);
            Dog("golden retriever", new Vector3(0.33f, 0.37f, 0.78f), C(0.9f, 0.62f, 0.3f), 0.35f, d => { d.FluffyTail = true; d.TailUp = false; });
            Dog("berger allemand", new Vector3(0.33f, 0.38f, 0.82f), C(0.72f, 0.48f, 0.25f), 0.38f, d => { d.FloppyEars = false; d.Ears = true; d.HeadColor = C(0.55f, 0.35f, 0.18f); d.MarkColor = C(0.08f, 0.07f, 0.06f); d.Spots = 3; d.TailColor = C(0.1f, 0.08f, 0.07f); });
            Dog("husky", new Vector3(0.32f, 0.37f, 0.78f), C(0.5f, 0.52f, 0.56f), 0.37f, d => { d.FloppyEars = false; d.Ears = true; d.BellyColor = C(0.95f, 0.95f, 0.95f); d.EyeColor = C(0.35f, 0.65f, 1f); d.FluffyTail = true; });
            Dog("dalmatien", new Vector3(0.3f, 0.36f, 0.76f), C(0.97f, 0.97f, 0.95f), 0.4f, d => { d.Spots = 12; d.MarkColor = C(0.05f, 0.05f, 0.05f); });
            Dog("corgi", new Vector3(0.3f, 0.28f, 0.62f), C(0.92f, 0.55f, 0.22f), 0.14f, d => { d.FloppyEars = false; d.Ears = true; d.BellyColor = C(0.97f, 0.95f, 0.9f); d.Tail = 0.08f; });
            Dog("teckel", new Vector3(0.2f, 0.22f, 0.65f), C(0.55f, 0.28f, 0.12f), 0.1f, d => d.Speed = 2.2f);
            Dog("carlin", new Vector3(0.24f, 0.24f, 0.4f), C(0.85f, 0.75f, 0.58f), 0.17f, d => { d.HeadColor = C(0.2f, 0.17f, 0.15f); d.Tail = 0.08f; d.Speed = 2f; });
            Dog("chihuahua", new Vector3(0.14f, 0.15f, 0.28f), C(0.9f, 0.78f, 0.6f), 0.13f, d => { d.FloppyEars = false; d.BigEars = true; d.Speed = 2.4f; });
            Dog("caniche blanc", new Vector3(0.24f, 0.28f, 0.5f), C(0.97f, 0.96f, 0.93f), 0.3f, d => d.FluffyTail = true);
            Dog("border collie", new Vector3(0.28f, 0.33f, 0.7f), C(0.08f, 0.08f, 0.08f), 0.33f, d => { d.BellyColor = C(0.97f, 0.97f, 0.97f); d.FluffyTail = true; });
            Dog("shiba", new Vector3(0.27f, 0.3f, 0.6f), C(0.88f, 0.5f, 0.2f), 0.27f, d => { d.FloppyEars = false; d.Ears = true; d.BellyColor = C(0.97f, 0.93f, 0.85f); d.FluffyTail = true; });
            Cat("roux tigré", C(0.95f, 0.6f, 0.25f), k => { k.Stripes = 4; k.MarkColor = C(0.75f, 0.4f, 0.15f); });
            Cat("noir", C(0.07f, 0.07f, 0.08f), k => k.EyeColor = C(0.95f, 0.8f, 0.15f));
            Cat("blanc", C(0.97f, 0.97f, 0.96f), k => k.EyeColor = C(0.3f, 0.6f, 1f));
            Cat("gris", C(0.52f, 0.54f, 0.58f), k => k.EyeColor = C(0.95f, 0.65f, 0.15f));
            Cat("siamois", C(0.93f, 0.87f, 0.75f), k => { k.HeadColor = C(0.3f, 0.22f, 0.18f); k.LegColor = C(0.3f, 0.22f, 0.18f); k.TailColor = C(0.3f, 0.22f, 0.18f); k.EyeColor = C(0.3f, 0.55f, 1f); });
            Cat("calico", C(0.97f, 0.95f, 0.92f), k => { k.Spots = 7; k.MarkColor = C(0.9f, 0.5f, 0.2f); k.TailColor = C(0.12f, 0.1f, 0.09f); });
            Cat("tigré gris", C(0.6f, 0.58f, 0.55f), k => { k.Stripes = 5; k.MarkColor = C(0.22f, 0.2f, 0.19f); });
            Cat("persan", C(0.95f, 0.93f, 0.9f), k => { k.Body = new Vector3(0.27f, 0.28f, 0.48f); k.FluffyTail = true; k.EyeColor = C(0.95f, 0.6f, 0.15f); });
            Cat("bengal", C(0.88f, 0.62f, 0.3f), k => { k.Spots = 10; k.MarkColor = C(0.2f, 0.12f, 0.06f); });
            Cat("smoking", C(0.08f, 0.08f, 0.09f), k => { k.BellyColor = C(0.97f, 0.97f, 0.97f); k.LegColor = C(0.97f, 0.97f, 0.97f); });
            Cat("chartreux", C(0.42f, 0.47f, 0.55f), k => k.EyeColor = C(0.95f, 0.7f, 0.1f));
            Cat("crème", C(0.96f, 0.85f, 0.65f), k => { k.Stripes = 3; k.MarkColor = C(0.88f, 0.7f, 0.45f); });
            Cat("sphynx", C(0.88f, 0.72f, 0.68f), k => { k.BigEars = true; k.Ears = false; });
            return l;
        }
    }
}
