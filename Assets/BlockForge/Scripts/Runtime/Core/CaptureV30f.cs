using System.Collections;
using BlockForge.Cosmos;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Mesures de fluidité dans tous les mondes (v0.30).</summary>
    public sealed partial class CaptureDirector
    {
        IEnumerator PartF(VoxelWorld w)
        {
            string[] names = { "Monde ouvert", "Arène", "Tour", "Maison", "Manhattan", "Bac à sable", "Île" };
            for (int map = 0; map < 7; map++)
            {
                yield return LoadMapNow(map); for (float q = 0; q < 60f && !WorldModel.Ready; q += Time.deltaTime) yield return null; Settings.TimeOfDay = 14f; yield return new WaitForSeconds(5f); Look(new Vector3(0.3f, -0.05f, 1f)); yield return null; PerfProbe.Census(names[map]); yield return PerfProbe.Measure(names[map]); Debug.Log("[Perf] corps fusionnés " + BodyProxy.Merged + " / " + BodyProxy.Count); if (map == 0 || map == 3) yield return PerfProbe.Blame(names[map]);
            }
            var p = StarSystem.Current.Planets[3]; Settings.PlanetIndex = 3; Settings.SiteX = 1920; Settings.SiteZ = 960; yield return w.TravelTo(p, Settings.SiteX, Settings.SiteZ); yield return new WaitForSeconds(5f); Look(new Vector3(0.3f, -0.05f, 1f)); yield return null; PerfProbe.Census(p.Name); yield return PerfProbe.Measure(p.Name);
        }
    }
}
