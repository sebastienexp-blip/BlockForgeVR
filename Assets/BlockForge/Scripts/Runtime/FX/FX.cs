using UnityEngine;

namespace BlockForge
{
    /// <summary>Effets visuels : éclats de blocs, poussière, étincelles, flammes/fumée d'explosion, éclats physiques.</summary>
    public sealed class FX : MonoBehaviour
    {
        static ParticleSystem _debris, _smoke, _fire;
        static Light _flash;
        static float _flashT;
        static Mesh _cube;
        static int _physCount;

        public static void Create()
        {
            var go = new GameObject("FX");
            go.AddComponent<FX>();
            _debris = MakeSystem(go.transform, "Debris", Mats.Particle(), 1.6f, 1500);
            _smoke = MakeSystem(go.transform, "Smoke", Mats.Particle(), -0.05f, 400);
            _fire = MakeSystem(go.transform, "Fire", Mats.Additive(), -0.2f, 300);

            var lg = new GameObject("Flash");
            lg.transform.SetParent(go.transform, false);
            _flash = lg.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.range = 14f;
            _flash.color = new Color(1f, 0.7f, 0.35f);
            _flash.intensity = 0f;
            _flash.shadows = LightShadows.None;
            _flash.enabled = false;

            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }

        static ParticleSystem MakeSystem(Transform parent, string name, Material mat, float gravity, int max)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = max;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, Color c, float size, float life)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = vel,
                startColor = c,
                startSize = size,
                startLifetime = life,
                applyShapeToPosition = false
            };
            ps.Emit(e, 1);
        }

        static int Scale(int n) => Mathf.RoundToInt(n * Settings.Particles);

        public static void BlockBurst(Vector3 center, Color c, int count = 14)
        {
            if (_debris == null || !Settings.BreakEffects) return;
            count = Scale(count);
            for (int i = 0; i < count; i++)
            {
                var off = Random.insideUnitSphere * 0.4f;
                var col = c * Random.Range(0.75f, 1.15f); col.a = 1f;
                Emit(_debris, center + off, off * 4f + Vector3.up * Random.Range(1f, 3f), col, Random.Range(0.06f, 0.13f), Random.Range(0.5f, 1.1f));
            }
        }

        public static void Dust(Vector3 center, Color c, int count)
        {
            if (_debris == null || !Settings.BreakEffects) return;
            count = Scale(Mathf.Min(count, 20));
            for (int i = 0; i < count; i++)
            {
                var off = Random.insideUnitSphere * 0.5f;
                var col = c * Random.Range(0.8f, 1.1f); col.a = 1f;
                Emit(_debris, center + off, off * 2f + Vector3.up, col, Random.Range(0.03f, 0.07f), Random.Range(0.3f, 0.6f));
            }
        }

        /// <summary>Éclaboussure (gouttes bleutées).</summary>
        public static void Splash(Vector3 pos)
        {
            if (_debris == null) return;
            for (int i = 0; i < Scale(26); i++)
            {
                var v = Random.insideUnitSphere * 1.5f; v.y = Mathf.Abs(v.y) * 2f + 2f;
                Emit(_debris, pos + Random.insideUnitSphere * 0.3f, v, new Color(0.65f, 0.8f, 1f), Random.Range(0.04f, 0.09f), Random.Range(0.4f, 0.8f));
            }
        }

        public static void Sparks(Vector3 pos, int count)
        {
            if (_fire == null) return;
            count = Scale(count);
            for (int i = 0; i < count; i++)
                Emit(_fire, pos, Random.insideUnitSphere * 3f, new Color(1f, 0.8f, 0.4f), Random.Range(0.02f, 0.05f), Random.Range(0.15f, 0.35f));
        }

        /// <summary>Impact sur un corps : poussière, ou gouttes rouges si l'option « Sang » est activée.</summary>
        public static void Hit(Vector3 pos, Color c, int count)
        {
            if (!Settings.BloodOn) { Poof(pos, c, count); return; }
            if (_debris == null) return;
            for (int i = 0; i < Scale(count + 6); i++)
            {
                var v = Random.insideUnitSphere * 2.2f; v.y = Mathf.Abs(v.y) + 0.8f;
                Emit(_debris, pos + Random.insideUnitSphere * 0.06f, v, new Color(Random.Range(0.45f, 0.7f), 0.02f, 0.02f), Random.Range(0.025f, 0.06f), Random.Range(0.5f, 1.1f));
            }
        }

        /// <summary>Petits « pouf » quand un ennemi perd un membre ou meurt (pas de sang : nuages de poussière).</summary>
        public static void Poof(Vector3 pos, Color c, int count = 18)
        {
            if (_smoke == null) return;
            count = Scale(count);
            for (int i = 0; i < count; i++)
            {
                var col = Color.Lerp(c, Color.white, Random.Range(0f, 0.4f)); col.a = 0.9f;
                Emit(_smoke, pos + Random.insideUnitSphere * 0.15f, Random.insideUnitSphere * 1.5f, col, Random.Range(0.12f, 0.25f), Random.Range(0.4f, 0.9f));
            }
        }

        public static void Explosion(Vector3 pos, float radius)
        {
            if (_fire == null) return;
            for (int i = 0; i < Scale(70); i++)
            {
                var d = Random.insideUnitSphere;
                Emit(_fire, pos + d * radius * 0.3f, d * radius * 2.2f, Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.3f, 0.05f), Random.value),
                     Random.Range(0.4f, 1.1f), Random.Range(0.25f, 0.6f));
            }
            for (int i = 0; i < Scale(45); i++)
            {
                var d = Random.insideUnitSphere;
                float g = Random.Range(0.15f, 0.4f);
                Emit(_smoke, pos + d * radius * 0.4f, d * radius * 0.9f + Vector3.up * 1.5f, new Color(g, g, g, 0.85f), Random.Range(0.8f, 1.8f), Random.Range(1.2f, 2.6f));
            }
            _flash.transform.position = pos;
            _flash.enabled = true;
            _flash.intensity = 8f;
            _flashT = 0.35f;
        }

        /// <summary>Quelques vrais petits cubes physiques projetés (limités en nombre).</summary>
        public static void PhysicalDebris(Vector3 pos, Color c, Vector3 from)
        {
            if (_physCount > 30 * Settings.Particles || _cube == null) return;
            var go = new GameObject("Debris");
            go.layer = Layers.Debris;
            go.transform.position = pos;
            go.transform.rotation = Random.rotation;
            go.transform.localScale = Vector3.one * Random.Range(0.18f, 0.3f);
            go.AddComponent<MeshFilter>().sharedMesh = _cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(c);
            go.AddComponent<BoxCollider>();
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.linearVelocity = (pos - from).normalized * Random.Range(5f, 11f) + Vector3.up * 3f;
            rb.angularVelocity = Random.insideUnitSphere * 10f;
            _physCount++;
            go.AddComponent<AutoDestroy>().Init(Random.Range(3f, 5f), () => _physCount--);
        }

        void Update()
        {
            if (_flashT > 0f)
            {
                _flashT -= Time.deltaTime;
                _flash.intensity = Mathf.Max(0f, _flashT / 0.35f) * 8f;
                if (_flashT <= 0f) _flash.enabled = false;
            }
        }
    }

    /// <summary>Détruit l'objet après un délai (en rétrécissant à la fin).</summary>
    public sealed class AutoDestroy : MonoBehaviour
    {
        float _t, _life;
        Vector3 _scale;
        System.Action _onDone;

        public void Init(float life, System.Action onDone = null)
        {
            _life = life; _t = life; _onDone = onDone; _scale = transform.localScale;
        }

        void Update()
        {
            _t -= Time.deltaTime;
            if (_t < 0.4f) transform.localScale = _scale * Mathf.Max(0f, _t / 0.4f);
            if (_t <= 0f) Destroy(gameObject);
        }

        void OnDestroy() => _onDone?.Invoke();
    }
}
