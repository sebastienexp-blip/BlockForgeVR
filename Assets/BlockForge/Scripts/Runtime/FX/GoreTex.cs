using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Textures procédurales du mode gore. Les tranches utilisent des UV radiales : centre = (0.5, 0.5),
    /// bord de la coupe = cercle de rayon 0.5. On y dessine donc des couches concentriques (peau, graisse, muscle, os).
    /// </summary>
    public static class GoreTex
    {
        static Texture2D _limb, _torso, _head, _animal, _splat, _pool, _gash, _bruise;
        public static Texture2D Limb => _limb ? _limb : (_limb = MakeLimb());
        public static Texture2D Torso => _torso ? _torso : (_torso = MakeTorso(false));
        public static Texture2D AnimalBody => _animal ? _animal : (_animal = MakeTorso(true));
        public static Texture2D Head => _head ? _head : (_head = MakeHead());
        public static Texture2D Splat => _splat ? _splat : (_splat = MakeSplat(false));
        public static Texture2D Pool => _pool ? _pool : (_pool = MakeSplat(true));
        public static Texture2D Gash => _gash ? _gash : (_gash = MakeGash());
        public static Texture2D Bruise => _bruise ? _bruise : (_bruise = MakeBruise());

        static readonly Color Skin = new Color(0.86f, 0.62f, 0.52f);
        static readonly Color Fat = new Color(0.96f, 0.86f, 0.55f);
        static readonly Color Muscle = new Color(0.62f, 0.08f, 0.08f);
        static readonly Color MuscleDark = new Color(0.42f, 0.04f, 0.05f);
        static readonly Color BoneC = new Color(0.93f, 0.9f, 0.8f);
        static readonly Color Marrow = new Color(0.5f, 0.12f, 0.08f);

        static float N(float x, float y, float f, float seed) => Mathf.PerlinNoise(x * f + seed, y * f + seed * 0.7f);

        static Texture2D New(int s, bool alpha)
        {
            return new Texture2D(s, s, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 2 };
        }

        /// <summary>Muscle strié avec ses fascias (fines lignes plus claires) et ses vaisseaux.</summary>
        static Color MuscleAt(float x, float y, float seed)
        {
            float fib = N(x, y, 22f, seed);
            float fas = Mathf.Abs(N(x, y, 5f, seed + 3f) - 0.5f);
            var c = Color.Lerp(MuscleDark, Muscle, fib);
            if (fas < 0.025f) c = Color.Lerp(c, new Color(0.85f, 0.7f, 0.65f), 0.7f);   // fascia (membrane)
            if (N(x, y, 40f, seed + 9f) > 0.82f) c = Color.Lerp(c, new Color(0.3f, 0.02f, 0.03f), 0.6f); // petit vaisseau
            return c;
        }

        static Color Ring(float r, float x, float y, float skinW, float fatW)
        {
            if (r > 1f - skinW) return Color.Lerp(Skin, new Color(0.7f, 0.42f, 0.36f), (r - (1f - skinW)) / skinW);
            if (r > 1f - skinW - fatW) return Color.Lerp(Fat, new Color(0.98f, 0.92f, 0.65f), N(x, y, 30f, 4f));
            return Color.clear;
        }

        static Texture2D MakeLimb()
        {
            const int S = 128;
            var t = New(S, false);
            var px = new Color[S * S];
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float x = (i + 0.5f) / S * 2f - 1f, y = (j + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(x * x + y * y) * (1f + (N(x, y, 3f, 1f) - 0.5f) * 0.08f);
                    Color c = Ring(r, x, y, 0.06f, 0.12f);
                    if (c.a == 0f)
                    {
                        // Os au centre (légèrement décentré, comme le fémur ou l'humérus) : couronne corticale + moelle
                        float bx = x - 0.06f, by = y + 0.04f;
                        float br = Mathf.Sqrt(bx * bx + by * by);
                        if (br < 0.11f) c = Color.Lerp(Marrow, new Color(0.65f, 0.25f, 0.15f), N(x, y, 25f, 2f));
                        else if (br < 0.2f) c = Color.Lerp(BoneC, new Color(0.85f, 0.8f, 0.68f), N(x, y, 20f, 5f));
                        else if (br < 0.23f) c = new Color(0.75f, 0.45f, 0.4f); // périoste
                        else c = MuscleAt(x, y, 0f);
                    }
                    c.a = 1f;
                    px[j * S + i] = c;
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }

        /// <summary>Torse : peau, graisse, muscles, côtes coupées, colonne, poumons / foie / intestins enroulés.</summary>
        static Texture2D MakeTorso(bool animal)
        {
            const int S = 128;
            var t = New(S, false);
            var px = new Color[S * S];
            var lung = new Color(0.84f, 0.45f, 0.5f);
            var liver = new Color(0.36f, 0.07f, 0.06f);
            var gut = new Color(0.85f, 0.6f, 0.55f);
            var heart = new Color(0.5f, 0.06f, 0.07f);
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float x = (i + 0.5f) / S * 2f - 1f, y = (j + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(x * x + y * y) * (1f + (N(x, y, 3f, 7f) - 0.5f) * 0.06f);
                    Color c = Ring(r, x, y, animal ? 0.07f : 0.05f, animal ? 0.06f : 0.08f);
                    if (c.a == 0f)
                    {
                        float ang = Mathf.Atan2(y, x);
                        if (r > 0.74f) c = MuscleAt(x, y, 11f);
                        else if (r > 0.64f)
                        {
                            // Côtes tranchées : os blanc régulièrement espacé, muscle intercostal entre
                            float rib = Mathf.Repeat(ang / (Mathf.PI * 2f) * 16f, 1f);
                            c = rib < 0.42f ? Color.Lerp(BoneC, Marrow, Mathf.Abs(r - 0.69f) < 0.015f ? 0.6f : 0f) : MuscleAt(x, y, 13f);
                        }
                        else if (r > 0.6f) c = new Color(0.8f, 0.6f, 0.58f); // plèvre / péritoine
                        else
                        {
                            // Colonne vertébrale (vers le dos) puis organes
                            float sx = x, sy = y + 0.45f;
                            float sr = Mathf.Sqrt(sx * sx + sy * sy);
                            if (sr < 0.12f) c = sr < 0.06f ? new Color(0.9f, 0.85f, 0.7f) : BoneC; // vertèbre et moelle épinière
                            else if (sr < 0.15f) c = MuscleDark;
                            else
                            {
                                float o = N(x, y, 3.2f, animal ? 21f : 17f);
                                float loops = Mathf.Sin(N(x, y, 9f, 5f) * 40f);
                                if (o < 0.38f) c = Color.Lerp(lung, lung * 0.8f, N(x, y, 30f, 3f));              // poumon spongieux
                                else if (o < 0.5f) c = Color.Lerp(liver, liver * 1.3f, N(x, y, 18f, 4f));        // foie
                                else if (o < 0.56f) c = heart;                                                   // cœur / gros vaisseaux
                                else c = loops > 0.6f ? gut * 0.8f : Color.Lerp(gut, new Color(0.95f, 0.75f, 0.65f), N(x, y, 14f, 8f)); // anses intestinales
                                if (N(x, y, 50f, 2f) > 0.84f) c = Color.Lerp(c, new Color(0.35f, 0.02f, 0.03f), 0.7f); // sang
                            }
                        }
                    }
                    c.a = 1f;
                    px[j * S + i] = c;
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }

        /// <summary>Tête : peau, crâne, méninges, cerveau avec ses circonvolutions (matière grise et blanche).</summary>
        static Texture2D MakeHead()
        {
            const int S = 128;
            var t = New(S, false);
            var px = new Color[S * S];
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float x = (i + 0.5f) / S * 2f - 1f, y = (j + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(x * x + y * y) * (1f + (N(x, y, 3f, 9f) - 0.5f) * 0.05f);
                    Color c;
                    if (r > 0.95f) c = Skin;
                    else if (r > 0.9f) c = MuscleDark;
                    else if (r > 0.78f) c = Color.Lerp(BoneC, new Color(0.8f, 0.72f, 0.6f), Mathf.Abs(r - 0.84f) < 0.02f ? 0.8f : N(x, y, 25f, 1f) * 0.4f); // crâne (diploé au milieu)
                    else if (r > 0.75f) c = new Color(0.55f, 0.1f, 0.1f); // méninges
                    else
                    {
                        float gyri = Mathf.Abs(Mathf.Sin(N(x, y, 4f, 2f) * 28f + N(x, y, 9f, 6f) * 6f));
                        var grey = new Color(0.78f, 0.6f, 0.6f);
                        var white = new Color(0.93f, 0.86f, 0.82f);
                        c = r < 0.45f ? Color.Lerp(white, grey, gyri * 0.4f) : Color.Lerp(grey * 0.85f, grey, gyri);
                        if (gyri < 0.12f) c = new Color(0.55f, 0.25f, 0.27f); // sillons
                        if (Mathf.Abs(x) < 0.02f) c = new Color(0.5f, 0.15f, 0.15f);    // scissure entre les hémisphères
                    }
                    c.a = 1f;
                    px[j * S + i] = c;
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }

        /// <summary>Tache de sang (bords irréguliers, gouttelettes autour) ou flaque (ronde, plus épaisse au centre).</summary>
        static Texture2D MakeSplat(bool pool)
        {
            const int S = 96;
            var t = New(S, true);
            var px = new Color[S * S];
            var rng = new System.Random(pool ? 5 : 3);
            var sat = new Vector3[pool ? 3 : 14];
            for (int k = 0; k < sat.Length; k++)
            {
                float a = (float)rng.NextDouble() * 6.283f, d = 0.45f + (float)rng.NextDouble() * 0.45f;
                sat[k] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.03f + (float)rng.NextDouble() * (pool ? 0.15f : 0.07f));
            }
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float x = (i + 0.5f) / S * 2f - 1f, y = (j + 0.5f) / S * 2f - 1f;
                    float ang = Mathf.Atan2(y, x);
                    float edge = (pool ? 0.82f : 0.5f) + 0.12f * Mathf.Sin(ang * 5f + 1f) * (pool ? 0.4f : 1f) + 0.08f * Mathf.Sin(ang * 11f + 2f) + (N(x, y, 4f, 1f) - 0.5f) * 0.2f;
                    float r = Mathf.Sqrt(x * x + y * y);
                    float a = Mathf.Clamp01((edge - r) * 30f);
                    foreach (var s in sat)
                    {
                        float d = Mathf.Sqrt((x - s.x) * (x - s.x) + (y - s.y) * (y - s.y));
                        a = Mathf.Max(a, Mathf.Clamp01((s.z - d) * 60f));
                    }
                    // Plus sombre et opaque au centre, rebord légèrement plus foncé (sang qui sèche)
                    float shade = Mathf.Lerp(1.15f, 0.8f, Mathf.Clamp01(r / Mathf.Max(0.1f, edge))) * (0.9f + N(x, y, 12f, 3f) * 0.2f);
                    if (Mathf.Abs(edge - r) < 0.04f) shade *= 0.75f;
                    px[j * S + i] = new Color(shade, shade, shade, a * (pool ? 0.95f : 0.92f));
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }

        /// <summary>Entaille : fente sombre au centre, lèvres rouge vif, peau irritée autour (allongée sur V).</summary>
        static Texture2D MakeGash()
        {
            const int S = 64;
            var t = New(S, true);
            var px = new Color[S * S];
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float x = (i + 0.5f) / S * 2f - 1f, y = (j + 0.5f) / S * 2f - 1f;
                    float w = (1f - y * y) * 0.55f * (0.85f + N(x, y, 6f, 2f) * 0.3f); // demi-largeur de la plaie
                    float d = Mathf.Abs(x) / Mathf.Max(0.01f, w);
                    Color c; float a;
                    if (d < 0.35f) { c = new Color(0.16f, 0.0f, 0.01f); a = 1f; }                  // profondeur
                    else if (d < 0.75f) { c = Color.Lerp(new Color(0.7f, 0.06f, 0.06f), new Color(0.45f, 0.02f, 0.02f), N(x, y, 20f, 4f)); a = 1f; } // chair
                    else if (d < 1f) { c = new Color(0.55f, 0.12f, 0.1f); a = 0.9f; }              // lèvres
                    else { c = new Color(0.5f, 0.05f, 0.05f); a = Mathf.Clamp01(1f - (d - 1f) * 1.2f) * 0.55f * (1f - y * y); } // sang étalé
                    px[j * S + i] = new Color(c.r, c.g, c.b, a);
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }

        /// <summary>Hématome / chair éclatée par un coup : bleu-violet sur les bords, rouge et écorché au centre.</summary>
        static Texture2D MakeBruise()
        {
            const int S = 64;
            var t = New(S, true);
            var px = new Color[S * S];
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float x = (i + 0.5f) / S * 2f - 1f, y = (j + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(x * x + y * y) * (1f + (N(x, y, 4f, 6f) - 0.5f) * 0.5f);
                    var c = Color.Lerp(new Color(0.55f, 0.06f, 0.08f), new Color(0.3f, 0.12f, 0.3f), Mathf.Clamp01(r * 1.4f));
                    if (r < 0.32f) c = Color.Lerp(new Color(0.62f, 0.05f, 0.05f), c, Mathf.Clamp01((r - 0.18f) / 0.14f)); // écorchure au centre
                    float a = Mathf.Clamp01((1f - r) * 1.8f) * 0.85f;
                    px[j * S + i] = new Color(c.r, c.g, c.b, a);
                }
            t.SetPixels(px); t.Apply(true, true);
            return t;
        }
    }
}
