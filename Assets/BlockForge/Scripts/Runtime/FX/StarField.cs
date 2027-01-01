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
            const int n = 5200;
            var v = new Vector3[n * 4]; var tri = new int[n * 6]; var col = new Color[n * 4]; var uv = new Vector2[n * 4]; var nr = new Vector3[n * 4];
            var ax = new Vector3(0.5026f, 0.4222f, -0.7539f);      // axe de la Voie lactée : plus d'étoiles le long de la bande
            for (int i = 0; i < n; i++)
            {
                Vector3 d; do d = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f); while (d.sqrMagnitude > 1f || d.sqrMagnitude < 0.01f);
                d.Normalize(); if (i % 5 < 2) d = (d - ax * Vector3.Dot(d, ax) * 0.78f).normalized;
                var c = d * R; var right = Vector3.Cross(d, Mathf.Abs(d.y) < 0.95f ? Vector3.up : Vector3.forward).normalized; var up = Vector3.Cross(right, d);
                // magnitudes : énormément de faibles, très peu de brillantes (loi de puissance)
                float m = Mathf.Pow((float)rng.NextDouble(), 5.5f), b = 0.16f + 1.5f * m, size = 0.105f + 0.05f * (float)rng.NextDouble() + 0.34f * m;
                double tk = rng.NextDouble(); var tint = tk < 0.18 ? new Color(0.66f, 0.79f, 1f) : tk < 0.30 ? new Color(1f, 0.80f, 0.58f) : tk < 0.34 ? new Color(1f, 0.62f, 0.45f) : tk < 0.6 ? new Color(0.9f, 0.94f, 1f) : Color.white; tint *= b; tint.a = (float)rng.NextDouble();
                v[i * 4] = c + (-right - up) * size; v[i * 4 + 1] = c + (right - up) * size; v[i * 4 + 2] = c + (right + up) * size; v[i * 4 + 3] = c + (-right + up) * size;
                for (int k = 0; k < 4; k++) { col[i * 4 + k] = tint; nr[i * 4 + k] = d; }
                tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 1; tri[i * 6 + 2] = i * 4 + 2; tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 2; tri[i * 6 + 5] = i * 4 + 3;
                uv[i * 4] = new Vector2(0f, 0f); uv[i * 4 + 1] = new Vector2(1f, 0f); uv[i * 4 + 2] = new Vector2(1f, 1f); uv[i * 4 + 3] = new Vector2(0f, 1f);
            }
            var mesh = new Mesh { name = "Etoiles" };
            mesh.vertices = v; mesh.uv = uv; mesh.colors = col; mesh.normals = nr; mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * R * 3f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            _mat = Mats.Own("BF_Star") ?? Mats.Fx(true, Mats.GlowTex, false, true, false, 1.7f);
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
