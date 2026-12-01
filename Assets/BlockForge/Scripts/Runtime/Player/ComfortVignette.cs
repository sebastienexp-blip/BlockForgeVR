using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>Vignette de confort : assombrit les bords de la vue pendant les déplacements et rotations (anti-nausée).</summary>
    public sealed class ComfortVignette : MonoBehaviour
    {
        Material _mat;
        Renderer _r;
        float _alpha;

        public static void Attach(VRRig rig)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Vignette";
            q.transform.SetParent(rig.Head, false);
            q.transform.localPosition = new Vector3(0, 0, 0.06f);
            q.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
            var v = q.AddComponent<ComfortVignette>();
            v._r = q.GetComponent<Renderer>();
            v._r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v._mat = Mats.Transparent(new Color(0, 0, 0, 0));
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, d));
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            if (v._mat.HasProperty("_BaseMap")) v._mat.SetTexture("_BaseMap", tex);
            if (v._mat.HasProperty("_MainTex")) v._mat.SetTexture("_MainTex", tex);
            v._r.sharedMaterial = v._mat;
            v._r.enabled = false;
        }

        void LateUpdate()
        {
            var rig = VRRig.Instance;
            float strength = Settings.Vignette == 0 ? 0f : Settings.Vignette == 1 ? 0.55f : 0.95f;
            float target = rig != null ? Mathf.Clamp01(Mathf.Max(rig.MoveAmount, rig.TurnAmount)) * strength : 0f;
            _alpha = Mathf.MoveTowards(_alpha, target, Time.unscaledDeltaTime * 3f);
            bool on = _alpha > 0.01f;
            if (_r.enabled != on) _r.enabled = on;
            if (on) _mat.SetColor("_BaseColor", new Color(1, 1, 1, _alpha));
        }
    }
}
