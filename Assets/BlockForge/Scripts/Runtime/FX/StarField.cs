using BlockForge.Player;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Ciel étoilé : des milliers d'étoiles sur une grande sphère qui suit le joueur. Elles apparaissent la nuit
    /// et, sur toutes les maps, de plus en plus en montant vers l'espace.
    /// </summary>
    public sealed class StarField : MonoBehaviour
    {
        Material _mat;
        float _shown = -1f;
        const float R = 55f; // sous la distance du brouillard, sinon les étoiles disparaîtraient

        public static void Create()
        {
            var go = new GameObject("Etoiles");
            var s = go.AddComponent<StarField>();
            s.Build();
        }

        void Build()
        {
            var rng = new System.Random(7);
            const int n = 3200;
            var v = new Vector3[n * 4]; var tri = new int[n * 6]; var col = new Color[n * 4]; var uv = new Vector2[n * 4];
            for (int i = 0; i < n; i++)
            {
                // Direction au hasard (un peu plus d'étoiles au-dessus de l'horizon)
                var d = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 1.6f - 0.6f, (float)rng.NextDouble() * 2f - 1f).normalized;
                var c = d * R;
                var right = Vector3.Cross(d, Mathf.Abs(d.y) < 0.95f ? Vector3.up : Vector3.forward).normalized;
                var up = Vector3.Cross(right, d);
                float size = 0.17f + (float)rng.NextDouble() * (rng.NextDouble() < 0.05 ? 0.62f : 0.17f);   // lueur ronde : le cœur brillant fait un tiers de la taille
                float b = 0.45f + (float)rng.NextDouble() * 0.55f;
                var tint = rng.NextDouble() < 0.15 ? new Color(0.75f, 0.85f, 1f) : rng.NextDouble() < 0.1 ? new Color(1f, 0.85f, 0.7f) : Color.white;
                tint *= b; tint.a = 1f;
                v[i * 4] = c + (-right - up) * size; v[i * 4 + 1] = c + (right - up) * size; v[i * 4 + 2] = c + (right + up) * size; v[i * 4 + 3] = c + (-right + up) * size;
                for (int k = 0; k < 4; k++) col[i * 4 + k] = tint;
                tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 1; tri[i * 6 + 2] = i * 4 + 2; tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 2; tri[i * 6 + 5] = i * 4 + 3;
                uv[i * 4] = new Vector2(0f, 0f); uv[i * 4 + 1] = new Vector2(1f, 0f); uv[i * 4 + 2] = new Vector2(1f, 1f); uv[i * 4 + 3] = new Vector2(0f, 1f);
            }
            var mesh = new Mesh { name = "Etoiles" };
            mesh.vertices = v; mesh.uv = uv; mesh.colors = col; mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * R * 3f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            _mat = Mats.Fx(true, Mats.GlowTex, false, true, false, 1.7f);
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

        }

        void LateUpdate()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            transform.position = rig.Head.position;
            float space = EnvironmentController.Space;
            float night = Mathf.Clamp01((EnvironmentController.Night - 0.4f) / 0.5f) * (1f - WeatherSystem.Gray);
            float k = Mathf.Max(space, night * 0.9f);
            if (Mathf.Abs(k - _shown) > 0.01f)
            {
                _shown = k;
                var c = Color.white * k; c.a = k;
                if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
                GetComponent<MeshRenderer>().enabled = k > 0.01f;
            }
            transform.rotation = Quaternion.Euler(0f, Settings.TimeOfDay * 6f, 12f);   // le ciel tourne avec l'heure
        }
    }
}
