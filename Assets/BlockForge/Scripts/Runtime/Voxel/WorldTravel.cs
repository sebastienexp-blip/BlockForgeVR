using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using BlockForge.Cosmos;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>Changement de monde en douceur (voyage spatial) : calcul en tâche de fond, maillages étalés sur plusieurs images.</summary>
    public sealed partial class VoxelWorld
    {
        public static Vector3 PlanetCenter => PlanetView.Center;
        public static float PlanetRadius => PlanetView.Radius;

        static string HomePath => Path.Combine(Application.persistentDataPath, "home.bfw");
        public static bool HasHome => File.Exists(HomePath);

        /// <summary>Met de côté le monde terrestre (avec toutes les constructions) avant de partir sur une autre planète.</summary>
        public void StoreHome()
        {
            if (IsPlanet) return;
            Settings.HomeMap = CurrentMap;
            Save(true);
            try { if (File.Exists(SavePath)) File.Copy(SavePath, HomePath, true); }
            catch (Exception e) { Debug.LogWarning("[BlockForge] Monde terrestre non mis de côté : " + e.Message); }
        }

        void ClearCracks()
        {
            foreach (var kv in _cracks) if (kv.Value.Go != null) Destroy(kv.Value.Go);
            _cracks.Clear(); _pendingTnt.Clear();
        }

        /// <summary>Charge une planète sans bloquer le jeu.</summary>
        public IEnumerator TravelTo(PlanetDef p, int sx, int sz)
        {
            StoreHome();
            Blocks.EnsureBuilt();
            var buf = new byte[_blocks.Length];
            var spawn = Vector3.zero; Exception err = null;
            var task = Task.Run(() => { try { spawn = FillPlanet(buf, p, sx, sz); } catch (Exception e) { err = e; } });
            while (!task.IsCompleted) yield return null;
            if (err != null) { Debug.LogError("[BlockForge] Planète : " + err); yield break; }
            ClearCracks();
            _blocks = buf; Array.Clear(_prot, 0, _prot.Length);
            CurrentMap = PlanetMap; Settings.MapType = PlanetMap; HasVillage = false; Seed = p.Seed;
            Settings.SiteX = sx; Settings.SiteZ = sz;
            _planetSpawn = spawn; StoreSpawn();
            yield return RebuildSliced();
            _changedSinceSave = true; Settings.Save();
            WorldReady?.Invoke();
        }

        void StoreSpawn() { PlayerPrefs.SetFloat("bf_psx", _planetSpawn.x); PlayerPrefs.SetFloat("bf_psy", _planetSpawn.y); PlayerPrefs.SetFloat("bf_psz", _planetSpawn.z); }
        void LoadSpawn() { _planetSpawn = new Vector3(PlayerPrefs.GetFloat("bf_psx"), PlayerPrefs.GetFloat("bf_psy"), PlayerPrefs.GetFloat("bf_psz")); }

        /// <summary>Retour sur Terre : le monde est retrouvé tel qu'on l'avait laissé.</summary>
        public IEnumerator TravelHome()
        {
            ClearCracks();
            Settings.SystemId = 0;
            bool ok = false;
            try { if (File.Exists(HomePath)) { File.Copy(HomePath, SavePath, true); ok = Load(); } }
            catch (Exception e) { Debug.LogWarning("[BlockForge] Retour sur Terre : " + e.Message); }
            if (!ok) { Settings.MapType = Mathf.Clamp(Settings.HomeMap, 0, IslandMap); Generate(UnityEngine.Random.Range(1, 999999)); }
            yield return RebuildSliced();
            Settings.Save();
            WorldReady?.Invoke();
        }

        IEnumerator RebuildSliced()
        {
            int k = 0; BlockLight.Reset();
            foreach (var c in _chunks) { c.Rebuild(this); if (++k % 2 == 0) yield return null; }
        }
    }
}
