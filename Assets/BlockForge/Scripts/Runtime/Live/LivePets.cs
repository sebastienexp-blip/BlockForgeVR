using System;
using System.Collections.Generic;
using System.IO;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>Familier d'un spectateur, gardé d'un live à l'autre.</summary>
    [Serializable]
    public sealed class PetRecord
    {
        public string owner;      // identifiant TikTok
        public string name;       // pseudo affiché
        public string av;         // dernière photo connue (chemin sur le pont)
        public string species;    // « Chien husky », « Chat siamois »…
        public long since;        // date d'adoption (ticks)
    }

    [Serializable]
    sealed class PetFile { public List<PetRecord> pets = new List<PetRecord>(); }

    /// <summary>
    /// Familiers des spectateurs (chiens et chats) : un par spectateur, immortels, jamais supprimés par les autres actions.
    /// Ils sont sauvegardés dans le casque ; au live suivant, le familier revient dès que son maître écrit, like ou offre un cadeau.
    /// Seul le joueur peut les retirer (montre → Live → Familiers).
    /// </summary>
    public sealed class LivePets : MonoBehaviour
    {
        public static LivePets Instance { get; private set; }
        public static readonly List<PetRecord> All = new List<PetRecord>();
        static readonly Dictionary<string, Animal> Active = new Dictionary<string, Animal>();
        static string FilePath => Path.Combine(Application.persistentDataPath, "live_familiers.json");
        float _nextCheck, _nextSave;
        bool _dirty, _startSpawned;

        public static int ActiveCount { get { int n = 0; foreach (var a in Active.Values) if (a != null) n++; return n; } }

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Familiers du live").AddComponent<LivePets>();
            Load();
            LiveLink.OnMessage += m =>
            {
                if (m == null || string.IsNullOrEmpty(m.u) || LiveRules.IsBanned(m.u)) return;
                var rec = Find(m.u);
                if (rec == null) return;
                // photo et pseudo à jour
                if (!string.IsNullOrEmpty(m.av) && rec.av != m.av) { rec.av = m.av; Instance._dirty = true; }
                if (!string.IsNullOrEmpty(m.n) && rec.name != m.n) { rec.name = m.n; Instance._dirty = true; }
                if (LiveRules.Cfg.petsReturn && (m.t == "chat" || m.t == "gift" || m.t == "like" || m.t == "join")) Instance.Bring(rec, false);
                else if (Active.TryGetValue(rec.owner, out var a) && a != null && m.t == "chat") a.Cheer();
            };
        }

        public static PetRecord Find(string owner)
        {
            foreach (var p in All) if (p.owner == owner) return p;
            return null;
        }

        static void Load()
        {
            All.Clear();
            try { if (File.Exists(FilePath)) { var f = JsonUtility.FromJson<PetFile>(File.ReadAllText(FilePath)); if (f?.pets != null) All.AddRange(f.pets); } }
            catch (Exception e) { Debug.LogWarning("[Live] Familiers illisibles : " + e.Message); }
        }

        public static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(new PetFile { pets = All }, true)); }
            catch (Exception e) { Debug.LogWarning("[Live] Sauvegarde des familiers impossible : " + e.Message); }
        }

        static Species SpeciesFor(PetRecord r)
        {
            foreach (var s in Species.All) if (s.Name == r.species) return s;
            var list = r.species != null && r.species.StartsWith("Chat") ? Species.Cats : Species.Dogs;
            return list.Count > 0 ? list[0] : Species.All[0];
        }

        /// <summary>Adopte (ou fait revenir) le familier d'un spectateur. kind : « Chien », « Chat », ou vide = au hasard.</summary>
        public static Animal Adopt(Viewer v, string kind)
        {
            if (Instance == null || string.IsNullOrEmpty(v.Id)) return null;
            var rec = Find(v.Id);
            if (rec == null)
            {
                bool cat = kind == "Chat" || (kind != "Chien" && UnityEngine.Random.value < 0.5f);
                var list = cat ? Species.Cats : Species.Dogs;
                var sp = list[UnityEngine.Random.Range(0, list.Count)];
                rec = new PetRecord { owner = v.Id, name = v.Name, av = v.Avatar, species = sp.Name, since = DateTime.Now.Ticks };
                All.Add(rec);
                Save();
                LiveFeed.Alert(v, v.Name + " adopte un " + sp.Name.ToLowerInvariant() + " !", "il t'attendra à chaque live", new Color(1f, 0.6f, 0.8f));
            }
            else
            {
                if (!string.IsNullOrEmpty(v.Avatar)) rec.av = v.Avatar;
                rec.name = v.Name;
            }
            return Instance.Bring(rec, true);
        }

        /// <summary>Fait apparaître le familier près du joueur (ou le rappelle s'il est loin).</summary>
        public Animal Bring(PetRecord rec, bool announce)
        {
            var rig = VRRig.Instance;
            if (rig == null) return null;
            if (Active.TryGetValue(rec.owner, out var a) && a != null)
            {
                if ((a.transform.position - rig.transform.position).sqrMagnitude > 900f) Teleport(a);
                a.Cheer();
                return a;
            }
            // limite d'animaux présents en même temps : on range le moins récemment actif
            if (ActiveCount >= Mathf.Clamp(LiveRules.Cfg.petsMax, 5, 100))
            {
                string oldest = null; float t = float.MaxValue;
                foreach (var kv in Active) if (kv.Value != null && kv.Value.LastCheer < t) { t = kv.Value.LastCheer; oldest = kv.Key; }
                if (oldest != null) Stow(oldest);
            }
            var sp = SpeciesFor(rec);
            var pos = Near(rig);
            var an = Animal.Spawn(sp, pos);
            if (an == null) return null;
            an.Immortal = true;
            an.name = sp.Name + " de " + rec.name;
            an.Cheer();
            Active[rec.owner] = an;
            FX.Poof(pos + Vector3.up * 0.4f, new Color(1f, 0.75f, 0.85f), 18);
            LiveTag.Attach(an.gameObject, new Viewer(rec.name, rec.owner, rec.av), rec.name, new Color(1f, 0.7f, 0.85f));
            if (announce) Sfx.Play(Sfx.Pop, pos, 0.6f, 1.3f);
            return an;
        }

        static Vector3 Near(VRRig rig)
        {
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var p = rig.transform.position + Quaternion.Euler(0f, UnityEngine.Random.Range(-60f, 60f), 0f) * f * UnityEngine.Random.Range(2.5f, 5f);
            var w = VoxelWorld.Instance;
            return w != null ? w.FeetAt(p + Vector3.up * 2f, rig.transform.position.y, 3) : p;
        }

        static void Teleport(Animal a)
        {
            var rig = VRRig.Instance; if (rig == null || a == null) return;
            var p = Near(rig);
            FX.Poof(a.transform.position + Vector3.up * 0.4f, Color.white, 10);
            var rb = a.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = p + Vector3.up * 0.2f; rb.linearVelocity = Vector3.zero; }
            a.transform.position = p + Vector3.up * 0.2f;
            FX.Poof(p + Vector3.up * 0.4f, new Color(1f, 0.75f, 0.85f), 10);
        }

        /// <summary>Range le familier (il disparaît du monde mais reste adopté).</summary>
        public static void Stow(string owner)
        {
            if (Active.TryGetValue(owner, out var a) && a != null) { FX.Poof(a.transform.position + Vector3.up * 0.4f, Color.white, 12); Destroy(a.gameObject); }
            Active.Remove(owner);
        }

        public static void StowAll() { foreach (var k in new List<string>(Active.Keys)) Stow(k); }

        /// <summary>Supprime définitivement le familier (seul le joueur peut le faire, depuis la montre).</summary>
        public static void Remove(string owner)
        {
            Stow(owner);
            All.RemoveAll(p => p.owner == owner);
            Save();
        }

        public static void RemoveAll() { StowAll(); All.Clear(); Save(); }

        public static void CallAll()
        {
            if (Instance == null) return;
            foreach (var kv in Active) if (kv.Value != null) Teleport(kv.Value);
        }

        public static bool IsActive(string owner) => Active.TryGetValue(owner, out var a) && a != null;

        public static void Summon(string owner) { var r = Find(owner); if (r != null && Instance != null) Instance.Bring(r, true); }

        void Update()
        {
            if (_dirty && Time.unscaledTime > _nextSave) { _dirty = false; _nextSave = Time.unscaledTime + 10f; Save(); }
            var rig = VRRig.Instance;
            if (rig == null || VoxelWorld.Instance == null) return;
            // Au démarrage : les familiers les plus récents sont déjà là
            if (!_startSpawned && Time.timeSinceLevelLoad > 4f)
            {
                _startSpawned = true;
                int n = Mathf.Clamp(LiveRules.Cfg.petsAtStart, 0, 100);
                for (int i = All.Count - 1; i >= 0 && n > 0; i--, n--) Bring(All[i], false);
            }
            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 2f;
            // Ceux qui tombent hors du monde ou se perdent reviennent
            foreach (var kv in Active)
            {
                var a = kv.Value;
                if (a == null) continue;
                if (a.transform.position.y < -10f || (a.transform.position - rig.transform.position).sqrMagnitude > 3600f) Teleport(a);
            }
        }
    }
}
