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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { VoxelWorld.WorldReady -= OnWorld; VoxelWorld.WorldReady += OnWorld; }

        static void OnWorld()
        {
            if (Instance != null) Destroy(Instance.gameObject);
            Instance = null;
            if (VoxelWorld.Instance != null && VoxelWorld.Instance.CurrentMap == 2) Build();
        }

        /// <summary>Hauteur du joueur sur la tour (0 au pied, 300 au sommet).</summary>
        public static int PlayerHeight => VRRig.Instance == null ? 0 : Mathf.Max(0, Mathf.FloorToInt(VRRig.Instance.transform.position.y - BaseY));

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
                }
                else if (h % 50 == 0 && dh == 1)
                {
                    t.Pad(p, 3, new Color(1f, 0.82f, 0.25f), true, h);
                    t._checkpoints.Add(p + Vector3.up * 0.5f);
                }
                else t.Step(p, h, i);
            }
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

        void Pad(Vector3 p, int size, Color c, bool label, int h)
        {
            var blk = !label ? Blocks.Find("Pierre lisse") : h >= TowerHeight ? Blocks.Find("Quartz sculpté") : Block.Gold;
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
            txt.text = h >= TowerHeight ? "SOMMET\n300 blocs" : h + " blocs";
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

        void Update()
        {
            var rig = VRRig.Instance;
            if (rig == null || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.2f;
            int hp = PlayerHeight;
            if (hp > Best) Best = hp;
            // Point de passage atteint ?
            var feet = rig.transform.position;
            foreach (var c in _checkpoints)
            {
                if (Mathf.Abs(feet.y - c.y) < 0.6f && new Vector2(feet.x - c.x, feet.z - c.z).magnitude < 2.2f)
                {
                    int ch = Mathf.RoundToInt(c.y - BaseY);
                    if (ch > CheckpointHeight)
                    {
                        CheckpointHeight = ch;
                        Checkpoint = c;
                        Sfx.Play2D("ui/checkpoint", 0.7f);
                        FX.Poof(c + Vector3.up, new Color(1f, 0.9f, 0.4f), 30);
                        XRInput.Left.Haptic(0.6f, 0.15f); XRInput.Right.Haptic(0.6f, 0.15f);
                        if (ch >= TowerHeight) Sfx.Play2D("ambience/crowd_cheer", 0.6f); // victoire au sommet
                    }
                }
            }
            // Chute : retour au dernier point de passage (s'il est activé) une fois 25 blocs plus bas
            if (Settings.TowerCheckpoints && CheckpointHeight > 0 && feet.y < Checkpoint.y - 25f)
            {
                rig.TeleportTo(Checkpoint + Vector3.up * 0.05f);
                Sfx.Play(Sfx.Pop, Checkpoint, 0.8f, 0.8f);
            }
        }

        /// <summary>Recommencer tout en bas (menu).</summary>
        public void Restart()
        {
            CheckpointHeight = 0;
            Best = 0;
            var w = VoxelWorld.Instance;
            int cx = VoxelWorld.SizeX / 2, cz = VoxelWorld.SizeZ / 2;
            Checkpoint = new Vector3(cx + 0.5f, BaseY, cz - 5.5f);
            VRRig.Instance.TeleportTo(Checkpoint + Vector3.up * 0.05f);
        }

        /// <summary>Téléporte au dernier point de passage atteint.</summary>
        public void GoToCheckpoint() => VRRig.Instance.TeleportTo(Checkpoint + Vector3.up * 0.05f);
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
