using UnityEngine;

namespace BlockForge
{
    /// <summary>Sons synthétisés par code (aucun fichier audio) et joués en 3D via un petit groupe de sources.</summary>
    public sealed class Sfx : MonoBehaviour
    {
        public static AudioClip Hit, HitMetal, Break, Place, Explode, Whoosh, Hurt, Pop, Slash, Fuse, Step, Wind, Bird, Splash;
        static AudioSource _amb, _rainSrc;
        float _nextBird = 5f;

        static Sfx _inst;
        AudioSource[] _pool;
        int _next;
        const int Rate = 44100;

        public static void Create()
        {
            var go = new GameObject("Sfx");
            _inst = go.AddComponent<Sfx>();
            _inst._pool = new AudioSource[24];
            for (int i = 0; i < _inst._pool.Length; i++)
            {
                var c = new GameObject("src" + i);
                c.transform.SetParent(go.transform, false);
                var s = c.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 1.5f;
                s.maxDistance = 40f;
                s.dopplerLevel = 0f;
                _inst._pool[i] = s;
            }
            var rng = new System.Random(7);
            Hit = Make("hit", 0.14f, rng, (t, n, r) => (n * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 90f) * 0.8f) * Mathf.Exp(-t * 38f));
            HitMetal = Make("metal", 0.5f, rng, (t, n, r) => (Mathf.Sin(t * 2f * Mathf.PI * 1450f) * 0.4f + Mathf.Sin(t * 2f * Mathf.PI * 2210f) * 0.3f + n * 0.3f * Mathf.Exp(-t * 60f)) * Mathf.Exp(-t * 9f));
            Break = Make("break", 0.3f, rng, (t, n, r) => (n * 0.9f + Mathf.Sin(t * 2f * Mathf.PI * 140f) * 0.3f) * Mathf.Exp(-t * 14f) * (1f + 0.5f * Mathf.Sin(t * 400f)));
            Place = Make("place", 0.1f, rng, (t, n, r) => (n * 0.4f + Mathf.Sin(t * 2f * Mathf.PI * 180f)) * Mathf.Exp(-t * 45f));
            Explode = Make("explode", 1.6f, rng, (t, n, r) => n * Mathf.Exp(-t * 2.8f) * (t < 0.02f ? t / 0.02f : 1f), lowpass: 0.06f, gain: 2.6f);
            Whoosh = Make("whoosh", 0.3f, rng, (t, n, r) => n * Mathf.Sin(t / 0.3f * Mathf.PI) * 0.6f, lowpass: 0.25f);
            Hurt = Make("hurt", 0.35f, rng, (t, n, r) => Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(420f, 160f, t / 0.35f)) * Mathf.Exp(-t * 6f) * 0.8f);
            Pop = Make("pop", 0.12f, rng, (t, n, r) => Mathf.Sin(t * 2f * Mathf.PI * Mathf.Lerp(900f, 300f, t / 0.12f)) * Mathf.Exp(-t * 30f));
            Slash = Make("slash", 0.18f, rng, (t, n, r) => n * Mathf.Exp(-t * 18f) * 0.9f, lowpass: 0.7f);
            Fuse = Make("fuse", 0.5f, rng, (t, n, r) => n * 0.35f * (0.6f + 0.4f * Mathf.Sin(t * 90f)), lowpass: 0.9f);
            Splash = Make("splash", 0.6f, rng, (t, n, r) => n * Mathf.Exp(-t * 6f) * (0.6f + 0.4f * Mathf.Sin(t * 60f)), lowpass: 0.35f, gain: 1.4f);
            Step = Make("step", 0.08f, rng, (t, n, r) => n * Mathf.Exp(-t * 50f) * 0.5f, lowpass: 0.2f);
            // Ambiance : vent en boucle (fondu aux extrémités) et chants d'oiseaux
            Wind = Make("wind", 8f, rng, (t, n, r) => n * (0.55f + 0.45f * Mathf.Sin(t * 0.785f) * Mathf.Sin(t * 1.9f)) * Mathf.Clamp01(Mathf.Min(t, 8f - t) / 0.5f), lowpass: 0.02f, gain: 3f);
            Bird = Make("bird", 0.5f, rng, (t, n, r) =>
            {
                float k = (t * 6f) % 1f;
                return Mathf.Sin(t * 2f * Mathf.PI * (2600f + 900f * Mathf.Sin(k * Mathf.PI))) * Mathf.Sin(k * Mathf.PI) * 0.35f * (t < 0.45f ? 1f : 0f);
            });
            var a = new GameObject("Ambiance");
            a.transform.SetParent(go.transform, false);
            _amb = a.AddComponent<AudioSource>();
            _amb.clip = Wind;
            _amb.loop = true;
            _amb.spatialBlend = 0f;
            _amb.volume = 0.15f;
            _amb.Play();
            var rs = new GameObject("Pluie");
            rs.transform.SetParent(go.transform, false);
            _rainSrc = rs.AddComponent<AudioSource>();
            _rainSrc.clip = Make("rain", 6f, rng, (t, n, r) => n * Mathf.Clamp01(Mathf.Min(t, 6f - t) / 0.4f) * (0.85f + 0.15f * Mathf.Sin(t * 3.1f)), lowpass: 0.45f, gain: 0.9f);
            _rainSrc.loop = true;
            _rainSrc.spatialBlend = 0f;
            _rainSrc.volume = 0f;
            _rainSrc.Play();
        }

        delegate float Wave(float t, float noise, System.Random rng);

        static AudioClip Make(string name, float seconds, System.Random rng, Wave f, float lowpass = 1f, float gain = 1f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * lowpass;
                data[i] = Mathf.Clamp(f(t, lp, rng) * gain, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (_inst == null || clip == null) return;
            var s = _inst._pool[_inst._next];
            _inst._next = (_inst._next + 1) % _inst._pool.Length;
            s.transform.position = pos;
            s.pitch = pitch;
            s.volume = Mathf.Clamp01(volume * Settings.SfxVolume);
            s.clip = clip;
            s.Play();
        }

        public static void SetRain(float v)
        {
            if (_rainSrc != null) _rainSrc.volume = Mathf.MoveTowards(_rainSrc.volume, v * 0.5f, Time.deltaTime * 0.3f);
        }

        public static void SetAmbienceVolume(float v)
        {
            if (_amb != null) _amb.volume = v * 0.3f;
        }

        void Update()
        {
            // Oiseaux le jour
            _nextBird -= Time.deltaTime;
            if (_nextBird > 0f) return;
            _nextBird = Random.Range(4f, 12f);
            if (Settings.AmbienceVolume <= 0.01f || EnvironmentController.IsNight || Settings.Weather >= 2 || Player.VRRig.Instance == null) return;
            var p = Player.VRRig.Instance.Head.position + Random.onUnitSphere * 12f; p.y = Mathf.Abs(p.y) + 4f;
            var s = _pool[_next]; _next = (_next + 1) % _pool.Length;
            s.transform.position = p; s.pitch = Random.Range(0.85f, 1.25f); s.volume = Settings.AmbienceVolume * 0.5f; s.clip = Bird; s.Play();
        }

        /// <summary>Son d'impact selon la force (choix du son et volume automatiques).</summary>
        public static void Impact(Vector3 pos, float speed, bool metal)
        {
            float v = Mathf.Clamp01((speed - 0.8f) / 7f);
            if (v <= 0.02f) return;
            Play(metal ? HitMetal : Hit, pos, 0.25f + v * 0.75f, Random.Range(0.85f, 1.15f) * (metal ? 1f : 1.2f - v * 0.4f));
        }
    }
}
