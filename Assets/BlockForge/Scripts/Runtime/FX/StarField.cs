using BlockForge.Player;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Ciel étoilé : des milliers d'étoiles sur une grande sphère qui suit le joueur. Elles apparaissent la nuit
    /// et, sur la Tour du ciel, de plus en plus en montant ; tout en haut, une planète à anneaux et la Lune.
    /// </summary>
    public sealed class StarField : MonoBehaviour
    {
        Material _mat;
        GameObject _planet, _moon;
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
            const int n = 1800;
            var v = new Vector3[n * 4]; var tri = new int[n * 6]; var col = new Color[n * 4];
            for (int i = 0; i < n; i++)
            {
                // Direction au hasard (un peu plus d'étoiles au-dessus de l'horizon)
                var d = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 1.6f - 0.6f, (float)rng.NextDouble() * 2f - 1f).normalized;
                var c = d * R;
                var right = Vector3.Cross(d, Mathf.Abs(d.y) < 0.95f ? Vector3.up : Vector3.forward).normalized;
                var up = Vector3.Cross(right, d);
                float size = 0.09f + (float)rng.NextDouble() * (rng.NextDouble() < 0.06 ? 0.3f : 0.12f);
                float b = 0.45f + (float)rng.NextDouble() * 0.55f;
                var tint = rng.NextDouble() < 0.15 ? new Color(0.75f, 0.85f, 1f) : rng.NextDouble() < 0.1 ? new Color(1f, 0.85f, 0.7f) : Color.white;
                tint *= b; tint.a = 1f;
                v[i * 4] = c + (-right - up) * size; v[i * 4 + 1] = c + (right - up) * size; v[i * 4 + 2] = c + (right + up) * size; v[i * 4 + 3] = c + (-right + up) * size;
                for (int k = 0; k < 4; k++) col[i * 4 + k] = tint;
                tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 2; tri[i * 6 + 2] = i * 4 + 1; tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 3; tri[i * 6 + 5] = i * 4 + 2;
            }
            var mesh = new Mesh { name = "Etoiles" };
            mesh.vertices = v; mesh.colors = col; mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * R * 3f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            _mat = new Material(Mats.Additive());
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Planète à anneaux et Lune (visibles seulement dans l'espace)
            _planet = new GameObject("Planete");
            _planet.transform.SetParent(transform, false);
            _planet.transform.localPosition = new Vector3(60f, 55f, 110f);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(ball.GetComponent<Collider>());
            ball.transform.SetParent(_planet.transform, false);
            ball.transform.localScale = Vector3.one * 34f;
            ball.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.85f, 0.6f, 0.35f));
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(_planet.transform, false);
            ring.transform.localScale = new Vector3(62f, 0.05f, 62f);
            ring.transform.localRotation = Quaternion.Euler(18f, 0f, 22f);
            ring.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.75f, 0.68f, 0.55f));
            _moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(_moon.GetComponent<Collider>());
            _moon.transform.SetParent(transform, false);
            _moon.transform.localPosition = new Vector3(-90f, 70f, -60f);
            _moon.transform.localScale = Vector3.one * 14f;
            _moon.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.85f, 0.86f, 0.9f));
            foreach (var r in _planet.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _moon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void LateUpdate()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            transform.position = rig.Head.position;
            float space = EnvironmentController.Space;
            float night = Mathf.Clamp01((EnvironmentController.Night - 0.4f) / 0.5f) * (1f - WeatherSystem.Gray);
            float k = Mathf.Max(space, night * 0.75f);
            if (Mathf.Abs(k - _shown) > 0.01f)
            {
                _shown = k;
                var c = Color.white * k; c.a = k;
                if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
                GetComponent<MeshRenderer>().enabled = k > 0.01f;
            }
            bool deep = space > 0.45f;
            if (_planet.activeSelf != deep) _planet.SetActive(deep);
            if (_moon.activeSelf != deep) _moon.SetActive(deep);
        }
    }
}
