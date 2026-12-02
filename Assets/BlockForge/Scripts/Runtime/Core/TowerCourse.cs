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
            // Plateformes mobiles et dalles fragiles : elles vivent hors de la tour, on les retire aussi
            // (sinon elles restaient en l'air dans les autres mondes : salon, monde ouvert dans les arbres…)
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && t.parent == null && t.name == "TourDuCiel_Mobiles") Destroy(t.gameObject);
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

            // Les autres tours : même verre multicolore, mais des parcours aux mécaniques toutes différentes
            t._movers = new GameObject("TourDuCiel_Mobiles").transform;
            t._movers.SetParent(go.transform.parent, false);
            t.BuildClimbWall("Tour d'escalade", center + new Vector3(-36f, 0, 0), 120);
            t.BuildTrampolines("Tour des trampolines", center + new Vector3(36f, 0, 0), 200);
            t.BuildMovers("Tour mouvante", center + new Vector3(0, 0, 36f), 150);
            t.BuildLadders("Tour aux échelles", center + new Vector3(-28f, 0, -28f), 160);
            t.BuildMaze("Labyrinthe vertical", center + new Vector3(28f, 0, -28f), 120);
            t.BuildBeams("Tour des poutres", center + new Vector3(28f, 0, 28f), 150);
            t.BuildFragile("Tour fragile", center + new Vector3(-28f, 0, 28f), 150);
            // Rassemble les blocs fixes par matière : beaucoup moins d'objets à dessiner (fluidité sur le Quest)
            StaticBatchingUtility.Combine(go);
        }

        Transform _movers;

        void OnDestroy() { if (_movers != null) Destroy(_movers.gameObject); }

        Course NewCourse(string name, Vector3 c, int height, string how)
        {
            var w = VoxelWorld.Instance;
            int baseY = w.SurfaceY(Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.z));
            var course = new Course { Name = name, Center = c, Base = baseY, Height = height };
            Courses.Add(course);
            var start = c + new Vector3(0f, baseY - 0.5f, -8f);
            Pad(start, 3, Color.gray, false, 0);
            course.Start = start + Vector3.up * 0.5f;
            Sign(c + new Vector3(0f, baseY + 2.9f, -10f), name + "\n" + height + " blocs\n" + how, new Color(0.75f, 0.95f, 1f));
            return course;
        }

        void CheckpointPad(Vector3 p, int h, int height, Course course)
        {
            if (h >= height)
            {
                Pad(p, 5, Color.white, true, h, Block.Air, height);
                _checkpoints.Add(p + Vector3.up * 0.5f);
                Summit(p + Vector3.up * 0.5f);
                course.Summit = p + Vector3.up * 0.5f;
            }
            else { Pad(p, 3, Color.yellow, true, h, Block.Air, height); _checkpoints.Add(p + Vector3.up * 0.5f); }
        }

        /// <summary>Bloc de verre mis à l'échelle et tourné (poutres, prises, plateformes).</summary>
        GameObject GlassPiece(Vector3 p, Block blk, Vector3 scale, Quaternion rot, Transform parent = null)
        {
            var g = BlockCube(p, blk);
            if (parent != null) { g.isStatic = false; g.transform.SetParent(parent, true); }
            g.transform.rotation = rot;
            g.transform.localScale = scale;
            return g;
        }

        /// <summary>Escalade : un grand mur lisse (impossible à agripper) couvert de petites prises colorées. On grimpe à la force des bras.</summary>
        void BuildClimbWall(string name, Vector3 c, int height)
        {
            var course = NewCourse(name, c, height, "Grimpe avec les mains (gâchette de poignée)");
            int baseY = course.Base;
            var rng = new System.Random(21);
            var clear = Blocks.Find("Verre");
            for (int y = 0; y < height + 2; y++)
                for (int x = -3; x <= 3; x++)
                {
                    var b = BlockCube(c + new Vector3(x, baseY + y + 0.5f, 0f), clear);
                    b.AddComponent<NoClimb>();
                }
            // Prises : un chemin qui serpente, une prise tous les 50 à 85 cm
            float hx = 0f, hy = 0.6f;
            int i = 0;
            while (hy < height)
            {
                hx = Mathf.Clamp(hx + (float)(rng.NextDouble() - 0.5) * 1.6f, -2.8f, 2.8f);
                var p = c + new Vector3(hx, baseY + hy, -0.62f);
                GlassPiece(p, GlassAt((int)hy, i++), new Vector3(0.32f, 0.2f, 0.28f), Quaternion.Euler(0, 0, (float)(rng.NextDouble() - 0.5) * 30f));
                // Parfois une deuxième prise à côté, pour les deux mains
                if (rng.NextDouble() < 0.6) GlassPiece(p + new Vector3(hx > 0 ? -0.55f : 0.55f, 0.15f, 0f), GlassAt((int)hy, i++), new Vector3(0.3f, 0.2f, 0.28f), Quaternion.identity);
                hy += 0.5f + (float)rng.NextDouble() * 0.35f;
                // Corniches de repos (points de passage) tous les 50 blocs, et le sommet
                int hh = Mathf.FloorToInt(hy);
                if (hh % 50 == 0 && hh > 0 && hh < height && hy - hh < 0.85f) { CheckpointPad(c + new Vector3(0, baseY + hh - 0.5f, -2f), hh, height, course); hy += 1.4f; }
            }
            CheckpointPad(c + new Vector3(0, baseY + height + 1.5f, 0f), height, height, course);
        }

        /// <summary>Trampolines : chaque plateforme a un trampoline qui t'envoie sur la suivante, plus haut et décalée.</summary>
        void BuildTrampolines(string name, Vector3 c, int height)
        {
            var course = NewCourse(name, c, height, "Saute sur les trampolines");
            int baseY = course.Base;
            float ang = -90f;
            int h = 0, i = 0;
            Vector3 prev = c + new Vector3(0, baseY - 0.5f, -5f);
            var pad0 = GlassPiece(prev + new Vector3(0, 0.6f, 0), Blocks.Find("Verre vert clair"), new Vector3(1.2f, 0.25f, 1.2f), Quaternion.identity);
            pad0.AddComponent<JumpPad>().Height = 5.2f;
            while (h < height)
            {
                h = Mathf.Min(height, h + 5);
                ang += 70f;
                var p = c + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * 4.5f, baseY + h - 0.5f, Mathf.Sin(ang * Mathf.Deg2Rad) * 4.5f);
                if (h % 50 == 0 || h >= height) CheckpointPad(p, h, height, course);
                else for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) BlockCube(p + new Vector3(x, 0, z), GlassAt(h, i++));
                if (h < height)
                {
                    var pad = GlassPiece(p + new Vector3(0, 0.6f, 0), Blocks.Find("Verre vert clair"), new Vector3(1.1f, 0.25f, 1.1f), Quaternion.identity);
                    pad.AddComponent<JumpPad>().Height = 5.6f;
                }
                prev = p;
            }
        }

        /// <summary>Tour mouvante : des plateformes qui font des allers-retours et des manèges tournants autour d'un pilier.</summary>
        void BuildMovers(string name, Vector3 c, int height)
        {
            var course = NewCourse(name, c, height, "Plateformes en mouvement");
            int baseY = course.Base;
            var clear = Blocks.Find("Verre");
            for (int y = 0; y < height + 1; y++) BlockCube(c + new Vector3(0, baseY + y + 0.5f, 0), clear); // pilier central
            int h = 0, seg = 0, i = 0;
            float ang = -90f;
            while (h < height)
            {
                // Corniche fixe
                var ledge = c + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * 3f, baseY + h - 0.5f, Mathf.Sin(ang * Mathf.Deg2Rad) * 3f);
                if (h > 0 && (h % 50 == 0)) CheckpointPad(ledge, h, height, course);
                else if (h > 0) GlassPiece(ledge, GlassAt(h, i++), new Vector3(2f, 1f, 2f), Quaternion.identity);
                float next = ang + 100f;
                if (seg % 3 == 2)
                {
                    // Manège : un bras tournant autour du pilier, avec une plateforme au bout
                    var arm = new GameObject("Manège").transform;
                    arm.SetParent(_movers, false);
                    var hub = c + new Vector3(0, baseY + h + 2f, 0);
                    var plat = GlassPiece(hub + new Vector3(4.6f, 0, 0), GlassAt(h + 1, i++), new Vector3(1.8f, 0.5f, 1.8f), Quaternion.identity, _movers);
                    var mp = plat.AddComponent<MovingPlatform>(); mp.Rotate = true; mp.Center = hub; mp.DegPerSec = 32f;
                    Destroy(arm.gameObject);
                    h += 3;
                }
                else
                {
                    // Navette : va et vient entre cette corniche et la suivante
                    var from = c + new Vector3(Mathf.Cos((ang + 25f) * Mathf.Deg2Rad) * 4.5f, baseY + h + 0.5f, Mathf.Sin((ang + 25f) * Mathf.Deg2Rad) * 4.5f);
                    var to = c + new Vector3(Mathf.Cos((next - 25f) * Mathf.Deg2Rad) * 4.5f, baseY + h + 1.5f, Mathf.Sin((next - 25f) * Mathf.Deg2Rad) * 4.5f);
                    var plat = GlassPiece(from, GlassAt(h + 1, i++), new Vector3(1.6f, 0.4f, 1.6f), Quaternion.identity, _movers);
                    var mp = plat.AddComponent<MovingPlatform>(); mp.A = from; mp.B = to; mp.Period = 5.5f; mp.Phase = seg * 0.37f;
                    h += 2;
                }
                ang = next;
                seg++;
            }
            var top = c + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * 3f, baseY + height - 0.5f, Mathf.Sin(ang * Mathf.Deg2Rad) * 3f);
            CheckpointPad(top, height, height, course);
        }

        /// <summary>Échelles : des étages de verre percés d'une trappe ; on grimpe aux barreaux d'un étage à l'autre.</summary>
        void BuildLadders(string name, Vector3 c, int height)
        {
            var course = NewCourse(name, c, height, "Grimpe aux échelles avec les mains");
            int baseY = course.Base;
            var rng = new System.Random(31);
            int floorH = 8, i = 0;
            var corners = new[] { new Vector2Int(-2, -2), new Vector2Int(2, -2), new Vector2Int(2, 2), new Vector2Int(-2, 2) };
            int prevCorner = 0;
            for (int f = 0; f * floorH < height; f++)
            {
                int h = f * floorH;
                int corner = (prevCorner + 1 + rng.Next(2)) % 4;
                var hole = corners[corner];
                if (h > 0)
                {
                    if (h % 48 == 0 && h > 0) _checkpoints.Add(c + new Vector3(0, baseY + h + 0.01f, 0));
                    for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++)
                        if (!(x == corners[prevCorner].x && z == corners[prevCorner].y)) BlockCube(c + new Vector3(x, baseY + h - 0.5f, z), GlassAt(h, i++));
                }
                // Échelle qui monte jusqu'à la trappe de l'étage suivant (deux montants, barreaux tous les 40 cm)
                int top = Mathf.Min(height, h + floorH);
                var lp = c + new Vector3(hole.x, 0, hole.y);
                var outward = new Vector3(Mathf.Sign(hole.x), 0, Mathf.Sign(hole.y)) * 0.45f;
                for (float y = 0.4f; y < top - h + 1.2f; y += 0.4f)
                    GlassPiece(lp + outward + new Vector3(0, baseY + h + y, 0), Blocks.Find("Verre blanc"), new Vector3(0.7f, 0.07f, 0.07f), Quaternion.LookRotation(outward));
                prevCorner = corner;
            }
            CheckpointPad(c + new Vector3(0, baseY + height - 0.5f + 0.01f, 0), height, height, course);
        }

        /// <summary>Labyrinthe vertical : des étages fermés avec des murets ; trouve l'escalier qui monte à chaque étage.</summary>
        void BuildMaze(string name, Vector3 c, int height)
        {
            var course = NewCourse(name, c, height, "Trouve l'escalier de chaque étage");
            int baseY = course.Base;
            var rng = new System.Random(41);
            int floorH = 5, i = 0, size = 4; // -4..4
            Vector2Int prevHole = new Vector2Int(0, -4);
            for (int f = 0; f * floorH < height; f++)
            {
                int h = f * floorH;
                // Trou de l'escalier de cet étage, ailleurs que le précédent
                Vector2Int hole;
                do hole = new Vector2Int(rng.Next(-size + 1, size), rng.Next(-1, size)); while ((hole - prevHole).sqrMagnitude < 9);
                if (h > 0)
                    for (int x = -size; x <= size; x++) for (int z = -size; z <= size; z++)
                        if (!(x == prevHole.x && z == prevHole.y) && !(x == prevHole.x && z == prevHole.y - 1)) BlockCube(c + new Vector3(x, baseY + h - 0.5f, z), GlassAt(h, i++));
                // Murs extérieurs (avec des fenêtres) et murets intérieurs au hasard
                for (int k = -size; k <= size; k++)
                    for (int y = 1; y <= floorH - 1; y++)
                    {
                        if ((y == 2 || y == 3) && (k % 3 == 0)) continue; // fenêtres
                        foreach (var e in new[] { new Vector3(k, 0, -size - 1), new Vector3(k, 0, size + 1), new Vector3(-size - 1, 0, k), new Vector3(size + 1, 0, k) })
                            if (f > 0 || y > 2 || Mathf.Abs(e.x) > 0.5f || e.z > 0) BlockCube(c + e + new Vector3(0, baseY + h + y - 0.5f, 0), GlassAt(h, i++));
                    }
                for (int wv = 0; wv < 5; wv++)
                {
                    bool horiz = rng.Next(2) == 0;
                    int fixedC = rng.Next(-size + 1, size), from = rng.Next(-size, 0), len = rng.Next(3, 6);
                    for (int k = 0; k < len; k++)
                    {
                        var cell = horiz ? new Vector2Int(from + k, fixedC) : new Vector2Int(fixedC, from + k);
                        if ((cell.x == hole.x && cell.y <= hole.y && cell.y >= hole.y - 4) || cell == prevHole || Mathf.Abs(cell.x) > size || Mathf.Abs(cell.y) > size) continue; // jamais sur l'escalier
                        for (int y = 1; y <= 2; y++) BlockCube(c + new Vector3(cell.x, baseY + h + y - 0.5f, cell.y), GlassAt(h + 2, i++));
                    }
                }
                // Escalier : quatre marches qui montent jusqu'au trou de l'étage du dessus
                if (h + floorH <= height)
                    for (int s = 1; s <= 4; s++) BlockCube(c + new Vector3(hole.x, baseY + h + s - 0.5f, hole.y - (4 - s) * 0f - (s < 4 ? 0 : 0)), GlassAt(h, i++)).transform.position += new Vector3(0, 0, -(4 - s));
                if (h > 0 && h % 50 == 0) _checkpoints.Add(c + new Vector3(0, baseY + h + 0.01f, 0));
                prevHole = hole;
            }
            CheckpointPad(c + new Vector3(0, baseY + (height / floorH) * floorH + floorH - 0.5f, 0), height, height, course);
        }

        /// <summary>Poutres : de fines poutres de verre en pente, d'un poteau à l'autre ; il faut garder l'équilibre.</summary>
        void BuildBeams(string name, Vector3 c, int height)
        {
            var course = NewCourse(name, c, height, "Marche sur les poutres sans tomber");
            int baseY = course.Base;
            var rng = new System.Random(51);
            var post = Blocks.Find("Verre blanc");
            Vector3 prev = c + new Vector3(0, baseY - 0.5f, -5f);
            float ang = -90f;
            int h = 0, i = 0;
            while (h < height)
            {
                int dh = Mathf.Min(height - h, rng.Next(1, 3));
                ang += 50f + (float)rng.NextDouble() * 40f;
                float r = 5f + (float)rng.NextDouble() * 2f;
                h += dh;
                var p = c + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * r, baseY + h - 0.5f, Mathf.Sin(ang * Mathf.Deg2Rad) * r);
                // Poteau d'arrivée (petit carré) puis poutre fine entre les deux poteaux
                if (h % 50 == 0 || h >= height) CheckpointPad(p, h, height, course);
                else GlassPiece(p, post, new Vector3(0.9f, 1f, 0.9f), Quaternion.identity);
                var a = prev + Vector3.up * 0.42f; var b = p + Vector3.up * 0.42f;
                var mid = (a + b) * 0.5f; var dir = b - a;
                GlassPiece(mid, GlassAt(h, i++), new Vector3(0.28f, 0.16f, dir.magnitude + 0.2f), Quaternion.LookRotation(dir));
                prev = p;
            }
        }

        /// <summary>Tour fragile : des dalles de verre qui se fissurent et se brisent sous tes pieds. Ne t'arrête pas !</summary>
        void BuildFragile(string name, Vector3 c, int height)
        {
            var course = NewCourse(name, c, height, "Le verre casse sous tes pieds : avance vite");
            int baseY = course.Base;
            var rng = new System.Random(61);
            var cage = Blocks.Find("Verre");
            // Cage de verre autour du parcours (4 coins)
            foreach (var k in new[] { new Vector3(-4, 0, -4), new Vector3(4, 0, -4), new Vector3(4, 0, 4), new Vector3(-4, 0, 4) })
                for (int y = 0; y < height + 2; y += 2) BlockCube(c + k + new Vector3(0, baseY + y + 0.5f, 0), cage);
            int h = 0, i = 0;
            var cell = new Vector2Int(0, -2);
            while (h < height)
            {
                h++;
                Vector2Int nextCell;
                int guard = 0;
                do nextCell = cell + new Vector2Int(rng.Next(-2, 3), rng.Next(-2, 3));
                while ((Mathf.Abs(nextCell.x) > 3 || Mathf.Abs(nextCell.y) > 3 || (nextCell - cell).sqrMagnitude < 4) && ++guard < 30);
                cell = nextCell;
                var p = c + new Vector3(cell.x, baseY + h - 0.5f, cell.y);
                if (h % 50 == 0 || h >= height) CheckpointPad(p, h, height, course);
                else
                {
                    var b = GlassPiece(p, GlassAt(h, i++), new Vector3(1f, 0.35f, 1f), Quaternion.identity, _movers);
                    b.transform.position = p + Vector3.up * 0.32f;
                    b.AddComponent<FragileBlock>();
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
