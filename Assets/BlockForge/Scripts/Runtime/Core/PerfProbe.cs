using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Mesures de fluidité (version de test seulement) : dessins, triangles, mémoire jetée, et scripts les plus coûteux.</summary>
    public static class PerfProbe
    {
        public static IEnumerator Measure(string where, int frames = 45, int top = 14)
        {
            var all = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(all);
            var scripts = new List<(string n, ProfilerRecorder r)>();
            foreach (var h in all)
            {
                var d = ProfilerRecorderHandle.GetDescription(h); if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue; string n = d.Name;
                bool script = d.Category == ProfilerCategory.Scripts && (n.Contains("BlockForge") || n.Contains("Update()")); bool eng = n == "Physics.Processing" || n == "Physics.Simulate" || n == "FixedUpdate.PhysicsFixedUpdate" || n == "ParticleSystem.Update" || n == "BehaviourUpdate" || n == "LateBehaviourUpdate" || n == "FixedBehaviourUpdate" || n == "GC.Collect" || n == "AudioManager.Update" || n == "Inl_UniversalRenderTotal" || n == "RenderPipelineManager.DoRenderLoop_Internal()" || n == "PhysX.ScScene.simulate";
                if (!script && !eng) continue; var r = new ProfilerRecorder(h, frames, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame); r.Start(); scripts.Add((n, r));
            }
            ProfilerRecorder R(ProfilerCategory c, string n) => ProfilerRecorder.StartNew(c, n, frames);
            var dc = R(ProfilerCategory.Render, "Draw Calls Count"); var sp = R(ProfilerCategory.Render, "SetPass Calls Count"); var tr = R(ProfilerCategory.Render, "Triangles Count"); var vt = R(ProfilerCategory.Render, "Vertices Count"); var sc = R(ProfilerCategory.Render, "Shadow Casters Count"); var gc = R(ProfilerCategory.Memory, "GC Allocated In Frame"); var mem = R(ProfilerCategory.Memory, "Total Used Memory"); var tex = R(ProfilerCategory.Render, "Used Textures Bytes");
            for (int i = 0; i < frames; i++) yield return null;
            static double Avg(ProfilerRecorder r) { if (r.Count == 0) return 0; double s = 0; for (int i = 0; i < r.Count; i++) s += r.GetSample(i).Value; return s / r.Count; }
            var sb = new StringBuilder(); sb.Append("[Perf] ").Append(where).Append(" — dessins ").Append(Avg(dc).ToString("0")).Append(", passes ").Append(Avg(sp).ToString("0")).Append(", triangles ").Append((Avg(tr) / 1000).ToString("0")).Append("k, sommets ").Append((Avg(vt) / 1000).ToString("0")).Append("k, ombres ").Append(Avg(sc).ToString("0")).Append(", mémoire jetée ").Append((Avg(gc) / 1024).ToString("0.0")).Append(" Ko/image, mémoire ").Append((Avg(mem) / 1048576).ToString("0")).Append(" Mo, textures ").Append((Avg(tex) / 1048576).ToString("0")).Append(" Mo");
            Debug.Log(sb.ToString());
            foreach (var (n, r) in scripts.Select(q => (q.n, v: Avg(q.r) / 1e6)).OrderByDescending(q => q.v).Take(top)) if (r > 0.01) Debug.Log("[Perf]    " + r.ToString("0.00") + " ms  " + n.Replace("Assembly-CSharp.dll!BlockForge", ""));
            foreach (var q in scripts) q.r.Dispose(); dc.Dispose(); sp.Dispose(); tr.Dispose(); vt.Dispose(); sc.Dispose(); gc.Dispose(); mem.Dispose(); tex.Dispose();
        }

        /// <summary>Coupe chaque type de script l'un après l'autre : ce que l'image économise en temps et en mémoire désigne les coupables.</summary>
        public static IEnumerator Blame(string where, int frames = 14)
        {
            var gcr = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", frames); double gc0 = 0, ms0 = 0; var res = new List<(string n, int c, double gc, double ms)>();
            IEnumerator Run(System.Action<double, double> done) { gcr.Reset(); gcr.Start(); yield return null; float t0 = Time.realtimeSinceStartup; for (int i = 0; i < frames; i++) yield return null; double ms = (Time.realtimeSinceStartup - t0) * 1000.0 / frames, s = 0; for (int i = 0; i < gcr.Count; i++) s += gcr.GetSample(i).Value; gcr.Stop(); done(s / Mathf.Max(1, gcr.Count) / 1024.0, ms); }
            yield return Run((g, m) => { gc0 = g; ms0 = m; });
            var types = new Dictionary<System.Type, List<MonoBehaviour>>(); foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) { if (b == null || !b.enabled || b.GetType().Assembly != typeof(PerfProbe).Assembly || b is CaptureDirector || b is Player.VRRig) continue; if (!types.TryGetValue(b.GetType(), out var l)) types[b.GetType()] = l = new List<MonoBehaviour>(); l.Add(b); }
            foreach (var kv in types) { foreach (var b in kv.Value) if (b != null) b.enabled = false; double g1 = 0, m1 = 0; yield return Run((g, m) => { g1 = g; m1 = m; }); foreach (var b in kv.Value) if (b != null) b.enabled = true; res.Add((kv.Key.Name, kv.Value.Count, gc0 - g1, ms0 - m1)); }
            gcr.Dispose(); Debug.Log("[Perf] coupables " + where + " (base " + gc0.ToString("0") + " Ko, " + ms0.ToString("0") + " ms/image) mémoire : " + string.Join(" · ", res.OrderByDescending(q => q.gc).Take(9).Select(q => q.n + "×" + q.c + " " + q.gc.ToString("0") + " Ko")) + "  ||  temps : " + string.Join(" · ", res.OrderByDescending(q => q.ms).Take(12).Select(q => q.n + "×" + q.c + " " + q.ms.ToString("0.0") + " ms")));
        }

        /// <summary>Ce qui est dessiné à l'écran, regroupé par nom d'objet : d'où viennent les dessins.</summary>
        public static void Census(string where, int top = 16)
        {
            var cam = Camera.main; if (cam == null) return; var pl = GeometryUtility.CalculateFrustumPlanes(cam); var d = new Dictionary<string, (int n, long t)>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || !GeometryUtility.TestPlanesAABB(pl, r.bounds)) continue; string n = r.transform.root.name + "/" + System.Text.RegularExpressions.Regex.Replace(r.name, "[0-9_]+", "#"); long tri = 0; var mf = r.GetComponent<MeshFilter>(); var m = mf != null ? mf.sharedMesh : r is SkinnedMeshRenderer s ? s.sharedMesh : null; int mats = Mathf.Max(1, r.sharedMaterials.Length); if (m != null) for (int i = 0; i < m.subMeshCount; i++) tri += m.GetIndexCount(i) / 3;
                d.TryGetValue(n, out var o); d[n] = (o.n + mats, o.t + tri);
            }
            Debug.Log("[Perf] visibles " + where + " : " + string.Join(" · ", d.OrderByDescending(q => q.Value.n).Take(top).Select(q => q.Key + " ×" + q.Value.n + " (" + q.Value.t / 1000 + "k)")) + "  ||  triangles : " + string.Join(" · ", d.OrderByDescending(q => q.Value.t).Take(6).Select(q => q.Key + " " + q.Value.t / 1000 + "k")));
        }
    }
}
