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
        sealed class Spec { public int Map; public string Name; public bool Interior; public Vector3[] SpawnHints; public float Scale = 1f; public float Step = 10f; public int Grid = 12; public float GroundMin = -0.3f, GroundMax = 12f; }

        static readonly Spec[] Specs =
        {
            new Spec { Map = 3, Name = "Salon", Interior = true },
            // Points de départ (repère du modèle, en mètres) : une rue du centre-ville ; on cherche le sol sous ces points
            // Manhattan : fichier en cm (×0,01 à l'import) ; ×100 = l'échelle prévue par l'auteur du modèle (la ville
            // fait 1,7 km, une maquette photographique qui reste nette à cette taille)
            new Spec { Map = 5, Name = "NewYork", Scale = 100f, Step = 20f, Grid = 20, GroundMin = -6f, GroundMax = 10f },
            new Spec { Map = 4, Name = "Ville", SpawnHints = new[] { new Vector3(90.2f, 0f, -386.7f), new Vector3(-90.2f, 0f, -386.7f), new Vector3(90.2f, 0f, 386.7f), new Vector3(-90.2f, 0f, 386.7f) } },
        };

        static WorldModel _inst;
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
            _inst = null; _spec = null; _hasSpawn = false;
            var w = VoxelWorld.Instance;
            if (w == null) return;
            foreach (var s in Specs) if (s.Map == w.CurrentMap) _spec = s;
            if (_spec == null) return;
            var prefab = Resources.Load<GameObject>("Worlds/" + _spec.Name + "/" + _spec.Name);
            if (prefab == null) { Debug.LogWarning("[BlockForge] Modèle introuvable : " + _spec.Name); return; }
            var go = Instantiate(prefab);
            go.name = _spec.Name;
            _inst = go.AddComponent<WorldModel>();
            go.transform.position = Vector3.zero;
            go.transform.localScale *= _spec.Scale;
            _cur = _spec;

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
                    if (!cache.TryGetValue(n, out var m)) cache[n] = m = Resources.Load<Material>("Worlds/" + _spec.Name + "/Materials/" + n);
                    if (m != null) mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = _spec.Interior ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Collisions : tout sauf le feuillage
            bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                mf.gameObject.layer = Layers.World;
                var mr = mf.GetComponent<Renderer>();
                if (mr != null) { if (first) { _room = mr.bounds; first = false; } else _room.Encapsulate(mr.bounds); }
                bool leaves = false;
                if (mr != null) foreach (var m in mr.sharedMaterials) if (m != null && (m.name.Contains("Branch") || m.name.Contains("Tree07") || m.name.ToLowerInvariant().Contains("leaf"))) leaves = true;
                if (leaves) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }

            if (_spec.Interior)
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
            }
            else
            {
                // Ville : on cherche le sol d'une rue sous les points de départ, puis on place ce point au centre
                // de la zone de construction (le sol de blocs invisible est juste sous les rues)
                Physics.SyncTransforms();
                Vector3 street = Vector3.zero; bool found = false;
                // Rue dégagée : on note des points autour des repères (sol plat au même niveau tout autour, pas d'eau)
                int bestScore = -1; int tries = 0, hitsOk = 0;
                var hints = _spec.SpawnHints ?? new[] { new Vector3(_room.center.x, 0f, _room.center.z) };
                foreach (var c in hints)
                    for (int gx = -_spec.Grid; gx <= _spec.Grid; gx++)
                        for (int gz = -_spec.Grid; gz <= _spec.Grid; gz++)
                        {
                            var p = c + new Vector3(gx * _spec.Step, 0f, gz * _spec.Step);
                            tries++;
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
            StaticBatchingUtility.Combine(go);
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
