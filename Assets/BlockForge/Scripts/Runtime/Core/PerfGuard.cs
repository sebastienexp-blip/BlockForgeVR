using System.Collections.Generic;
using BlockForge.Player;
using UnityEngine;
using UnityEngine.XR;

namespace BlockForge
{
    /// <summary>
    /// Fluidité automatique : en VR une image en retard donne la nausée. On mesure la cadence réelle et, si le casque
    /// n'arrive plus à suivre (gros live, grosse explosion…), on allège par paliers des détails qu'on remarque peu ;
    /// la qualité revient quand ça va mieux. Rendu fovéal : les bords de l'image, flous dans les lentilles, coûtent moins.
    /// </summary>
    public sealed class PerfGuard : MonoBehaviour
    {
        /// <summary>0 = qualité complète … 3 = allégé au maximum.</summary>
        public static int Level { get; private set; }
        static PerfGuard _i; float _acc; int _frames, _bad, _good; float _hold, _next; int _worst = 4; float _worstUntil;
        static readonly List<XRDisplaySubsystem> Displays = new List<XRDisplaySubsystem>();

        public static void Create() { if (_i == null) { _i = new GameObject("Fluidité").AddComponent<PerfGuard>(); Settings.Changed += () => { if (_i != null) { if (!Settings.AutoPerf && Level != 0) _i.Set(0); else Foveation(); } }; } }

        void Start() { _hold = Time.unscaledTime + 12f; Foveation(); }

        void Update()
        {
            _acc += Time.unscaledDeltaTime; _frames++;
            if (Time.unscaledTime < _next) return;
            float avg = _acc / Mathf.Max(1, _frames); _acc = 0f; _frames = 0; _next = Time.unscaledTime + 1.5f;
            if (!Settings.AutoPerf || !XRSettings.isDeviceActive || Time.unscaledTime < _hold || Cosmos.SpaceTravel.Busy) { _bad = _good = 0; return; }
            float target = 1f / EnvironmentController.DisplayHz;
            if (avg > target * 1.16f) { _bad++; _good = 0; } else if (avg < target * 1.03f) { _good++; _bad = 0; } else _bad = 0;
            if (_bad >= 2 && Level < 3) { _bad = 0; _worst = Level; _worstUntil = Time.unscaledTime + 150f; Set(Level + 1); }
            // on remonte d'un cran après 25 s fluides, sauf si ce cran vient d'échouer
            else if (_good >= 17 && Level > 0 && (Level - 1 != _worst || Time.unscaledTime > _worstUntil)) { _good = 0; Set(Level - 1); }
        }

        void Set(int l)
        {
            Level = l; _hold = Time.unscaledTime + 4f; Debug.Log("[Fluidité] palier " + l); Foveation();
            EnvironmentController.Instance?.Apply(); PostFx.Instance?.Apply();
        }

        /// <summary>Rendu fovéal fixe (Quest) : moyen en temps normal, fort quand il faut alléger.</summary>
        static void Foveation()
        {
            float k = !Settings.Foveated ? 0f : Level == 0 ? 0.5f : Level == 1 ? 0.75f : 1f;
#if UNITY_6000_0_OR_NEWER
            SubsystemManager.GetSubsystems(Displays);
            foreach (var d in Displays) { try { d.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None; d.foveatedRenderingLevel = k; } catch { } }
#endif
            Shader.SetGlobalFloat("_BF_Lite", Level >= 2 ? 1f : 0f);
        }
    }
}
