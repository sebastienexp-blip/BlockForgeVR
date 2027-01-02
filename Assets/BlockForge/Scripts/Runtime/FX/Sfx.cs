using System.Collections.Generic;
using System.Text.RegularExpressions;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Sons du jeu. Les bruitages sont fabriqués par synthèse physique (outil Tools/SoundGen) et rangés dans
    /// Resources/Sounds, par familles de variantes (punch_0…punch_3) : chaque lecture tire une variante au hasard
    /// et varie un peu la hauteur, pour ne jamais entendre deux fois exactement le même son.
    /// Gère aussi les ambiances : vent (plus fort en altitude), pluie, grillons la nuit, oiseaux le jour,
    /// foule de l'arène, souffle de l'espace, monde sous-marin étouffé.
    /// </summary>
    public sealed class Sfx : MonoBehaviour
    {
        // Familles « historiques » (chaque champ désigne toute sa famille de variantes)
        public static AudioClip Hit, HitMetal, Break, Place, Explode, Whoosh, Hurt, Pop, Slash, Fuse, Step, Wind, Bird, Splash;

        static Sfx _inst;
        static readonly Dictionary<string, AudioClip[]> Groups = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<AudioClip, string> GroupOf = new Dictionary<AudioClip, string>();
        static readonly string[] Folders = { "ambience", "animals", "blocks", "combat", "creatures", "power", "steps", "ui", "voices", "world", "guns", "ship", "vehicle", "space", "planet" };

        AudioSource[] _pool;
        int _next;
        AudioSource _planet, _place; string _planetKey = "", _placeKey = ""; AudioSource _wind, _highWind, _rain, _crickets, _crowd, _space, _underwater, _waves; float _shore, _nextShore;
        AudioLowPassFilter _muffle;
        float _rainTarget, _nextBird = 5f, _nextCheerAllowed;
        const int Rate = 44100;

        public static void Create()
        {
            var go = new GameObject("Sfx");
            _inst = go.AddComponent<Sfx>();
            _inst._pool = new AudioSource[32];
            for (int i = 0; i < _inst._pool.Length; i++)
            {
                var c = new GameObject("src" + i);
                c.transform.SetParent(go.transform, false);
                var s = c.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = 1.2f;
                s.maxDistance = 60f;
                s.dopplerLevel = 0f;
                s.spread = 30f;
                _inst._pool[i] = s;
            }
            LoadGroups();

            Hit = First("combat/punch"); HitMetal = First("combat/clang"); Break = First("blocks/break_stone"); Place = First("blocks/place_stone");
            Explode = First("combat/explosion"); Whoosh = First("combat/swish_light"); Hurt = First("voices/player_hurt"); Pop = First("ui/pop");
            Slash = First("combat/slash"); Fuse = First("combat/fuse_loop"); Step = First("steps/grass"); Splash = First("world/splash");
            Wind = First("ambience/wind_loop"); Bird = First("ambience/bird");

            _inst._wind = _inst.Loop("Vent", "ambience/wind_loop");
            _inst._highWind = _inst.Loop("VentAltitude", "ambience/high_wind_loop");
            _inst._rain = _inst.Loop("Pluie", "ambience/rain_loop");
            _inst._crickets = _inst.Loop("Grillons", "ambience/crickets_loop");
            _inst._crowd = _inst.Loop("Foule", "ambience/crowd_loop");
            _inst._space = _inst.Loop("Espace", "ambience/space_loop");
            _inst._waves = _inst.Loop("Vagues", "ambience/waves_loop");
            _inst._underwater = _inst.Loop("SousLEau", "ambience/underwater_loop");
            _inst._planet = _inst.Loop("Planète", ""); _inst._place = _inst.Loop("Lieu", "");
        }

        static void LoadGroups()
        {
            Groups.Clear(); GroupOf.Clear();
            var tmp = new Dictionary<string, List<AudioClip>>();
            var rx = new Regex(@"_\d+$");
            foreach (var f in Folders)
                foreach (var c in Resources.LoadAll<AudioClip>("Sounds/" + f))
                {
                    string key = f + "/" + rx.Replace(c.name, "");
                    if (!tmp.TryGetValue(key, out var l)) tmp[key] = l = new List<AudioClip>();
                    l.Add(c);
                }
            foreach (var kv in tmp)
            {
                var arr = kv.Value.ToArray();
                Groups[kv.Key] = arr;
                foreach (var c in arr) GroupOf[c] = kv.Key;
            }
            Debug.Log("[Sfx] " + Groups.Count + " familles de sons chargées");
        }

        public static AudioClip First(string key) => Groups.TryGetValue(key, out var a) && a.Length > 0 ? a[0] : null;

        public static bool Has(string key) => Groups.ContainsKey(key);

        AudioSource Loop(string name, string key)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            var s = g.AddComponent<AudioSource>();
            s.clip = First(key);
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = 0f;
            s.playOnAwake = false;
            if (s.clip != null) { s.time = Random.Range(0f, s.clip.length * 0.9f); s.Play(); }
            return s;
        }

        // ───────────────────────── Lecture ─────────────────────────
        /// <summary>Joue un son d'une famille (variante au hasard, petite variation de hauteur).</summary>
        public static void Play(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            if (GroupOf.TryGetValue(clip, out var key)) { Play(key, pos, volume, pitch); return; }
            PlayClip(clip, pos, volume, pitch);
        }

        public static void Play(string key, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (!Groups.TryGetValue(key, out var arr) || arr.Length == 0) return;
            PlayClip(arr[Random.Range(0, arr.Length)], pos, volume, pitch * Random.Range(0.95f, 1.05f));
        }

        /// <summary>Son non spatialisé (interface, ambiance ponctuelle).</summary>
        public static void Play2D(string key, float volume = 1f, float pitch = 1f)
        {
            if (_inst == null || !Groups.TryGetValue(key, out var arr) || arr.Length == 0) return;
            var s = _inst.NextSource();
            s.spatialBlend = 0f;
            s.transform.localPosition = Vector3.zero;
            s.pitch = pitch; s.volume = Mathf.Clamp01(volume * Settings.SfxVolume);
            s.clip = arr[Random.Range(0, arr.Length)];
            s.Play();
        }

        static void PlayClip(AudioClip clip, Vector3 pos, float volume, float pitch)
        {
            if (_inst == null || clip == null) return;
            var s = _inst.NextSource();
            s.spatialBlend = 1f;
            s.transform.position = pos;
            s.pitch = pitch * Mathf.Max(0.3f, Time.timeScale < 0.99f ? Mathf.Lerp(0.6f, 1f, Time.timeScale) : 1f);
            s.volume = Mathf.Clamp01(volume * Settings.SfxVolume);
            s.clip = clip;
            s.Play();
        }

        AudioSource NextSource()
        {
            // On réutilise d'abord une source libre, sinon la plus ancienne
            for (int k = 0; k < _pool.Length; k++)
            {
                var s = _pool[(_next + k) % _pool.Length];
                if (!s.isPlaying) { _next = (_next + k + 1) % _pool.Length; return s; }
            }
            var o = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            return o;
        }

        // ───────────────────────── Matériaux ─────────────────────────
        /// <summary>Famille de matière d'un bloc : stone, wood, glass, dirt, sand, snow, gravel, leaves, grass, water.</summary>
        public static string BlockMat(Block b)
        {
            if (b == Block.Water) return "water";
            if (b == Block.Grass) return "grass";
            if (Blocks.IsLeaves(b)) return "leaves";
            var info = Blocks.Get(b);
            string n = info.Name ?? "";
            if (n.StartsWith("Verre") || n.StartsWith("Glace") || n.Contains("Prisme")) return "glass";
            if (n.Contains("Gravier")) return "gravel";
            if (n.Contains("Sable")) return "sand";
            if (n.Contains("Neige")) return "snow";
            if (n.StartsWith("Bloc d'or") || n.StartsWith("Bloc de fer") || n.StartsWith("Bloc d'acier") || n.StartsWith("Bloc de cuivre") || n.StartsWith("Bloc de bronze")
                || n.StartsWith("Bloc d'étain") || n.StartsWith("Bloc d'argent") || n.StartsWith("Bloc de platine") || n.StartsWith("Bloc de netherite") || n.Contains("Métal") || n.Contains("Rail")) return "metal";
            if (info.Tool == Blocks.ToolAxe || n.Contains("Planches") || n.StartsWith("Bois") || n.Contains("Bibliothèque") || n.Contains("Établi")) return "wood";
            if (info.Tool == Blocks.ToolShovel || n.StartsWith("Laine") || n.Contains("Terre") || n.Contains("Herbe") || n.Contains("Boue") || n.Contains("Mousse") || n.Contains("foin")) return "dirt";
            return "stone";
        }

        public static void BlockBreak(Block b, Vector3 pos)
        {
            string m = BlockMat(b);
            string k = m == "grass" ? "dirt" : m;
            if (!Has("blocks/break_" + k)) k = m == "gravel" ? "dirt" : m == "snow" ? "sand" : m == "metal" ? "stone" : k;
            Play("blocks/break_" + k, pos, 0.9f);
        }

        public static void BlockPlace(Block b, Vector3 pos)
        {
            string m = BlockMat(b);
            string k = m == "wood" ? "wood" : m == "glass" ? "glass" : m == "stone" ? "stone" : m == "metal" ? "metal" : m == "sand" || m == "snow" ? "sand" : "dirt";
            if (!Has("blocks/place_" + k)) k = m == "metal" ? "stone" : "dirt";
            Play("blocks/place_" + k, pos, 0.8f);
        }

        /// <summary>Coup porté sur un bloc (minage).</summary>
        public static void BlockHit(Block b, Vector3 pos, float volume)
        {
            string m = BlockMat(b);
            if (m == "glass") Play("blocks/place_glass", pos, volume, 1.2f);
            else if (m == "leaves") Play("blocks/break_leaves", pos, volume * 0.5f, 1.3f);
            else Play("blocks/hit_" + (m == "wood" ? "wood" : m == "stone" ? "stone" : m == "metal" && Has("blocks/hit_metal") ? "metal" : m == "metal" ? "stone" : "dirt"), pos, volume);
        }

        /// <summary>Bruit de pas selon le sol (herbe, pierre, bois, sable, neige, gravier, eau).</summary>
        public static void Footstep(Block under, bool inWater, Vector3 pos, float volume)
        {
            string m = inWater ? "water" : BlockMat(under);
            string k = m == "dirt" || m == "leaves" || m == "grass" ? "grass" : m == "glass" ? "stone" : m;
            if (!Has("steps/" + k)) k = "stone";
            Play("steps/" + k, pos, volume);
        }

        /// <summary>Son d'impact physique selon la force (objets qui tombent, se cognent).</summary>
        public static void Impact(Vector3 pos, float speed, bool metal)
        {
            float v = Mathf.Clamp01((speed - 0.8f) / 7f);
            if (v <= 0.02f) return;
            if (metal) Play("combat/clank_light", pos, 0.2f + v * 0.7f, 1.15f - v * 0.3f);
            else Play(v < 0.4f ? "blocks/place_dirt" : "blocks/hit_wood", pos, 0.25f + v * 0.75f, 1.1f - v * 0.3f);
        }

        /// <summary>La foule de l'arène acclame (ennemi vaincu, sommet atteint…).</summary>
        public static void Cheer()
        {
            if (ArenaCrowd.Here) { ArenaCrowd.Victory(); return; }
            if (_inst == null || Time.time < _inst._nextCheerAllowed || VoxelWorld.Instance == null || VoxelWorld.Instance.CurrentMap != 1) return;
            _inst._nextCheerAllowed = Time.time + 6f;
            Play2D("ambience/crowd_cheer", 0.55f * Settings.AmbienceVolume);
        }

        public static void SetRain(float v) { if (_inst != null) _inst._rainTarget = v; }

        public static void SetAmbienceVolume(float v) { }

        // ───────────────────────── Ambiances ─────────────────────────
        void Update()
        {
            var rig = Player.VRRig.Instance;
            if (rig == null) return;
            float amb = Settings.AmbienceVolume;
            float dt = Time.unscaledDeltaTime;
            float space = EnvironmentController.Space;
            float headY = PlanetView.TrueY(rig.Head.position);
            var w = VoxelWorld.Instance;
            float ground = w != null ? w.SurfaceY(Mathf.Clamp(Mathf.FloorToInt(rig.Head.position.x), 0, VoxelWorld.SizeX - 1), Mathf.Clamp(Mathf.FloorToInt(rig.Head.position.z), 0, VoxelWorld.SizeZ - 1)) : 0f;
            float height = Mathf.Clamp01((headY - Mathf.Max(ground, 30f) - 8f) / 60f); // hauteur au-dessus du sol
            bool under = rig.HeadUnderwater;
            float night = Mathf.Clamp01((EnvironmentController.Night - 0.45f) / 0.4f);
            bool storm = Settings.Weather >= 2;
            float muff = under ? 0.25f : 1f;

            Fade(_wind, amb * (0.22f + (storm ? 0.25f : 0f)) * (1f - space) * (1f - height * 0.6f) * muff, dt);
            Fade(_highWind, amb * 0.55f * height * (1f - space * 0.85f) * muff, dt);
            Fade(_space, amb * 0.45f * space, dt);
            Fade(_rain, _rainTarget * 0.6f * (1f - space) * muff, dt * 0.5f);
            var here = Cosmos.StarSystem.Here; bool earthly = here.Home || here.Type == Cosmos.PlanetType.Terre;
            // Chaque type de planète a son ambiance ; les lieux clos (temple, station) ont la leur
            string pk = here.Home || here.Airless ? "" : PlanetSound(here.Type), lk = Cosmos.Station.PlayerInside ? "space/station_loop" : Cosmos.AncientTemple.Inside ? "space/temple_loop" : "";
            Ambience(_planet, ref _planetKey, pk, amb * 0.55f * (1f - space) * (1f - height * 0.8f) * (1f - 0.75f * SkySystem.Indoor) * muff, dt); Ambience(_place, ref _placeKey, lk, amb * (lk == "space/temple_loop" ? 0.6f : 0.4f), dt);
            Fade(_crickets, !earthly ? 0f : amb * 0.3f * night * (storm ? 0.2f : 1f) * (1f - height) * (1f - space) * muff, dt * 0.5f);
            // Vagues : plus fortes au bord d'une grande étendue d'eau
            if (w != null && Time.unscaledTime > _nextShore)
            {
                _nextShore = Time.unscaledTime + 1.2f; int n = 0; var hp = rig.Head.position;
                for (int k = 0; k < 32; k++)
                {
                    float a = k * 0.785f, r = 4f + (k / 8) * 7f; int bx = Mathf.FloorToInt(hp.x + Mathf.Cos(a) * r), bz = Mathf.FloorToInt(hp.z + Mathf.Sin(a) * r);
                    bool sea = w.CurrentMap == VoxelWorld.IslandMap && !VoxelWorld.InBounds(bx, 5, bz);
                    if (sea || VoxelWorld.InBounds(bx, 5, bz) && (w.Get(new Vector3Int(bx, 17, bz)) == Block.Water || w.Get(new Vector3Int(bx, 19, bz)) == Block.Water)) n++;
                }
                _shore = Mathf.Clamp01(n / 14f);
            }
            Fade(_waves, amb * 0.6f * _shore * Mathf.Clamp01(1f - height * 1.3f) * (1f - space) * (Cosmos.StarSystem.Here.Airless ? 0f : 1f) * muff, dt * 0.6f);
            Fade(_underwater, under ? amb * 0.6f + 0.2f : 0f, dt * 3f);
            // Foule : seulement dans l'arène romaine, plus fort au milieu des gradins
            float crowd = 0f;
            if (w != null && w.CurrentMap == 1)
            {
                float t = ArenaBuilder.EllipseT(rig.Head.position.x - VoxelWorld.SizeX / 2f, rig.Head.position.z - VoxelWorld.SizeZ / 2f);
                crowd = t < 0f ? 1f : t <= 1f ? 0.85f : Mathf.Clamp01(1.6f - t) * 0.6f;
            }
            Fade(_crowd, amb * 0.5f * crowd * muff, dt);

            // Monde sous l'eau : tout est étouffé
            if (_muffle == null && rig.Cam != null) { _muffle = rig.Cam.gameObject.AddComponent<AudioLowPassFilter>(); _muffle.cutoffFrequency = 22000f; }
            if (_muffle != null) _muffle.cutoffFrequency = Mathf.Lerp(_muffle.cutoffFrequency, under ? 650f : 22000f, dt * 6f);

            // Oiseaux le jour (près du sol, hors tempête)
            _nextBird -= Time.deltaTime;
            if (_nextBird <= 0f)
            {
                _nextBird = Random.Range(3f, 10f);
                if (earthly && amb > 0.01f && night < 0.3f && !storm && height < 0.5f && space < 0.1f && !under)
                {
                    var p = rig.Head.position + Random.onUnitSphere * Random.Range(8f, 20f); p.y = Mathf.Max(p.y, headY + Random.Range(3f, 8f));
                    Play("ambience/bird", p, amb * 0.55f, Random.Range(0.92f, 1.08f));
                }
            }
        }

        static string PlanetSound(Cosmos.PlanetType t)
        {
            switch (t)
            {
                case Cosmos.PlanetType.Mars: case Cosmos.PlanetType.Desert: case Cosmos.PlanetType.Morte: return "planet/desert_loop";
                case Cosmos.PlanetType.Glace: return "planet/ice_loop"; case Cosmos.PlanetType.Volcan: return "planet/lava_loop"; case Cosmos.PlanetType.Toxique: return "planet/toxic_loop";
                case Cosmos.PlanetType.Cristal: case Cosmos.PlanetType.Exotique: return "planet/crystal_loop"; case Cosmos.PlanetType.Luxuriante: case Cosmos.PlanetType.Champignon: return "planet/jungle_loop"; default: return "";
            }
        }

        /// <summary>Ambiance qui change de boucle : l'ancienne s'éteint avant que la nouvelle ne monte.</summary>
        static void Ambience(AudioSource s, ref string now, string want, float vol, float dt)
        {
            if (s == null) return; if (now != want && s.volume < 0.01f) { now = want; s.Stop(); s.clip = want == "" ? null : First(want); if (s.clip != null) { s.time = Random.Range(0f, s.clip.length * 0.9f); s.Play(); } }
            Fade(s, now == want && s.clip != null ? vol : 0f, dt * (now == want ? 1f : 2.5f));
        }

        static void Fade(AudioSource s, float target, float dt)
        {
            if (s == null) return;
            s.volume = Mathf.MoveTowards(s.volume, Mathf.Clamp01(target), dt * 0.6f);
        }
    }
}
