using BlockForge.Cosmos;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>Onglet « Espace » de la montre : carte du système, pilote automatique, hyperespace vers d'autres systèmes.</summary>
    public sealed partial class WatchMenu
    {
        int _sysPick = -1;
        StarSystem _sysView;

        void BuildSpace()
        {
            if (_sysPick < 0) _sysPick = Settings.SystemId;
            if (_sysView == null || _sysView.Id != _sysPick) _sysView = _sysPick == Settings.SystemId ? StarSystem.Current : StarSystem.Generate(_sysPick);
            bool current = _sysPick == Settings.SystemId;
            var here = StarSystem.Here;
            float y = S / 2f - 0.084f, w = S - 0.02f;
            // Système
            VRUI.Quad(_root, "Bandeau", new Vector2(0, y), new Vector2(w, 0.04f), new Color(0.07f, 0.08f, 0.16f), 0.2f);
            VRUI.Button(_root, "◀", new Vector2(-w / 2f + 0.022f, y), new Vector2(0.038f, 0.034f), () => { _sysPick = Mathf.Max(0, _sysPick - 1); Rebuild(); }, TabOff, 0.0036f);
            VRUI.Button(_root, "▶", new Vector2(w / 2f - 0.022f, y), new Vector2(0.038f, 0.034f), () => { _sysPick++; Rebuild(); }, TabOff, 0.0036f);
            VRUI.Label(_root, _sysView.Name, new Vector2(0, y + 0.006f), 0.0034f, Color.Lerp(_sysView.Sun, Color.white, 0.3f), TextAnchor.MiddleCenter);
            VRUI.Label(_root, (current ? "Tu es ici" : "Système n° " + _sysPick) + "  ·  " + _sysView.Planets.Count + " planètes  ·  " + SpaceTravel.DiscoveredCount + " découvertes en tout", new Vector2(0, y - 0.011f), 0.0018f, VRUI.TextDim, TextAnchor.MiddleCenter);
            y -= 0.041f;
            float rowH = Mathf.Min(0.030f, 0.2285f / Mathf.Max(1, _sysView.Planets.Count)); y = S / 2f - 0.1065f - rowH / 2f;
            for (int i = 0; i < _sysView.Planets.Count; i++)
            {
                int idx = i; var p = _sysView.Planets[i];
                bool isHere = current && p == here || p.Home && here.Home;
                bool known = p.Home || SpaceTravel.Discovered(_sysPick, i);
                var c = new Vector2(0, y - i * rowH);
                VRUI.Quad(_root, "Ligne", c, new Vector2(w, rowH - 0.003f), isHere ? new Color(0.10f, 0.20f, 0.30f) : new Color(0.09f, 0.10f, 0.14f), 0.2f);
                var dot = p.Home ? new Color(0.25f, 0.55f, 1f) : p.Type == PlanetType.Volcan ? new Color(0.95f, 0.35f, 0.1f) : Color.Lerp(p.ColB == default ? new Color(0.6f, 0.6f, 0.6f) : p.ColB, Color.white, 0.15f); dot.a = 1f;
                VRUI.Label(_root, "●", new Vector2(-w / 2f + 0.014f, c.y), 0.0038f, dot, TextAnchor.MiddleCenter);
                VRUI.Label(_root, Short(current ? SpaceTravel.DisplayName(p) : p.Name, 27), new Vector2(-w / 2f + 0.028f, c.y), 0.0023f, known ? VRUI.Text : new Color(0.8f, 0.84f, 0.95f), TextAnchor.MiddleLeft, 2f, 0.158f);
                VRUI.Label(_root, (known ? p.TypeName : "Inexplorée") + "  ·  " + (known ? p.Climate : "climat inconnu") + (p.Airless ? "  ·  sans air" : ""), new Vector2(-0.022f, c.y), 0.0016f, VRUI.TextDim, TextAnchor.MiddleLeft, 2f, 0.142f);
                if (isHere) VRUI.Label(_root, "Tu es ici", new Vector2(w / 2f - 0.045f, c.y), 0.0023f, VRUI.Accent, TextAnchor.MiddleCenter);
                else if (current) VRUI.Button(_root, "Y aller", new Vector2(w / 2f - 0.045f, c.y), new Vector2(0.08f, rowH - 0.005f), () => SpaceTravel.GoTo(idx), VRUI.On, 0.0024f);
            }
            float by = -S / 2f + 0.063f, bw = (w - Gap * 2) / 3f;
            if (!current) VRUI.Button(_root, "✦ Hyperespace vers " + Short(_sysView.Name, 22), new Vector2(0, by), new Vector2(w, 0.038f), () => { int s = _sysPick; Close(); SpaceTravel.Warp(s); }, new Color(0.38f, 0.30f, 0.75f), 0.0031f);
            else
            {
                if (House.Exists) { float w3 = (w - Gap * 2f) / 3f; VRUI.Button(_root, House.Outside ? "⌂ Au salon" : "⌂ Au jardin", new Vector2(-w / 2f + w3 / 2f, by + 0.041f), new Vector2(w3, 0.036f), () => { Close(); if (House.Outside) House.Enter(); else House.Exit(false); }, VRUI.On, 0.0026f); VRUI.Button(_root, "▲ Vaisseau", new Vector2(0f, by + 0.041f), new Vector2(w3, 0.036f), Ship.Call, new Color(0.75f, 0.24f, 0.12f), 0.0026f); VRUI.Button(_root, "➤ Moto", new Vector2(w / 2f - w3 / 2f, by + 0.041f), new Vector2(w3, 0.036f), Speeder.Call, new Color(0.10f, 0.46f, 0.66f), 0.0026f); }
                else { VRUI.Button(_root, Ship.Aboard ? "▲ À bord" : "▲ Mon vaisseau", new Vector2(-w / 4f - Gap / 4f, by + 0.041f), new Vector2(w / 2f - Gap / 2f, 0.036f), Ship.Call, Ship.Aboard ? TabOff : new Color(0.75f, 0.24f, 0.12f), 0.0029f); VRUI.Button(_root, Speeder.Riding ? "➤ En selle" : "➤ Moto volante", new Vector2(w / 4f + Gap / 4f, by + 0.041f), new Vector2(w / 2f - Gap / 2f, 0.036f), Speeder.Call, Speeder.Riding ? TabOff : new Color(0.10f, 0.46f, 0.66f), 0.0029f); }
                if (SpaceTravel.Auto) VRUI.Button(_root, "■ Annuler", new Vector2(-w / 2f + bw / 2f, by), new Vector2(bw, 0.038f), () => { SpaceTravel.Cancel(); Rebuild(); }, VRUI.Danger, 0.003f);
                else VRUI.Button(_root, "▲ Décoller", new Vector2(-w / 2f + bw / 2f, by), new Vector2(bw, 0.038f), SpaceTravel.Launch, VRUI.Accent, 0.003f);
                VRUI.Button(_root, here.Home ? "Système au hasard" : "Retour sur Terre", new Vector2(0, by), new Vector2(bw, 0.038f), () => { if (here.Home) { _sysPick = Random.Range(1, 9999); Rebuild(); } else { Close(); SpaceTravel.GoHome(); } }, here.Home ? TabOff : VRUI.On, 0.0026f);
                VRUI.Button(_root, "✦ Station", new Vector2(w / 2f - bw / 2f, by), new Vector2(bw, 0.038f), () => { Close(); SpaceTravel.GoStation(); }, Station.Here ? new Color(0.16f, 0.50f, 0.62f) : TabOff, 0.003f);
            }
            var rig = VRRig.Instance;
            float alt = rig != null ? PlanetView.TrueY(rig.Head.position) - PlanetView.Base : 0f;
            VRUI.Label(_root, (SpaceTravel.Status != "" ? SpaceTravel.Status + "  ·  " : "") + "Altitude " + Mathf.RoundToInt(alt) + " m  ·  " + (here.Gravity * Settings.Gravity).ToString("0.00") + " g  ·  " + Credits.Value + " ◆", new Vector2(0, -S / 2f + 0.03f), 0.0023f, Gold, TextAnchor.MiddleCenter);
        }
    }
}
