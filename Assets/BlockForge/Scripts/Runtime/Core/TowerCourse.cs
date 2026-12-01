using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Tour du ciel : parcours vertical de 300 blocs, un bloc à la fois avec un vide entre chaque bloc, en spirale.
    /// Les couleurs changent avec la hauteur (verts en bas, puis turquoise, bleu nuit et blocs lumineux dans l'espace).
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
                if (h % 50 == 0 && dh == 1)
                {
                    t.Pad(p, 3, new Color(1f, 0.82f, 0.25f), true, h);
                    t._checkpoints.Add(p + Vector3.up * 0.5f);
                }
                else if (h >= TowerHeight)
                {
                    t.Pad(p, 5, new Color(1f, 1f, 1f), true, h);
                    t._checkpoints.Add(p + Vector3.up * 0.5f);
                    t.Summit(p + Vector3.up * 0.5f);
                    t.SummitPosition = p + Vector3.up * 0.5f;
                }
                else t.Step(p, h, i);
            }
        }

        /// <summary>Couleur d'un bloc selon sa hauteur : deux teintes alternées par tranche de 25 blocs.</summary>
        public static Color ColorAt(int h, int i)
        {
            Color[] bands =
            {
                new Color(0.45f, 0.85f, 0.25f), new Color(0.2f, 0.65f, 0.2f),   // vert prairie
                new Color(0.6f, 0.95f, 0.35f), new Color(0.3f, 0.75f, 0.3f),    // vert lime
                new Color(0.15f, 0.7f, 0.45f), new Color(0.1f, 0.5f, 0.3f),     // émeraude
                new Color(0.35f, 0.9f, 0.6f), new Color(0.15f, 0.6f, 0.45f),    // menthe
                new Color(0.2f, 0.8f, 0.75f), new Color(0.1f, 0.55f, 0.55f),    // turquoise
                new Color(0.3f, 0.75f, 0.95f), new Color(0.15f, 0.5f, 0.8f),    // ciel
                new Color(0.35f, 0.5f, 1f), new Color(0.2f, 0.3f, 0.75f),       // bleu
                new Color(0.55f, 0.4f, 1f), new Color(0.35f, 0.25f, 0.75f),     // violet (haute atmosphère)
                new Color(0.8f, 0.45f, 1f), new Color(0.55f, 0.3f, 0.8f),       // améthyste
                new Color(1f, 0.5f, 0.85f), new Color(0.75f, 0.3f, 0.65f),      // nébuleuse
                new Color(1f, 0.85f, 0.4f), new Color(0.9f, 0.6f, 0.25f),       // étoile
                new Color(0.95f, 0.95f, 1f), new Color(0.7f, 0.8f, 1f),         // lumière des étoiles
            };
            int band = Mathf.Clamp(h / 25, 0, bands.Length / 2 - 1);
            return bands[band * 2 + (i & 1)];
        }

        void Step(Vector3 p, int h, int i)
        {
            var c = ColorAt(h, i);
            var b = Cube(p, Vector3.one, c, h >= 200);
            b.name = "Marche " + h;
        }

        GameObject Cube(Vector3 p, Vector3 size, Color c, bool glow)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.layer = Layers.World;
            b.isStatic = true;
            b.transform.SetParent(transform, false);
            b.transform.position = p;
            b.transform.localScale = size;
            // Dans l'espace, les blocs brillent pour rester visibles dans le noir
            b.GetComponent<Renderer>().sharedMaterial = glow ? Mats.Unlit(c) : Mats.Lit(c, 0.35f);
            return b;
        }

        void Pad(Vector3 p, int size, Color c, bool label, int h)
        {
            Cube(p, new Vector3(size, 1f, size), c, h >= 200);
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
                        Sfx.Play(Sfx.Pop, c, 0.9f, 1.5f);
                        FX.Poof(c + Vector3.up, new Color(1f, 0.9f, 0.4f), 30);
                        XRInput.Left.Haptic(0.6f, 0.15f); XRInput.Right.Haptic(0.6f, 0.15f);
                        if (ch >= TowerHeight) Sfx.Play(Sfx.Explode, c + Vector3.up * 20f, 0.3f, 1.6f);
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
