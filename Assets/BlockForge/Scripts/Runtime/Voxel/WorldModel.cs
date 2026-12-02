using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Map « Salon » : un monde construit à partir d'un modèle 3D importé (Resources/Worlds/Salon/Salon.fbx),
    /// posé à taille réelle au centre d'une plaine. Murs, sol, meubles ont des collisions (on marche, on grimpe sur
    /// le canapé, les objets et les PNJ rebondissent dessus), lumière du plafonnier, vitres transparentes.
    /// </summary>
    public sealed class WorldModel : MonoBehaviour
    {
        const int Map = 3;
        const string Name = "Salon";
        static WorldModel _inst;
        static Bounds _room;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { VoxelWorld.WorldReady -= Build; VoxelWorld.WorldReady += Build; }

        static Vector3 Origin(VoxelWorld w) => new Vector3(VoxelWorld.SizeX / 2f, w.SurfaceY(VoxelWorld.SizeX / 2, VoxelWorld.SizeZ / 2) + 0.004f, VoxelWorld.SizeZ / 2f);

        /// <summary>Point d'apparition : au milieu du salon, sur le sol.</summary>
        public static Vector3 SpawnPoint(VoxelWorld w)
        {
            var o = Origin(w);
            if (_inst != null && _room.size.sqrMagnitude > 0.1f) return new Vector3(_room.center.x, o.y + 0.02f, _room.center.z - _room.extents.z * 0.35f);
            return o + new Vector3(0f, 0.02f, -1f);
        }

        static void Build()
        {
            if (_inst != null) Destroy(_inst.gameObject);
            _inst = null;
            var w = VoxelWorld.Instance;
            if (w == null || w.CurrentMap != Map) return;
            var prefab = Resources.Load<GameObject>("Worlds/" + Name + "/" + Name);
            if (prefab == null) { Debug.LogWarning("[BlockForge] Modèle du salon introuvable"); return; }
            var go = Instantiate(prefab);
            go.name = "Salon";
            _inst = go.AddComponent<WorldModel>();
            go.transform.position = Origin(w);
            // Matériaux préparés par l'éditeur (textures du dossier)
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var n = mats[i].name.Replace(" (Instance)", "");
                    int d = n.IndexOf('.'); if (d > 0) n = n.Substring(0, d);
                    var m = Resources.Load<Material>("Worlds/" + Name + "/Materials/" + n);
                    if (m != null) mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            // Collisions : tout sauf le feuillage et les petits objets décoratifs très fins
            bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                mf.gameObject.layer = Layers.World;
                var mr = mf.GetComponent<Renderer>();
                if (mr != null) { if (first) { _room = mr.bounds; first = false; } else _room.Encapsulate(mr.bounds); }
                var ln = mf.name.ToLowerInvariant();
                bool leaves = false;
                if (mr != null) foreach (var m in mr.sharedMaterials) if (m != null && (m.name.Contains("Branch") || m.name.Contains("Tree07"))) leaves = true;
                if (leaves) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            // Plafonnier : lumière chaude au centre du plafond (le soleil n'entre que par les fenêtres)
            var lg = new GameObject("Plafonnier");
            lg.transform.SetParent(go.transform, false);
            lg.transform.position = new Vector3(_room.center.x, _room.max.y - 0.35f, _room.center.z);
            var li = lg.AddComponent<Light>();
            li.type = LightType.Point; li.range = Mathf.Max(8f, _room.size.magnitude * 0.8f);
            li.intensity = 1.8f; li.color = new Color(1f, 0.9f, 0.75f);
            li.shadows = LightShadows.None;
            StaticBatchingUtility.Combine(go);
        }

        /// <summary>Vrai si un point est à l'intérieur du salon (pas de pluie, etc.).</summary>
        public static bool Inside(Vector3 p) => _inst != null && _room.Contains(p);
    }
}
