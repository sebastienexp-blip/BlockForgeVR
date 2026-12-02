using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Mondes construits à partir de modèles 3D importés (Resources/Worlds/&lt;Nom&gt;/&lt;Nom&gt;.fbx), à taille réelle :
    /// - map 3 « Salon » : la pièce posée au milieu d'une plaine, plafonnier, vitres transparentes ;
    /// - map 4 « Ville portuaire » : une ville entière (gratte-ciel, pont, mer), le joueur apparaît dans une rue.
    /// Tout a des collisions : on marche, on grimpe, les objets et les PNJ rebondissent dessus.
    /// </summary>
    public sealed class WorldModel : MonoBehaviour
    {
        sealed class Spec { public int Map; public string Name; public bool Interior; public Vector3[] SpawnHints; public float Scale = 1f; public float Step = 10f; public int Grid = 12; public float GroundMin = -0.3f, GroundMax = 12f; public bool Batch = true; }

        static readonly Spec[] Specs =
        {
            new Spec { Map = 3, Name = "Salon", Interior = true },
            // Points de départ (repère du modèle, en mètres) : une rue du centre-ville ; on cherche le sol sous ces points
            // Manhattan : fichier en cm (×0,01 à l'import) ; ×100 = l'échelle prévue par l'auteur du modèle (la ville
            // fait 1,7 km, une maquette photographique qui reste nette à cette taille)
            new Spec { Map = 5, Name = "NewYork", Batch = false, Scale = 100f, Step = 20f, Grid = 20, GroundMin = -6f, GroundMax = 10f },
            new Spec { Map = 4, Name = "Ville", SpawnHints = new[] { new Vector3(90.2f, 0f, -386.7f), new Vector3(-90.2f, 0f, -386.7f), new Vector3(90.2f, 0f, 386.7f), new Vector3(-90.2f, 0f, 386.7f) } },
        };

        static WorldModel _inst;
        static GameObject _walls;
        /// <summary>Faux pendant le chargement en arrière-plan d'un monde 3D.</summary>
        public static bool Ready { get; private set; } = true;
        void OnDestroy() { if (_walls != null) Destroy(_walls); }
        static Spec _spec, _cur;
        static Bounds _room;
        static Vector3 _spawn;
        static bool _hasSpawn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { VoxelWorld.WorldReady -= Build; VoxelWorld.WorldReady += Build; }

        static Vector3 Origin(VoxelWorld w) => new Vector3(VoxelWorld.SizeX / 2f, w.SurfaceY(VoxelWorld.SizeX / 2, VoxelWorld.SizeZ / 2) + 0.004f, VoxelWorld.SizeZ / 2f);

        /// <summary>Point d'apparition dans le monde importé.</summary>
        public static Vector3 SpawnPoint(VoxelWorld w)
        {
            if (_inst != null && _hasSpawn) return _spawn;
            var o = Origin(w);
            if (_inst != null && _spec != null && _spec.Interior && _room.size.sqrMagnitude > 0.1f)
                return new Vector3(_room.center.x, o.y + 0.02f, _room.center.z - _room.extents.z * 0.35f);
            return o + new Vector3(0f, 0.02f, 0f);
        }

        static void Build()
        {
            if (_inst != null) Destroy(_inst.gameObject);
            if (_walls != null) Destroy(_walls);
            _inst = null; _spec = null; _hasSpawn = false; Ready = true;
            var w = VoxelWorld.Instance;
            if (w == null) return;
            foreach (var s in Specs) if (s.Map == w.CurrentMap) _spec = s;
            // Salon : seul le salon existe. Le sol de blocs reste (collisions) mais on ne le voit pas.
            bool interior = _spec != null && _spec.Interior;
            foreach (var ch in Object.FindObjectsByType<Chunk>(FindObjectsSortMode.None))
                foreach (var r in ch.GetComponentsInChildren<Renderer>(true)) r.enabled = !interior;
            if (_spec == null) return;
            Ready = false;
            var loader = new GameObject("Monde 3D : " + _spec.Name);
            _inst = loader.AddComponent<WorldModel>();
            _cur = _spec;
            _inst.StartCoroutine(_inst.Load(w, _spec));
        }

        /// <summary>
        /// Chargement en arrière-plan (le casque reste fluide, avec un message de progression) :
        /// le modèle, ses matériaux, puis les collisions et la recherche du point de départ, par petits morceaux.
        /// </summary>
        System.Collections.IEnumerator Load(VoxelWorld w, Spec spec)
        {
            var msg = LoadingText("Chargement : " + spec.Name + "…");
            var req = Resources.LoadAsync<GameObject>("Worlds/" + spec.Name + "/" + spec.Name);
            while (!req.isDone) { SetMsg(msg, "Chargement de " + Pretty(spec.Name) + "\n" + Mathf.RoundToInt(req.progress * 70f) + " %"); yield return null; }
            var prefab = req.asset as GameObject;
            if (prefab == null) { Debug.LogWarning("[BlockForge] Modèle introuvable : " + spec.Name); Destroy(msg); yield break; }
            SetMsg(msg, "Chargement de " + Pretty(spec.Name) + "\n75 %"); yield return null;
            var go = Instantiate(prefab, transform);
            go.name = spec.Name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale *= spec.Scale;
            SetMsg(msg, "Chargement de " + Pretty(spec.Name) + "\n80 %"); yield return null;

            // Matériaux préparés par l'éditeur (textures du dossier)
            var cache = new Dictionary<string, Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var n = mats[i].name.Replace(" (Instance)", "");
                    int d = n.IndexOf('.'); if (d > 0) n = n.Substring(0, d);
                    if (!cache.TryGetValue(n, out var m)) cache[n] = m = Resources.Load<Material>("Worlds/" + spec.Name + "/Materials/" + n);
                    if (m != null) mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = spec.Interior ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Collisions : tout sauf le feuillage
            bool first = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int done = 0; var all = go.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in all)
            {
                done++;
                if (sw.ElapsedMilliseconds > 12) { SetMsg(msg, "Chargement de " + Pretty(spec.Name) + "\n" + (80 + done * 15 / Mathf.Max(1, all.Length)) + " %"); yield return null; sw.Restart(); }
                if (mf.sharedMesh == null) continue;
                mf.gameObject.layer = Layers.World;
                var mr = mf.GetComponent<Renderer>();
                if (mr != null) { if (first) { _room = mr.bounds; first = false; } else _room.Encapsulate(mr.bounds); }
                bool leaves = false;
                if (mr != null) foreach (var m in mr.sharedMaterials) if (m != null && (m.name.Contains("Branch") || m.name.Contains("Tree07") || m.name.ToLowerInvariant().Contains("leaf"))) leaves = true;
                var baked = mf.GetComponent<MeshCollider>(); // collisions précalculées à la construction de l'APK
                if (leaves) { if (baked != null) Destroy(baked); continue; }
                if (baked != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }

            if (spec.Interior)
            {
                go.transform.position = Origin(w);
                _room.center += go.transform.position;
                // Plafonnier : lumière chaude au centre du plafond (le soleil n'entre que par les fenêtres)
                var lg = new GameObject("Plafonnier");
                lg.transform.SetParent(go.transform, false);
                lg.transform.position = new Vector3(_room.center.x, _room.max.y - 0.35f, _room.center.z);
                var li = lg.AddComponent<Light>();
                li.type = LightType.Point; li.range = Mathf.Max(8f, _room.size.magnitude * 0.8f);
                li.intensity = 1.8f; li.color = new Color(1f, 0.9f, 0.75f);
                li.shadows = LightShadows.None;
                // Murs invisibles juste derrière les murs, le sol et le plafond du salon : impossible d'en sortir
                // (ni à pied, ni en sautant, ni en volant ; les objets lancés restent dedans aussi)
                var walls = new GameObject("Limites du salon");
                _walls = walls;
                walls.layer = Layers.World;
                var b = _room; float t = 1f;
                void Wall(Vector3 c, Vector3 size) { var bc = walls.AddComponent<BoxCollider>(); bc.center = c; bc.size = size; }
                Wall(new Vector3(b.min.x - t * 0.5f, b.center.y, b.center.z), new Vector3(t, b.size.y + 4f, b.size.z + 4f));
                Wall(new Vector3(b.max.x + t * 0.5f, b.center.y, b.center.z), new Vector3(t, b.size.y + 4f, b.size.z + 4f));
                Wall(new Vector3(b.center.x, b.center.y, b.min.z - t * 0.5f), new Vector3(b.size.x + 4f, b.size.y + 4f, t));
                Wall(new Vector3(b.center.x, b.center.y, b.max.z + t * 0.5f), new Vector3(b.size.x + 4f, b.size.y + 4f, t));
                Wall(new Vector3(b.center.x, b.max.y + t * 0.5f, b.center.z), new Vector3(b.size.x + 4f, t, b.size.z + 4f));
                Wall(new Vector3(b.center.x, b.min.y - t * 0.5f, b.center.z), new Vector3(b.size.x + 4f, t, b.size.z + 4f));
                walls.AddComponent<NoClimb>();
            }
            else
            {
                // Ville : on cherche le sol d'une rue sous les points de départ, puis on place ce point au centre
                // de la zone de construction (le sol de blocs invisible est juste sous les rues)
                Physics.SyncTransforms();
                Vector3 street = Vector3.zero; bool found = false;
                // Rue dégagée : on note des points autour des repères (sol plat au même niveau tout autour, pas d'eau)
                int bestScore = -1; int tries = 0, hitsOk = 0;
                var hints = spec.SpawnHints ?? new[] { new Vector3(_room.center.x, 0f, _room.center.z) };
                foreach (var c in hints)
                    for (int gx = -spec.Grid; gx <= spec.Grid; gx++)
                        for (int gz = -spec.Grid; gz <= spec.Grid; gz++)
                        {
                            var p = c + new Vector3(gx * spec.Step, 0f, gz * spec.Step);
                            tries++;
                            if (sw.ElapsedMilliseconds > 12) { SetMsg(msg, "Recherche d'une rue…"); yield return null; sw.Restart(); }
                            if (!Street(p, out var g0)) continue;
                            hitsOk++;
                            int score = 0;
                            for (int k = 0; k < 8; k++)
                            {
                                var q = p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 2.5f;
                                if (Street(q, out var g2) && Mathf.Abs(g2.y - g0.y) < 0.2f) score++;
                            }
                            if (score > bestScore) { bestScore = score; street = g0; found = true; }
                        }
                Debug.Log("[BlockForge] Ville : " + tries + " essais, " + hitsOk + " sols trouvés, meilleur score " + bestScore);
                if (!found) street = new Vector3(_room.center.x, _room.min.y, _room.center.z);
                {
                    var hits = Physics.RaycastAll(street + Vector3.up * 50f, Vector3.down, 60f, Layers.WorldMask);
                    var sb = new System.Text.StringBuilder("[BlockForge] Ville : départ " + street + " trouvé=" + found + " ; sous le point :");
                    foreach (var h in hits) { var rr = h.collider.GetComponent<Renderer>(); sb.Append(" [" + h.collider.name + " y=" + h.point.y.ToString("0.00") + " mat=" + (rr != null && rr.sharedMaterial != null ? rr.sharedMaterial.name : "-") + "]"); }
                    Debug.Log(sb.ToString());
                }
                var target = new Vector3(VoxelWorld.SizeX / 2f + 0.5f, 1.02f, VoxelWorld.SizeZ / 2f + 0.5f);
                go.transform.position = target - street;
                _room.center += go.transform.position;
                _spawn = target + Vector3.up * 0.05f;
                _hasSpawn = true;
                Physics.SyncTransforms();
            }
            if (spec.Batch) StaticBatchingUtility.Combine(go);
            Destroy(msg);
            // Le joueur attendait sur le sol vide : on le pose à l'endroit prévu
            var rig = Player.VRRig.Instance;
            if (rig != null && w == VoxelWorld.Instance) rig.TeleportTo(SpawnPoint(w) + Vector3.up * 0.05f, Quaternion.identity);
            Ready = true;
            Debug.Log("[BlockForge] Monde " + spec.Name + " chargé");
        }

        static string Pretty(string n) => n == "NewYork" ? "New York" : n == "Ville" ? "la ville portuaire" : n == "Salon" ? "le salon" : n;

        GameObject LoadingText(string t)
        {
            var g = new GameObject("Chargement");
            g.transform.SetParent(transform, false);
            var tm = Player.WristDisplay.MakeText(g.transform, "Texte", 0.012f, Color.white, TextAnchor.MiddleCenter);
            tm.text = t;
            g.AddComponent<FollowHead>();
            return g;
        }

        static void SetMsg(GameObject g, string t) { if (g != null) { var tm = g.GetComponentInChildren<TextMesh>(); if (tm != null) tm.text = t; } }

        /// <summary>Garde le message de chargement devant les yeux.</summary>
        sealed class FollowHead : MonoBehaviour
        {
            void LateUpdate()
            {
                var rig = Player.VRRig.Instance; if (rig == null || rig.Head == null) return;
                var f = rig.Head.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
                transform.position = rig.Head.position + f * 2f;
                transform.rotation = Quaternion.LookRotation(f);
            }
        }

        /// <summary>Rue dégagée : sol plat au même niveau tout autour (pas une fontaine, un escalier ou un toit).</summary>
        static bool OpenStreet(Vector3 p, out Vector3 ground)
        {
            if (!Street(p, out ground)) return false;
            for (int k = 0; k < 8; k++)
            {
                var q = p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 3f;
                if (!Street(q, out var g2) || Mathf.Abs(g2.y - ground.y) > 0.12f) return false;
            }
            return true;
        }

        /// <summary>Sol de rue sous un point : la surface plate la plus basse au-dessus de la mer.</summary>
        static bool Street(Vector3 p, out Vector3 ground)
        {
            ground = Vector3.zero;
            var hits = Physics.RaycastAll(new Vector3(p.x, 3000f, p.z), Vector3.down, 6000f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));
            foreach (var h in hits)
            {
                if (h.collider.GetComponentInParent<WorldModel>() == null) continue;
                var r = h.collider.GetComponent<Renderer>();
                bool water = false;
                if (r != null) foreach (var m in r.sharedMaterials) if (m != null) { var mn = m.name.ToLowerInvariant(); if (mn.Contains("water") || mn.Contains("watt")) water = true; }
                if (water) return false;
                // Le premier élément touché depuis le ciel doit être un sol plat au niveau de la rue (pas un toit)
                if (h.normal.y < 0.9f || h.point.y < _cur.GroundMin || h.point.y > _cur.GroundMax) return false;
                ground = h.point;
                return true;
            }
            return false;
        }

        /// <summary>Vrai si un point est à l'intérieur d'un monde « intérieur » (pas de pluie, etc.).</summary>
        public static bool Inside(Vector3 p) => _inst != null && _spec != null && _spec.Interior && _room.Contains(p);
    }
}
