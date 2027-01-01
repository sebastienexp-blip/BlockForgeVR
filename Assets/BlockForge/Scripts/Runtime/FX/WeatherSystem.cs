using BlockForge.Player;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Météo : ciel dégagé, nuageux, pluie, orage (éclairs et tonnerre), neige, brouillard.
    /// Particules autour du joueur, nuages en cubes qui dérivent, lumière et brouillard adaptés, sons de pluie.
    /// La météo peut changer toute seule (réglage « Météo changeante »).
    /// </summary>
    public sealed class WeatherSystem : MonoBehaviour
    {
        public enum Kind { Clear, Cloudy, Rain, Storm, Snow, Fog }
        public static readonly string[] Names = { "Ensoleillé", "Nuageux", "Pluie", "Orage", "Neige", "Brouillard" };

        public static WeatherSystem Instance { get; private set; }

        /// <summary>Atténuation du soleil (1 = plein soleil).</summary>
        public static float SunFactor => Instance != null ? Instance._sun : 1f;
        /// <summary>Multiplicateur de la distance du brouillard.</summary>
        public static float FogFactor => Instance != null ? Instance._fog : 1f;
        /// <summary>0 = couleurs normales, 1 = ciel gris.</summary>
        public static float Gray => Instance != null ? Instance._gray : 0f;
        public static float LightningFlash => Instance != null ? Instance._flash : 0f;
        /// <summary>Éclair déclenché par le jeu (mode Live) : flash du ciel + tonnerre.</summary>
        public static void Flash(Vector3 pos) { if (Instance == null) return; Instance._flash = 1f; var rig = Player.VRRig.Instance; Instance.StartCoroutineThunder(pos, rig != null ? Vector3.Distance(pos, rig.Head.position) : 20f); }

        ParticleSystem _rain, _snow;
        Transform _clouds;
        Transform[] _cloudBlocks;
        float _sun = 1f, _fog = 1f, _gray, _flash, _cloudAmount;
        float _nextBolt = 6f, _nextChange;
        Material _cloudMat;

        public static WeatherSystem Create()
        {
            var go = new GameObject("Météo");
            Instance = go.AddComponent<WeatherSystem>();
            Instance.Build();
            Instance._nextChange = Random.Range(120f, 300f);
            return Instance;
        }

        void Build()
        {
            _rain = MakeSystem("Pluie", 3000, new Color(0.7f, 0.78f, 0.9f, 0.55f), true);
            _snow = MakeSystem("Neige", 2000, new Color(1f, 1f, 1f, 0.95f), false);

            // Nuages en cubes plats (dessinés une fois, déplacés ensemble)
            _clouds = new GameObject("Nuages").transform;
            _clouds.SetParent(transform, false);
            var rng = new System.Random(42);
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cubeMesh = mesh.GetComponent<MeshFilter>().sharedMesh;
            Destroy(mesh);
            _cloudBlocks = new Transform[60];
            for (int i = 0; i < _cloudBlocks.Length; i++)
            {
                var c = new GameObject("Nuage");
                c.transform.SetParent(_clouds, false);
                c.transform.localPosition = new Vector3(rng.Next(-160, 160), 82 + rng.Next(0, 6), rng.Next(-160, 160));
                c.transform.localScale = new Vector3(8 + rng.Next(0, 22), 3, 8 + rng.Next(0, 22));
                c.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
                var r = c.AddComponent<MeshRenderer>();
                if (_cloudMat == null) _cloudMat = new Material(Mats.Unlit(new Color(0.97f, 0.98f, 1f)));
                r.sharedMaterial = _cloudMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                _cloudBlocks[i] = c.transform;
            }
        }

        ParticleSystem MakeSystem(string name, int max, Color c, bool stretch)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = stretch ? 1.1f : 6f;
            main.startSpeed = 0f;
            main.startSize = stretch ? new ParticleSystem.MinMaxCurve(0.018f, 0.03f) : new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = c;
            main.gravityModifier = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 1f, 36f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(stretch ? -1f : -0.6f, stretch ? 1f : 0.6f);
            vel.y = new ParticleSystem.MinMaxCurve(stretch ? -16f : -1.6f, stretch ? -13f : -0.9f);
            vel.z = new ParticleSystem.MinMaxCurve(stretch ? -1f : -0.6f, stretch ? 1f : 0.6f);
            if (!stretch)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.6f;
                noise.frequency = 0.4f;
            }
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.collidesWith = Layers.WorldMask;
            col.lifetimeLoss = 1f;
            col.quality = ParticleSystemCollisionQuality.Low;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = stretch ? Mats.Particle() : Mats.Fx(false, Mats.GlowTex, true, false, true);
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            r.velocityScale = stretch ? 0.035f : 0f;
            r.lengthScale = stretch ? 1f : 2f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        void Update()
        {
            var rig = VRRig.Instance;
            if (rig == null) return;
            float dt = Time.deltaTime;
            float k = Mathf.Clamp(Settings.WeatherIntensity, 0.1f, 1.5f);
            var w = (Kind)Mathf.Clamp(Settings.Weather, 0, Names.Length - 1);

            // Météo changeante
            if (Settings.WeatherAuto)
            {
                _nextChange -= dt;
                if (_nextChange <= 0f)
                {
                    _nextChange = Random.Range(150f, 420f);
                    float r = Random.value;
                    Settings.Weather = r < 0.4f ? 0 : r < 0.62f ? 1 : r < 0.8f ? 2 : r < 0.88f ? 3 : r < 0.94f ? 5 : 4;
                    Settings.Notify();
                }
            }

            // Cibles selon la météo
            float rain = 0, snow = 0, sun = 1f, fog = 1f, gray = 0f, clouds = 0.35f;
            switch (w)
            {
                case Kind.Cloudy: sun = 0.6f; gray = 0.35f; clouds = 1f; fog = 0.9f; break;
                case Kind.Rain: rain = 1f; sun = 0.42f; gray = 0.65f; clouds = 1f; fog = 0.65f; break;
                case Kind.Storm: rain = 1.6f; sun = 0.25f; gray = 0.9f; clouds = 1f; fog = 0.5f; break;
                case Kind.Snow: snow = 1f; sun = 0.7f; gray = 0.5f; clouds = 1f; fog = 0.55f; break;
                case Kind.Fog: sun = 0.6f; gray = 0.6f; clouds = 0.6f; fog = 0.28f; break;
            }
            if (!Settings.Clouds || (SkySystem.Active && !Settings.CubeClouds)) clouds = 0f;
            float blend = 1f - Mathf.Exp(-dt * 0.6f);
            _sun = Mathf.Lerp(_sun, Mathf.Lerp(1f, sun, Mathf.Min(1f, k)), blend);
            _fog = Mathf.Lerp(_fog, Mathf.Lerp(1f, fog, Mathf.Min(1f, k)), blend);
            _gray = Mathf.Lerp(_gray, gray * Mathf.Min(1f, k), blend);
            _cloudAmount = Mathf.Lerp(_cloudAmount, clouds, blend);

            // Particules autour de la tête
            var p = rig.Head.position + Vector3.up * 14f;
            _rain.transform.position = p;
            _snow.transform.position = rig.Head.position + Vector3.up * 9f;
            float inside = Voxel.WorldModel.Inside(rig.Head.position) ? 0f : 1f; // pas de pluie dans le salon
            var er = _rain.emission; er.rateOverTime = rain * k * 1800f * Settings.Particles * inside;
            var es = _snow.emission; es.rateOverTime = snow * k * 320f * Settings.Particles * inside;
            Sfx.SetRain(Mathf.Clamp01(rain * k) * Settings.AmbienceVolume);
            Shader.SetGlobalFloat("_BF_Rain", Mathf.Clamp01(rain * k));   // gouttes qui frappent l'eau

            // Nuages qui dérivent (et disparaissent quand il fait beau)
            _clouds.position = new Vector3(rig.transform.position.x, 0, rig.transform.position.z);
            for (int i = 0; i < _cloudBlocks.Length; i++)
            {
                var t = _cloudBlocks[i];
                bool on = i < Mathf.RoundToInt(_cloudBlocks.Length * _cloudAmount);
                if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                var lp = t.localPosition;
                lp.x = Mathf.Repeat(lp.x + 160f + dt * 1.2f, 320f) - 160f;
                t.localPosition = lp;
            }
            var cc = Color.Lerp(new Color(0.97f, 0.98f, 1f), new Color(0.42f, 0.44f, 0.48f), _gray);
            cc *= Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(RenderSettings.ambientSkyColor.grayscale * 1.6f));
            cc.a = 1f;
            _cloudMat.SetColor("_BaseColor", cc);

            // Orage : éclairs et tonnerre
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 4f);
            if (w == Kind.Storm)
            {
                _nextBolt -= dt;
                if (_nextBolt <= 0f)
                {
                    _nextBolt = Random.Range(5f, 16f) / k;
                    _flash = 1f;
                    var pos = rig.Head.position + Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward * Random.Range(20f, 60f);
                    StartCoroutineThunder(pos, Vector3.Distance(pos, rig.Head.position));
                }
            }
        }

        void StartCoroutineThunder(Vector3 pos, float dist) => StartCoroutine(Thunder(pos, dist));

        System.Collections.IEnumerator Thunder(Vector3 pos, float dist)
        {
            yield return new WaitForSeconds(dist / 120f);
            var rig = VRRig.Instance;
            if (rig == null) yield break;
            var head = rig.Head.position;
            Sfx.Play("ambience/thunder", head + (pos - head).normalized * 6f, Mathf.Lerp(1f, 0.5f, dist / 60f), Random.Range(0.9f, 1.05f));
        }
    }
}
