using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Tour du ciel : parcours vertical de 300 blocs, un bloc à la fois avec un vide entre chaque bloc, en spirale.
    /// Les blocs sont en verre teinté, de couleurs qui changent tous les 25 blocs de hauteur.
    /// Paliers dorés tous les 50 blocs (points de passage), plateforme du sommet à 300 blocs.
    /// Les blocs de la tour sont indestructibles (ils ne font pas partie du monde en cubes).
    /// </summary>
    public sealed class TowerCourse : MonoBehaviour
    {
        public static TowerCourse Instance { get; private set; }
        public const int TowerHeight = 300;

        public static int BaseY { get; private set; }
        public int Best { get; private set; }
        public Vector3 Checkpoint { get; private set; }
        public int CheckpointHeight { get; private set; }
        public Vector3 SummitPosition { get; private set; }
        readonly List<Vector3> _checkpoints = new List<Vector3>();
        float _nextCheck;

        /// <summary>Un parcours de la map (la tour de verre et les autres tours de styles différents).</summary>
        public sealed class Course { public string Name; public Vector3 Center; public int Base, Height, Best; public Vector3 Summit, Start; }
        public readonly List<Course> Courses = new List<Course>();

        /// <summary>Parcours le plus proche du joueur.</summary>
        public Course Nearest
        {
            get
            {
                Course best = null; float bd = float.MaxValue;
                var rig = VRRig.Instance;
                if (rig == null) return Courses.Count > 0 ? Courses[0] : null;
                foreach (var c in Courses)
                {
                    var d = c.Center - rig.transform.position; d.y = 0f;
                    if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = c; }
                }
                return best;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { VoxelWorld.WorldReady -= OnWorld; VoxelWorld.WorldReady += OnWorld; }

        static void OnWorld()
        {
            if (Instance != null) Destroy(Instance.gameObject);
            Instance = null;
            if (VoxelWorld.Instance != null && VoxelWorld.Instance.CurrentMap == 2) Build();
        }

        /// <summary>Hauteur du joueur sur la tour (0 au pied, 300 au sommet).</summary>
        public static int PlayerHeight
        {
            get
            {
                if (VRRig.Instance == null) return 0;
                var c = Instance != null ? Instance.Nearest : null;
                return Mathf.Max(0, Mathf.FloorToInt(VRRig.Instance.transform.position.y - (c != null ? c.Base : BaseY)));
            }
        }

        static void Build()
        {
            var go = new GameObject("TourDuCiel");
            var t = go.AddComponent<TowerCourse>();
            Instance = t;
            var w = VoxelWorld.Instance;
            int cx = VoxelWorld.SizeX / 2, cz = VoxelWorld.SizeZ / 2;
            BaseY = w.SurfaceY(cx, cz);
            var rng = new System.Random(4242);
            var center = new Vector3(cx + 0.5f, 0, cz + 0.5f);

            // Départ : petite dalle au pied de la tour
            t.Courses.Add(new Course { Name = "Tour de verre", Center = center, Base = BaseY, Height = TowerHeight, Start = new Vector3(cx + 0.5f, BaseY, cz - 5.5f) });
            t.Sign(new Vector3(cx + 0.5f, BaseY + 2.6f, cz - 7.5f), "Tour de verre\n300 blocs", new Color(0.7f, 0.95f, 1f));
            t.Pad(new Vector3(cx + 0.5f, BaseY - 0.5f, cz - 5.5f), 3, new Color(0.35f, 0.35f, 0.38f), false, 0);
            t.Checkpoint = new Vector3(cx + 0.5f, BaseY, cz - 5.5f);

            float ang = -90f; // commence côté sud (vers le joueur)
            float radius = 5f;
            int h = 0;
            int i = 0;
            while (h < TowerHeight)
            {
                // Pas suivant : en général +1 bloc de hauteur et 2 de distance (un vide entre deux blocs),
                // parfois un saut plus long à plat
                bool longJump = h > 10 && rng.NextDouble() < 0.12;
                float dist = longJump ? 3f : 2f;
                int dh = longJump ? 0 : 1;
                radius = Mathf.Clamp(radius + (float)(rng.NextDouble() - 0.5) * 0.8f, 4f, 6f);
                ang += Mathf.Rad2Deg * 2f * Mathf.Asin(Mathf.Min(1f, dist / (2f * radius)));
                h += dh;
                i++;
                var p = center + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * radius, BaseY + h - 0.5f, Mathf.Sin(ang * Mathf.Deg2Rad) * radius);
                if (h >= TowerHeight)
                {
                    t.Pad(p, 5, new Color(1f, 1f, 1f), true, h);
                    t._checkpoints.Add(p + Vector3.up * 0.5f);
                    t.Summit(p + Vector3.up * 0.5f);
                    t.SummitPosition = p + Vector3.up * 0.5f;
                    t.Courses[0].Summit = t.SummitPosition;
                }
                else if (h % 50 == 0 && dh == 1)
                {
                    t.Pad(p, 3, new Color(1f, 0.82f, 0.25f), true, h);
                    t._checkpoints.Add(p + Vector3.up * 0.5f);
                }
                else t.Step(p, h, i);
            }

            // Les autres tours, chacune avec son style
            t.BuildStyled("Tour arc-en-ciel", center + new Vector3(-36f, 0, 0), 150, Style.Square, 11);
            t.BuildStyled("Tour de glace", center + new Vector3(36f, 0, 0), 200, Style.IceSpiral, 12);
            t.BuildStyled("Tour néon", center + new Vector3(0, 0, 36f), 250, Style.Neon, 13);
            t.BuildStyled("Tour de la forêt", center + new Vector3(-28f, 0, -28f), 120, Style.Forest, 14);
            t.BuildStyled("Tour du volcan", center + new Vector3(28f, 0, -28f), 180, Style.Volcano, 15);
            // Rassemble les blocs par matière : beaucoup moins d'objets à dessiner (fluidité sur le Quest)
            StaticBatchingUtility.Combine(go);
        }

        enum Style { Square, IceSpiral, Neon, Forest, Volcano }

        static readonly string[] Rainbow = { "rouge", "orange", "jaune", "vert clair", "vert", "cyan", "bleu clair", "bleu", "violet", "magenta", "rose" };
        static readonly Color[] NeonColors =
        {
            new Color(1f, 0.15f, 0.6f), new Color(0.1f, 0.95f, 1f), new Color(0.6f, 1f, 0.15f), new Color(1f, 0.85f, 0.1f),
            new Color(0.65f, 0.3f, 1f), new Color(1f, 0.4f, 0.1f),
        };

        static Block FindOr(string name, Block fallback) { var b = Blocks.Find(name); return b == Block.Stone && name != "Pierre" ? fallback : b; }

        /// <summary>Construit une tour de parcours d'un style donné (blocs espacés d'un vide, paliers tous les 50 blocs).</summary>
        void BuildStyled(string name, Vector3 c, int height, Style style, int seed)
        {
            var w = VoxelWorld.Instance;
            int baseY = w.SurfaceY(Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.z));
            var rng = new System.Random(seed);
            var course = new Course { Name = name, Center = c, Base = baseY, Height = height };
            Courses.Add(course);
            Block padBlock = Block.Gold;
            switch (style)
            {
                case Style.IceSpiral: padBlock = FindOr("Glace compacte", Block.Snow); break;
                case Style.Neon: padBlock = FindOr("Lanterne marine", Block.Glow); break;
                case Style.Forest: padBlock = FindOr("Planches de chêne", Block.Planks); break;
                case Style.Volcano: padBlock = Block.Obsidian; break;
            }
            // Départ et panneau
            var start = c + new Vector3(0f, baseY - 0.5f, -7f);
            Pad(start, 3, Color.gray, false, 0);
            course.Start = start + Vector3.up * 0.5f;
            Sign(c + new Vector3(0f, baseY + 2.6f, -9f), name + "\n" + height + " blocs", style == Style.Neon ? new Color(1f, 0.4f, 0.9f) : style == Style.Volcano ? new Color(1f, 0.55f, 0.2f) : style == Style.IceSpiral ? new Color(0.7f, 0.9f, 1f) : Color.white);

            float ang = -90f, radius = style == Style.IceSpiral ? 7f : style == Style.Volcano ? 4.5f : 3.5f;
            float sq = 0f; // position le long du carré
            int h = 0, i = 0, pass = 0, xi = 0, dir = 1;
            var log = FindOr("Bois de chêne", Block.Log);
            var leaves = new[] { FindOr("Feuilles de chêne", Block.Leaves), FindOr("Feuilles de bouleau", Block.Leaves), FindOr("Feuilles de cerisier", Block.Leaves) };
            while (h < height)
            {
                bool longJump = h > 8 && rng.NextDouble() < (style == Style.Volcano ? 0.25 : 0.1);
                float dist = longJump ? 3f : 2f;
                int dh = longJump ? 0 : 1;
                h += dh; i++;
                Vector3 p;
                switch (style)
                {
                    case Style.Square:
                    {
                        // Carré de 10 blocs de côté : on fait le tour en montant
                        sq = (sq + dist) % 40f;
                        float side = Mathf.Floor(sq / 10f), u = sq % 10f - 5f;
                        var off = side == 0 ? new Vector3(u, 0, -5) : side == 1 ? new Vector3(5, 0, u) : side == 2 ? new Vector3(-u, 0, 5) : new Vector3(-5, 0, -u);
                        p = c + off;
                        break;
                    }
                    case Style.Neon:
                    {
                        // Zigzag : va-et-vient sur une ligne, décalé à chaque passage pour ne jamais se cogner la tête
                        xi += dir;
                        if (xi > 3 || xi < -3) { dir = -dir; xi += 2 * dir; pass++; }
                        p = c + new Vector3(xi * dist, 0, (pass % 2) * 2.5f - 1.25f);
                        break;
                    }
                    default:
                    {
                        if (style == Style.IceSpiral) radius = Mathf.Clamp(radius + (float)(rng.NextDouble() - 0.5f) * 0.6f, 6f, 8f);
                        ang += Mathf.Rad2Deg * 2f * Mathf.Asin(Mathf.Min(1f, dist / (2f * radius)));
                        p = c + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * radius, 0, Mathf.Sin(ang * Mathf.Deg2Rad) * radius);
                        break;
                    }
                }
                p.y = baseY + h - 0.5f;
                if (style == Style.Forest) BlockCube(new Vector3(c.x, p.y, c.z), log); // tronc central
                if (h >= height)
                {
                    Pad(p, 5, Color.white, true, h, padBlock, height);
                    _checkpoints.Add(p + Vector3.up * 0.5f);
                    Summit(p + Vector3.up * 0.5f);
                    course.Summit = p + Vector3.up * 0.5f;
                }
                else if (h % 50 == 0 && dh == 1)
                {
                    Pad(p, 3, Color.yellow, true, h, padBlock, height);
                    _checkpoints.Add(p + Vector3.up * 0.5f);
                }
                else
                {
                    switch (style)
                    {
                        case Style.Square: BlockCube(p, FindOr("Laine " + Rainbow[i % Rainbow.Length], Block.WoolWhite)); break;
                        case Style.IceSpiral: BlockCube(p, i % 3 == 0 ? Block.Snow : i % 3 == 1 ? FindOr("Glace", Block.Snow) : FindOr("Glace compacte", Block.Snow)); break;
                        case Style.Neon: NeonCube(p, NeonColors[(h / 10) % NeonColors.Length]); break;
                        case Style.Forest: BlockCube(p, leaves[(h / 20) % leaves.Length]); break;
                        case Style.Volcano: BlockCube(p, i % 4 == 0 ? FindOr("Magma", Block.Glow) : i % 4 == 2 ? Block.Glow : Block.Obsidian); break;
                    }
                }
            }
        }

        /// <summary>Bloc lumineux du style néon (brille même la nuit).</summary>
        void NeonCube(Vector3 p, Color c)
        {
            var b = Cube(p, Vector3.one * 0.94f, c, true);
            b.name = "Néon";
            b.GetComponent<BoxCollider>().size = Vector3.one / 0.94f;
            // Cadre sombre autour du néon (comme un tube lumineux dans un boîtier)
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(frame.GetComponent<Collider>());
            frame.transform.SetParent(transform, false);
            frame.transform.position = p + Vector3.down * 0.47f;
            frame.transform.localScale = new Vector3(1f, 0.06f, 1f);
            frame.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.08f, 0.08f, 0.1f), 0.6f);
        }

        /// <summary>Panneau flottant (nom de la tour).</summary>
        void Sign(Vector3 pos, string text, Color col)
        {
            var txt = Player.WristDisplay.MakeText(transform, "Panneau", 0.045f, col, TextAnchor.MiddleCenter);
            txt.text = text;
            txt.transform.position = pos;
            txt.gameObject.AddComponent<FaceCamera>();
        }

        // Verre teinté : deux couleurs alternées par tranche de 25 blocs (du bas vers l'espace)
        static readonly string[] GlassBands =
        {
            "vert clair", "vert", "jaune", "orange", "rouge", "rose", "magenta", "violet",
            "bleu", "bleu clair", "cyan", "vert clair", "blanc", "gris clair", "jaune", "orange",
            "rouge", "magenta", "violet", "bleu", "bleu clair", "cyan", "blanc", "rose",
        };

        /// <summary>Bloc de verre d'une marche selon sa hauteur (deux teintes alternées par tranche de 25 blocs).</summary>
        public static Block GlassAt(int h, int i)
        {
            int band = Mathf.Clamp(h / 25, 0, GlassBands.Length / 2 - 1);
            var b = Blocks.Find("Verre " + GlassBands[band * 2 + (i & 1)]);
            return b == Block.Stone ? Blocks.Find("Verre") : b;
        }

        void Step(Vector3 p, int h, int i)
        {
            var b = BlockCube(p, GlassAt(h, i));
            b.name = "Marche " + h;
        }

        /// <summary>Un vrai bloc du jeu (même texture que dans le monde), solide et indestructible.</summary>
        GameObject BlockCube(Vector3 p, Block blk)
        {
            var g = new GameObject(Blocks.Get(blk).Name);
            g.layer = Layers.World;
            g.isStatic = true;
            g.transform.SetParent(transform, false);
            g.transform.position = p;
            g.AddComponent<MeshFilter>().sharedMesh = BlockMesh.Get(blk);
            var mr = g.AddComponent<MeshRenderer>();
            var atlas = TextureAtlas.Build();
            mr.sharedMaterial = Blocks.Get(blk).Transparent ? Mats.VoxelGlass(atlas) : Mats.Voxel(atlas);
            g.AddComponent<BoxCollider>().size = Vector3.one;
            return g;
        }

        GameObject Cube(Vector3 p, Vector3 size, Color c, bool glow)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.layer = Layers.World;
            b.isStatic = true;
            b.transform.SetParent(transform, false);
            b.transform.position = p;
            b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = glow ? Mats.Unlit(c) : Mats.Lit(c, 0.35f);
            return b;
        }

        void Pad(Vector3 p, int size, Color c, bool label, int h) => Pad(p, size, c, label, h, Block.Air, TowerHeight);

        void Pad(Vector3 p, int size, Color c, bool label, int h, Block custom, int total)
        {
            var blk = !label ? Blocks.Find("Pierre lisse") : h >= total ? Blocks.Find("Quartz sculpté") : custom != Block.Air ? custom : Block.Gold;
            int r = size / 2;
            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                    BlockCube(p + new Vector3(x, 0f, z), blk);
            if (!label) return;
            // Bordure lumineuse et numéro de palier flottant
            foreach (var o in new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) })
            {
                var l = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(l.GetComponent<Collider>());
                l.transform.SetParent(transform, false);
                l.transform.position = p + new Vector3(o.x * (size * 0.5f - 0.1f), 0.55f, o.z * (size * 0.5f - 0.1f));
                l.transform.localScale = new Vector3(0.2f, 0.12f, 0.2f);
                l.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(1f, 0.95f, 0.6f));
            }
            var txt = Player.WristDisplay.MakeText(transform, "Palier", 0.035f, h >= TowerHeight ? Color.white : new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleCenter);
            txt.text = h >= total ? "SOMMET\n" + total + " blocs" : h + " blocs";
            txt.transform.position = p + Vector3.up * 2.4f;
            txt.gameObject.AddComponent<FaceCamera>();
        }

        void Summit(Vector3 top)
        {
            // Balise lumineuse au sommet (visible de loin) + drapeau
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.transform.position = top + new Vector3(0, 12f, 0);
            beam.transform.localScale = new Vector3(0.35f, 24f, 0.35f);
            beam.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.7f, 0.9f, 1f));
            var pole = Cube(top + new Vector3(2f, 1.5f, 2f), new Vector3(0.12f, 3f, 0.12f), new Color(0.85f, 0.85f, 0.9f), true);
            DestroyImmediate(pole.GetComponent<Collider>());
            var flag = Cube(top + new Vector3(2.5f, 2.6f, 2f), new Vector3(0.9f, 0.6f, 0.04f), new Color(0.25f, 0.85f, 0.35f), true);
            DestroyImmediate(flag.GetComponent<Collider>());
        }

        Course _cpCourse;

        void Update()
        {
            var rig = VRRig.Instance;
            if (rig == null || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.2f;
            var near = Nearest;
            int hp = PlayerHeight;
            if (near != null && hp > near.Best && hp <= near.Height) near.Best = hp;
            if (near == Courses[0] && hp > Best) Best = Mathf.Min(hp, TowerHeight);
            // Point de passage atteint ?
            var feet = rig.transform.position;
            foreach (var c in _checkpoints)
            {
                if (Mathf.Abs(feet.y - c.y) < 0.6f && new Vector2(feet.x - c.x, feet.z - c.z).magnitude < 2.2f)
                {
                    int ch = Mathf.RoundToInt(c.y - (near != null ? near.Base : BaseY));
                    if (near != _cpCourse || ch > CheckpointHeight)
                    {
                        _cpCourse = near;
                        CheckpointHeight = ch;
                        Checkpoint = c;
                        Sfx.Play2D("ui/checkpoint", 0.7f);
                        FX.Poof(c + Vector3.up, new Color(1f, 0.9f, 0.4f), 30);
                        XRInput.Left.Haptic(0.6f, 0.15f); XRInput.Right.Haptic(0.6f, 0.15f);
                        if (near != null && ch >= near.Height) Sfx.Play2D("ambience/crowd_cheer", 0.6f); // victoire au sommet
                    }
                }
            }
            // Chute depuis cette tour : retour au dernier point de passage, 25 blocs plus bas
            if (Settings.TowerCheckpoints && _cpCourse != null && CheckpointHeight > 0 && feet.y < Checkpoint.y - 25f)
            {
                var d = _cpCourse.Center - feet; d.y = 0f;
                if (d.magnitude < 16f)
                {
                    rig.TeleportTo(Checkpoint + Vector3.up * 0.05f);
                    Sfx.Play2D("ui/checkpoint", 0.4f, 0.8f);
                }
                else { CheckpointHeight = 0; _cpCourse = null; } // il est parti ailleurs : on oublie le palier
            }
        }

        /// <summary>Recommencer au pied de la tour la plus proche (menu).</summary>
        public void Restart()
        {
            CheckpointHeight = 0;
            var c = Nearest ?? Courses[0];
            _cpCourse = c;
            Checkpoint = c.Start;
            VRRig.Instance.TeleportTo(c.Start + Vector3.up * 0.05f);
        }

        /// <summary>Téléporte au dernier point de passage atteint.</summary>
        public void GoToCheckpoint() => VRRig.Instance.TeleportTo(Checkpoint + Vector3.up * 0.05f);

        /// <summary>Téléporte au pied d'une tour (menu).</summary>
        public void GoToCourse(int i)
        {
            if (i < 0 || i >= Courses.Count) return;
            CheckpointHeight = 0; _cpCourse = Courses[i]; Checkpoint = Courses[i].Start;
            VRRig.Instance.TeleportTo(Courses[i].Start + Vector3.up * 0.05f);
        }
    }

    /// <summary>Un texte qui se tourne toujours vers le joueur.</summary>
    public sealed class FaceCamera : MonoBehaviour
    {
        void LateUpdate()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            var d = transform.position - rig.Head.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
    }
}
