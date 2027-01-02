using UnityEngine;

namespace BlockForge
{
    /// <summary>Effets visuels : éclats de blocs, poussière, étincelles, flammes/fumée d'explosion, éclats physiques.</summary>
    public sealed class FX : MonoBehaviour
    {
        static ParticleSystem _debris, _smoke, _fire, _ball, _spark, _glow, _star; static FX _self;
        static Light _flash;
        static float _flashT;
        static Mesh _cube;
        static int _physCount;

        public static void Create()
        {
            var go = new GameObject("FX");
            _self = go.AddComponent<FX>();
            _debris = MakeSystem(go.transform, "Debris", Mats.Fx(false, null, true, false, true), 1.6f, 1500);
            _smoke = MakeSystem(go.transform, "Smoke", Mats.Fx(false, Mats.Tex("Puff"), true, false, true), -0.04f, 500, true, 1.9f);
            _fire = MakeSystem(go.transform, "Fire", Mats.Fx(true, Mats.Tex("Flame"), true, false, false, 1.6f), -0.18f, 400, true, 1.5f);
            _spark = MakeSystem(go.transform, "Sparks", Mats.Fx(true, Mats.GlowTex, true, false, false, 2.6f), 0.9f, 600);
            _glow = MakeSystem(go.transform, "Glow", Mats.Fx(true, Mats.GlowTex, true, false, false, 1.5f), 0f, 80, false, 0.6f);
            _star = MakeSystem(go.transform, "Stars", Mats.Fx(true, Mats.GlowTex, false, false, false, 4.5f), 0.16f, 2200, false, 0.35f);
            // boule de feu : opaque et texturée (bien orange même en plein jour), elle refroidit du jaune au rouge puis en fumée
            _ball = MakeSystem(go.transform, "Boule de feu", Mats.Fx(false, Mats.Tex("Puff"), true, false, false, 1.5f), -0.10f, 220, true, 2.1f);
            {
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.93f, 0.66f), 0f), new GradientColorKey(new Color(1f, 0.62f, 0.16f), 0.18f), new GradientColorKey(new Color(0.98f, 0.43f, 0.08f), 0.40f), new GradientColorKey(new Color(0.34f, 0.17f, 0.10f), 0.62f), new GradientColorKey(new Color(0.09f, 0.085f, 0.08f), 1f) }, new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.95f, 0.45f), new GradientAlphaKey(0.6f, 0.75f), new GradientAlphaKey(0f, 1f) }); var cl = _ball.colorOverLifetime; cl.color = gr; _ball.GetComponent<ParticleSystemRenderer>().sortingFudge = -4f;
            }
            foreach (var st in new[] { _spark, _star })
            {
                var sr = st.GetComponent<ParticleSystemRenderer>();
                sr.renderMode = ParticleSystemRenderMode.Stretch; sr.velocityScale = st == _star ? 0.10f : 0.05f; sr.lengthScale = 1f;
            }
            var lim = _star.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 1.2f; lim.dampen = 0.055f;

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

        /// <param name="sheet">Planche de 4 images (fumée, flammes) avec rotation.</param>
        /// <param name="grow">Taille finale par rapport à la taille de départ.</param>
        static ParticleSystem MakeSystem(Transform parent, string name, Material mat, float gravity, int max, bool sheet = false, float grow = 1f)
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
            if (sheet)
            {
                var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = 2; ts.numTilesY = 2;
                ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f); ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var ro = ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);
            }
            if (!Mathf.Approximately(grow, 1f))
            {
                var so = ps.sizeOverLifetime; so.enabled = true;
                so.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, Mathf.Min(1f, 1f)), new Keyframe(1f, grow)));
            }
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
            if (_spark == null) return;
            count = Scale(count);
            for (int i = 0; i < count; i++)
                Emit(_spark, pos, Random.insideUnitSphere * 3.6f + Vector3.up * 0.8f, new Color(1f, Random.Range(0.55f, 0.85f), 0.3f), Random.Range(0.025f, 0.06f), Random.Range(0.18f, 0.5f));
            if (count >= 4) Emit(_glow, pos, Vector3.zero, new Color(1f, 0.75f, 0.4f, 0.55f), 0.35f, 0.09f);
        }

        /// <summary>Lueur brève (tir, magie, impact).</summary>
        public static void Glow(Vector3 pos, Color c, float size, float life = 0.15f) { if (_glow != null) Emit(_glow, pos, Vector3.zero, c, size, life); }

        /// <summary>Bouffée de fumée sombre qui monte (épave, incendie).</summary>
        public static void Smoke(Vector3 pos, float size)
        {
            if (_smoke == null) return; float g = Random.Range(0.08f, 0.2f);
            Emit(_smoke, pos + Random.insideUnitSphere * size * 0.3f, Vector3.up * Random.Range(1.2f, 2.2f) + new Vector3(Random.Range(0.1f, 0.5f), 0f, Random.Range(-0.1f, 0.3f)), new Color(g, g * 0.97f, g * 0.94f, 0.6f), size * Random.Range(0.8f, 1.5f), Random.Range(2.4f, 4.2f));
        }

        /// <summary>Flammes (torche, brasier, incendie).</summary>
        public static void Flame(Vector3 pos, float size, int count = 1)
        {
            if (_fire == null) return;
            for (int i = 0; i < count; i++) Emit(_fire, pos + Random.insideUnitSphere * size * 0.25f, Vector3.up * Random.Range(0.5f, 1.3f), Color.Lerp(new Color(1f, 0.62f, 0.18f), new Color(1f, 0.3f, 0.06f), Random.value), size * Random.Range(0.6f, 1.2f), Random.Range(0.3f, 0.6f));
        }

        /// <summary>Vrai feu d'artifice : gerbe de traînées lumineuses (boule, anneau, saule ou double couleur).</summary>
        public static void Firework(Vector3 pos, Color c, float size = 1f)
        {
            if (_star == null) return;
            Color.RGBToHSV(c, out float h, out _, out _);
            var c2 = Color.HSVToRGB(Mathf.Repeat(h + 0.45f, 1f), 0.7f, 1f);
            int style = Random.Range(0, 4), n = Scale(style == 1 ? 90 : 150);
            var axis = Random.onUnitSphere; var side = Vector3.Cross(axis, Vector3.up).normalized; if (side.sqrMagnitude < 0.1f) side = Vector3.right; var up = Vector3.Cross(axis, side);
            for (int i = 0; i < n; i++)
            {
                Vector3 d; float sp, life; var col = c;
                if (style == 1) { float a = i * Mathf.PI * 2f / n; d = side * Mathf.Cos(a) + up * Mathf.Sin(a); sp = 24f; life = 1.6f; }
                else if (style == 2) { d = Random.onUnitSphere; sp = Random.Range(13f, 20f); life = Random.Range(2.3f, 3.3f); col = Color.Lerp(new Color(1f, 0.78f, 0.35f), c, 0.25f); }
                else { d = Random.onUnitSphere; sp = Random.Range(20f, 26f); life = Random.Range(1.3f, 2f); if (style == 3 && i % 2 == 0) { sp *= 0.55f; col = c2; } }
                Emit(_star, pos, d * sp * size, col, Random.Range(1.0f, 1.55f) * size, life);
            }
            for (int i = 0; i < Scale(26); i++) Emit(_star, pos, Random.insideUnitSphere * 10f * size, Color.white, 0.8f, Random.Range(0.5f, 0.9f));
            if (_self != null) _self.StartCoroutine(Crackle(pos, size, style));
            Emit(_glow, pos, Vector3.zero, new Color(c.r, c.g, c.b, 0.9f), 22f * size, 0.32f);
            Emit(_glow, pos, Vector3.zero, new Color(1f, 1f, 1f, 1f), 8f * size, 0.16f);
            for (int i = 0; i < Scale(7); i++) Emit(_smoke, pos + Random.insideUnitSphere, Random.insideUnitSphere * 1.5f, new Color(0.55f, 0.55f, 0.6f, 0.22f), Random.Range(2f, 3.6f), Random.Range(1.8f, 3f));
            _flash.transform.position = pos; _flash.color = c; _flash.range = 45f; _flash.enabled = true; _flash.intensity = 7f; _flashT = 0.4f;
        }

        /// <summary>Fin de gerbe : crépitement d'étincelles blanches qui scintillent.</summary>
        static System.Collections.IEnumerator Crackle(Vector3 pos, float size, int style)
        {
            yield return new WaitForSeconds(0.95f); int n = Scale(style == 2 ? 24 : 70); float r = (style == 2 ? 12f : 15f) * size;
            for (int k = 0; k < 5; k++) { for (int i = 0; i < n / 5; i++) Emit(_star, pos + Random.onUnitSphere * r * Random.Range(0.75f, 1.05f) + Vector3.down * (1.5f + k * 0.4f), Random.insideUnitSphere * 2f, new Color(1f, 0.95f, 0.8f), Random.Range(0.8f, 1.4f) * size, Random.Range(0.08f, 0.22f)); yield return new WaitForSeconds(0.11f); }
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
                var col = Color.Lerp(c, Color.white, Random.Range(0f, 0.4f)); col.a = 0.62f;
                Emit(_smoke, pos + Random.insideUnitSphere * 0.15f, Random.insideUnitSphere * 1.3f, col, Random.Range(0.28f, 0.6f), Random.Range(0.5f, 1.1f));
            }
        }

        public static void Explosion(Vector3 pos, float radius)
        {
            if (_fire == null) return;
            float r = Mathf.Max(0.4f, radius);
            Emit(_glow, pos, Vector3.zero, new Color(1f, 0.82f, 0.5f, 1f), r * 4.5f, 0.16f);
            Emit(_glow, pos, Vector3.zero, new Color(1f, 0.55f, 0.18f, 0.7f), r * 8f, 0.34f);
            for (int i = 0; i < Scale(24); i++)
            {   // boule de feu
                var d = Random.insideUnitSphere;
                Emit(_ball, pos + d * r * 0.30f, d * r * 2.1f + Vector3.up * r * 0.45f, Color.white, r * Random.Range(0.55f, 1.05f), Random.Range(0.45f, 1.15f));
            }
            for (int i = 0; i < Scale(12); i++) { var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y); Emit(_fire, pos + d * r * 0.3f, d * r * 2.4f, new Color(1f, 0.5f, 0.14f), r * Random.Range(0.4f, 0.8f), Random.Range(0.2f, 0.45f)); }
            for (int i = 0; i < Scale(50); i++)
                Emit(_spark, pos, (Random.onUnitSphere + Vector3.up * 0.35f) * r * Random.Range(2.5f, 6f), new Color(1f, Random.Range(0.5f, 0.85f), 0.25f), Random.Range(0.04f, 0.09f), Random.Range(0.5f, 1.3f));
            for (int i = 0; i < Scale(20); i++)
            {   // colonne de fumée
                var d = Random.insideUnitSphere; float g = Random.Range(0.10f, 0.32f);
                Emit(_smoke, pos + d * r * 0.5f, d * r * 0.65f + Vector3.up * Random.Range(0.8f, 2.4f), new Color(g, g * 0.97f, g * 0.94f, 0.72f), r * Random.Range(0.5f, 1.05f), Random.Range(1.6f, 3.4f));
            }
            for (int i = 0; i < Scale(20); i++)
            {   // souffle au sol
                float a = i * Mathf.PI * 2f / 20f; var d = new Vector3(Mathf.Cos(a), 0.06f, Mathf.Sin(a));
                Emit(_smoke, pos + d * r * 0.3f, d * r * 2.6f, new Color(0.55f, 0.5f, 0.44f, 0.38f), r * 0.45f, Random.Range(0.5f, 0.95f));
            }
            _flash.color = new Color(1f, 0.7f, 0.35f); _flash.range = 14f + r * 3f;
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
        System.Action _onDone; Items.Grabbable _g; bool _looked;

        public void Init(float life, System.Action onDone = null)
        {
            _life = life; _t = life; _onDone = onDone; _scale = transform.localScale;
        }

        void Update()
        {
            if (!_looked) { _looked = true; _g = GetComponent<Items.Grabbable>(); }
            if (_g != null && _g.Holders > 0 && _onDone == null) { transform.localScale = _scale; Destroy(this); return; }      // ramassé : le joueur le garde
            _t -= Time.deltaTime;
            if (_t < 0.4f) transform.localScale = _scale * Mathf.Max(0f, _t / 0.4f);
            if (_t <= 0f) Destroy(gameObject);
        }

        void OnDestroy() => _onDone?.Invoke();
    }
}
